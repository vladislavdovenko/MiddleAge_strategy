using System.Text.Json;
using System.Text.Json.Serialization;
using Resources.API;
namespace Resources.Support;

public record TerrainPreset(string Id,string Name,string Description,string[] TerrainIds,string[] ResourceIds,Dictionary<string,Dictionary<string,CellProfile>> Profiles);
public record PhysicsPreset(string Id,string Name,string Description,Dictionary<string,Physics> Layers,InfluenceGroup[]? InfluenceGroups=null);
public record ObjectPreset(string Id,string Name,string Description,ObjectDefinition[] Types);
public record ExperimentPreset(string Id,string Name,string TerrainPresetId,string PhysicsPresetId,string ObjectPresetId,int Width,int Height,double CellMeters,double StepHours,int Seed,string FillTerrainId);
public record HistoryPoint(double Hour,string ResourceId,double Field,double Storage,double Generated,double Consumed,double Lost,double Displaced,double Residual);
public record SaveFile(int SchemaVersion,string Id,string Name,string? ParentId,double? ForkHour,Snapshot State,HistoryPoint[]? History=null);
public static class Files
{
    public static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,Converters={new JsonStringEnumConverter()}};
    public static T Read<T>(string path)=>JsonSerializer.Deserialize<T>(File.ReadAllText(path),Json)??throw new InvalidDataException(path+": empty JSON");
    public static void Write<T>(string path,T data){path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path)!);string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,JsonSerializer.Serialize(data,Json)+Environment.NewLine);File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    public static string SafeName(string id){if(!System.Text.RegularExpressions.Regex.IsMatch(id,"^[A-Za-z0-9_-]{1,80}$"))throw new ArgumentException("File ID must use A-Z, 0-9, _ or -");return id;}
    public static string FindData(string? requested=null){if(requested!=null)return Path.GetFullPath(requested);string[] candidates=[Path.Combine(AppContext.BaseDirectory,"Data"),Path.Combine(Environment.CurrentDirectory,"Data"),Path.Combine(Environment.CurrentDirectory,"..","Data")];return candidates.FirstOrDefault(p=>File.Exists(Path.Combine(p,"Definitions","TerrainTypes.json")))??throw new DirectoryNotFoundException("Resource Lab Data folder not found");}
    public static string PresetPath(string root,string category,string id)=>Path.Combine(root,"Presets",category,SafeName(id)+".json");
    public static string[] List(string root,string category)=>Directory.Exists(Path.Combine(root,"Presets",category))?Directory.GetFiles(Path.Combine(root,"Presets",category),"*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().OrderBy(x=>x,StringComparer.Ordinal).ToArray():[];
    public static bool Supports(TerrainPreset terrain, PhysicsPreset physics) =>
        terrain.ResourceIds.All(physics.Layers.ContainsKey) &&
        (physics.InfluenceGroups ?? []).All(group => group.ResourceIds.All(terrain.ResourceIds.Contains));

    public static bool Supports(TerrainPreset terrain, ObjectPreset objects) =>
        objects.Types.All(type =>
            type.Inputs.Concat(type.Outputs).All(entry => terrain.ResourceIds.Contains(entry.ResourceId)) &&
            (type.Storage ?? []).All(entry => terrain.ResourceIds.Contains(entry.ResourceId)));

    public static WorldDefinition CreateWorld(string root,TerrainPreset terrain,PhysicsPreset physics,int width,int height,double cellMeters,double stepHours,string[] map,double start=0){if (!Supports(terrain,physics)) throw new InvalidDataException($"Фізика «{physics.Name}» несумісна з ресурсами набору «{terrain.Name}».");var allT=Read<TerrainType[]>(Path.Combine(root,"Definitions","TerrainTypes.json"));var allR=Read<ResourceType[]>(Path.Combine(root,"Definitions","ResourceTypes.json"));var t=terrain.TerrainIds.Select(id=>allT.Single(x=>x.Id==id)).ToArray();var r=terrain.ResourceIds.Select(id=>allR.Single(x=>x.Id==id)).ToArray();var ls=r.Select(x=>new LayerDefinition(x.Id,physics.Layers[x.Id],terrain.Profiles[x.Id])).ToArray();return new(width,height,cellMeters,start,stepHours,map,t,r,ls);}
    public static TerrainPreset ExtractTerrain(string id,string name,IResourceModel model)=>new(id,name,"From experiment; type profiles only",model.GetTerrains().Select(t=>t.Id).ToArray(),model.GetResources().Select(r=>r.Id).ToArray(),model.GetProfiles().ToDictionary(l=>l.ResourceId,l=>l.TerrainProfiles));
    public static PhysicsPreset ExtractPhysics(string id,string name,IResourceModel model)=>new(id,name,"From experiment",model.GetProfiles().ToDictionary(l=>l.ResourceId,l=>l.Physics),model.GetInfluenceGroups());
    public static ObjectPreset ExtractObjects(string id,string name,IResourceModel model)=>new(id,name,"From experiment",model.GetObjectTypes());
    public static SaveFile ReadSave(string file){var s=Read<SaveFile>(file);if(s.SchemaVersion!=1)throw new InvalidDataException("Unsupported save schema");return s;}
    public static void Save(string path,string id,string name,string? parent,double? forkHour,IResourceModel model,HistoryPoint[]? history=null)=>Write(path,new SaveFile(1,id,name,parent,forkHour,model.CaptureState(),history));
}
