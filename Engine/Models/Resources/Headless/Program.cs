using System.Diagnostics;
using System.Globalization;
using Resources.API;
using Resources.Core;
using Resources.Support;
// dotnet run --project Headless -- [data-root] [experiment-id] [hours] [csv-path]
try
{
    string data=Files.FindData(args.Length>0?args[0]:null),id=args.Length>1?args[1]:"Legacy";
    double hours=args.Length>2?double.Parse(args[2],CultureInfo.InvariantCulture):24;
    string output=args.Length>3?args[3]:"headless.csv";
    var e=Files.Read<ExperimentPreset>(Files.PresetPath(data,"Experiments",id));
    var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",e.TerrainPresetId));
    var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",e.PhysicsPresetId));
    var o=Files.Read<ObjectPreset>(Files.PresetPath(data,"Objects",e.ObjectPresetId));
    var map=Enumerable.Repeat(e.FillTerrainId,checked(e.Width*e.Height)).ToArray();
    IResourceModel m=new ResourceModelFactory().Create(Files.CreateWorld(data,t,p,e.Width,e.Height,e.CellMeters,e.StepHours,map));
    foreach(var d in o.Types)m.RegisterObjectType(d);
    foreach(var g in p.InfluenceGroups??[])m.AddInfluenceGroup(g);
    var clock=Stopwatch.StartNew();
    using var writer=new StreamWriter(output);writer.WriteLine("hour,resource,field,storage,initial,external_in,external_out,generated,consumed,lost,displaced,residual");
    void Report(){foreach(var r in m.GetResources()){var s=m.GetSummary(r.Id);var b=s.Balance;writer.WriteLine(FormattableString.Invariant($"{m.Hour:R},{r.Id},{s.Stock:R},{s.IsolatedStock:R},{b.Initial:R},{b.ExternalIn:R},{b.ExternalOut:R},{b.Generated:R},{b.Consumed:R},{b.Lost:R},{b.Displaced:R},{s.Residual:R}"));}}
    if(!double.IsFinite(hours)||hours<0)throw new ArgumentException("Invalid hours");Report();double end=m.Hour+hours;int steps=0;while(m.Hour<end){m.AdvanceTo(Math.Min(end,m.NextUpdateHour));Report();steps++;}clock.Stop();
    Files.Save(Path.ChangeExtension(output,".save.json"),"headless",id,null,null,m);Console.WriteLine($"{steps} updates, {e.Width}x{e.Height}, {m.GetResources().Length} layers; {clock.Elapsed.TotalSeconds:F3} s; {output}");
    return 0;
}
catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
