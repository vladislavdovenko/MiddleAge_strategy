using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Economy.API.Graph;
using Economy.Composition;
using World.Contracts;

var root = AppContext.BaseDirectory;
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ContentRootPath = root, WebRootPath = Path.Combine(root, "wwwroot")
});
var portIndex = Array.IndexOf(args, "--port");
int port = portIndex < 0 ? 0 : int.Parse(args[portIndex+1]);
builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback,port));
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
var app = builder.Build();
app.Use(async (ctx,next) =>
{
    if(ctx.Request.Host.Host != "127.0.0.1" ||
        (ctx.Request.Headers.Origin.Count>0 && ctx.Request.Headers.Origin.ToString()!="http://"+ctx.Request.Host))
    {
        ctx.Response.StatusCode=403;
        return;
    }
    ctx.Response.Headers.CacheControl="no-store";
    ctx.Response.Headers["X-Content-Type-Options"]="nosniff";
    ctx.Response.Headers.ContentSecurityPolicy="default-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; object-src 'none'";
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/api/model", () => Handle(() => ModelLibrary.Standard(
    Read<Catalog>(Path.Combine(root,"Data","catalog.json")),
    Read<StudyDefaults>(Path.Combine(root,"Studies","standard.json")))));
app.MapPost("/api/model/study", (ModelProfile model) => Handle(() => ModelLibrary.Study(model)));
app.MapPost("/api/model/example", (ModelProfile model) => Handle(() => ModelLibrary.Example(model)));
app.MapPost("/api/model/apply", (ApplyModel command) => Handle(() => ModelLibrary.Apply(command)));
app.MapPost("/api/model/site", (NewSite command) => Handle(() => ModelLibrary.Instantiate(command)));
app.MapPost("/api/study", (StudyRequest request) => Handle(() => ObjectStudy.Run(request)));
app.MapGet("/api/presets", () => Handle(() =>
{
    var catalog = Read<Catalog>(Path.Combine(root,"Data","catalog.json"));
    var presets=Directory.GetFiles(Path.Combine(root,"Scenarios"),"*.json")
        .OrderByDescending(Path.GetFileName,StringComparer.Ordinal)
        .Select(path=>new GraphSetup(catalog,Read<Scenario>(path))).ToArray();
    return presets;
}));
app.MapPost("/api/run", (LabRequest request) => Handle(() =>
{
    if(request.Steps is <0 or >120 || (request.Save==null)==(request.Setup==null))
        throw new ArgumentException("Вкажіть одну конфігурацію або збереження й від 0 до 120 кроків.");
    var session = request.Save is null ? new EconomySession(request.Setup!) : EconomySession.Load(request.Save);
    var before = session.Clock.Capture();
    var step = StateJson.Unpack<GraphState>(before.Modules.Single().State).Setup.Catalog.Rules.StepHours;
    session.Clock.AdvanceTo(session.Clock.Hour+step*request.Steps);
    var view = session.Economy.Inspect();
    return new {save=session.Clock.Capture(),view.Markets};
}));

await app.StartAsync();
var url = app.Urls.Single();
var entryUrl=url+"/objects.html";
Console.WriteLine($"Economy Lab   {entryUrl}");
if(!args.Contains("--no-browser"))
{
    try { Process.Start(new ProcessStartInfo(entryUrl){UseShellExecute=true}); }
    catch(Exception) { Console.WriteLine($"Відкрийте у браузері {entryUrl}"); }
}
await app.WaitForShutdownAsync();

static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path),StateJson.Options)
    ?? throw new InvalidDataException(Path.GetFileName(path));
static IResult Handle(Func<object> run)
{
    try { return Results.Json(run(),StateJson.Options); }
    catch(Exception ex) when (ex is ArgumentException or InvalidDataException or JsonException or IOException or
        OverflowException or InvalidOperationException or KeyNotFoundException or NullReferenceException)
    {
        return Results.BadRequest(new{error=ex is NullReferenceException ? "Бракує обов’язкових полів. Перевірте структуру JSON." : ex.Message});
    }
}
record LabRequest(GraphSetup? Setup,WorldSave? Save,int Steps);
