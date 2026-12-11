using Routing.API;
using Routing.Core;
using Economy.API;
using Economy.Core;
using Knowledge.API;
using Knowledge.Core;
using WorldObjects.API;
using WorldObjects.Core;
using Resources.API;
using Resources.Core;
using Resources.Support;
using World.Contracts;
using World.Generator;
using World.Interactions;
using World.Simulator;
namespace World.Builder;
public sealed class BuiltWorld
{
    public GenerationSettings Generation {get;}
    public WorldSimulator Simulator {get;}
    private readonly ResourceModule resources;
    public IResourceModel Resources=>resources.Model;
    public IObjectModel Objects {get;}
    public IEconomyModel Economy {get;}
    public IKnowledgeModel Knowledge {get;}
    public IRoutingModel Routing {get;}
    internal BuiltWorld(GenerationSettings generation,WorldSimulator simulator,ResourceModule resources,IObjectModel objects,IEconomyModel economy,IKnowledgeModel knowledge,IRoutingModel routing){Routing=routing;Generation=generation;Simulator=simulator;this.resources=resources;Objects=objects;Economy=economy;Knowledge=knowledge;}
    public SimulationSave Capture()=>new(3,Generation,Simulator.Capture());
}
public record SimulationSave(int Schema,GenerationSettings Generation,WorldSave World);
public static class WorldBuilder
{
    public static BuiltWorld Build(GeneratedWorld initial,EconomySettings economySettings,string data){economySettings.Validate();var g=initial.Settings;g.Validate();var natural=initial.NaturalWorld;var sites=initial.Sites.Select(s=>s.Site).ToArray();var definitions=Files.Read<SiteDefinition[]>(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(data)!)!,"WorldObjects","Data",Files.SafeName(Path.GetFileNameWithoutExtension(economySettings.ObjectCatalog))+".json"));
        var model=new ObjectModel(sites,definitions);foreach(var d in definitions){var ids=d.PreferredExports.Concat(d.Purchases).Concat(d.ConsumptionPerPersonDay.Keys).Concat(d.FixedDemandPerDay.Keys).Concat(d.DemandPerDependentFamilyDay.Keys).Concat(d.Production.SelectMany(r=>r.InputsPerPersonDay.Keys.Concat(r.OutputsPerPersonDay.Keys)));if(ids.Any(r=>!economySettings.TradeResources.Contains(r)))throw new ArgumentException("Object catalog references unavailable trade resource: "+d.Id);var rates=d.ConsumptionPerPersonDay.Values.Concat(d.FixedDemandPerDay.Values).Concat(d.DemandPerDependentFamilyDay.Values).Concat(d.Production.SelectMany(r=>r.InputsPerPersonDay.Values.Concat(r.OutputsPerPersonDay.Values)));if(rates.Any(x=>!double.IsFinite(x)||x<0))throw new ArgumentException("Invalid object catalog rates: "+d.Id);}
        if(economySettings.TradeResources.Any(r=>!natural.Resources.Any(x=>x.Id==r)))throw new ArgumentException("Trade resource missing from resource profile");var map=natural.TerrainIds.ToArray();foreach(var site in sites)map[site.Cell]="settlement";
        // Warm up only the competitive influence layers. Material resources and game time remain unchanged.
        var it=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",g.InfluenceTerrainPreset));var ip=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",g.InfluenceTerrainPreset));var influenceIds=sites.Where(s=>s.OwnerId!=null&&model.Definition(s.Id).GeneratesInfluence).Select(s=>s.OwnerId!).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).Select(id=>"influence:"+id).Append("influence_neutral").ToArray();
        var influenceTypes=influenceIds.Select((id,i)=>new ResourceType(id,id,"influence",id=="influence_neutral"?"#A0A5AB":$"#{(0x234567u+(uint)i*0x9e3779u)%0xffffffu:X6}")).ToArray();
        var influenceLayers=influenceIds.Select(id=>{string template=id=="influence_neutral"?"influence_neutral":"influence_a";return new LayerDefinition(id,ip.Layers[template],natural.Terrains.ToDictionary(t=>t.Id,t=>it.Profiles[template][t.Id] with{Capacity=g.InfluenceCapacity,Initial=id=="influence_neutral"?Math.Min(g.InfluenceCapacity,it.Profiles[template][t.Id].Initial):0}));}).ToArray();
        var influenceDefinition=new WorldDefinition(natural.Width,natural.Height,natural.CellMeters,0,natural.StepHours,map,natural.Terrains,influenceTypes,influenceLayers);
        IResourceModelFactory factory=new ResourceModelFactory();var warm=factory.Create(influenceDefinition);RegisterInfluence(warm,sites.Where(s=>model.Definition(s.Id).GeneratesInfluence).ToArray(),g,influenceIds);
        if(g.InfluenceWarmupIterations>0)warm.AdvanceTo(g.InfluenceWarmupIterations*natural.StepHours);
        var initialStocks=natural.InitialStocks?.ToDictionary(x=>x.Key,x=>x.Value.ToArray())??new Dictionary<string,double[]>();foreach(var layer in natural.Layers)if(!initialStocks.ContainsKey(layer.ResourceId))initialStocks[layer.ResourceId]=natural.TerrainIds.Select(t=>layer.TerrainProfiles[t].Initial).ToArray();
        foreach(var id in influenceIds)initialStocks[id]=warm.GetStocks(id);
        var final=natural with{TerrainIds=map,Resources=natural.Resources.Concat(influenceTypes).ToArray(),Layers=natural.Layers.Concat(influenceLayers).ToArray(),InitialStocks=initialStocks};var resource=factory.Create(final);RegisterInfluence(resource,sites.Where(s=>model.Definition(s.Id).GeneratesInfluence).ToArray(),g,influenceIds);
        foreach(var site in initial.Sites){string type="store:"+site.Site.Id;resource.RegisterObjectType(new(type,"Protected site storage",[],[],economySettings.TradeResources.Select(r=>new StoragePort(r,site.Site.StorageCapacity)).ToArray()));resource.CreateObject(new(site.Site.Id,type,site.Site.Cell));foreach(var r in economySettings.TradeResources){double amount=site.InitialStocks?.GetValueOrDefault(r)??(r==economySettings.FoodResource?site.Food:r=="wood"?site.Wood:r=="goods"?site.Goods:0);if(amount>0)resource.DepositStored(site.Site.Id,r,amount,"Initial site stock");}}
        resource.RegisterObjectType(new("caravan-store","In-transit isolated cargo",[],[],economySettings.TradeResources.Select(r=>new StoragePort(r,economySettings.CaravanCapacity)).ToArray()));
        var result=Compose(g,factory,resource,model,new EconomyModel(economySettings,initial.Sites.Select(s=>new Wallet(s.Site.Id,s.Money))),new RoutingModel(initial.Routes),new KnowledgeModel(),initialize:true,policy:LoadPolicy(data));return result;
    }
    private static EconomyAI.Policy LoadPolicy(string data){var path=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(data)!)!,"EconomyAI","Data","Policy.json");return File.Exists(path)?Files.Read<EconomyAI.Policy>(path):new();}
    private static void RegisterInfluence(IResourceModel model,Site[] sites,GenerationSettings g,string[] ids){model.AddInfluenceGroup(new("political",g.InfluenceCapacity,ids));foreach(var owner in sites.Where(s=>s.OwnerId!=null).GroupBy(s=>s.OwnerId!,StringComparer.Ordinal)){string type="source:"+owner.Key;model.RegisterObjectType(new(type,"Residence political influence",[],[new Quantity("influence:"+owner.Key,g.InfluenceSourcePerHour)]));foreach(var site in owner)model.CreateObject(new("influence-source:"+site.Id,type,site.Cell));}}
    private static BuiltWorld Compose(GenerationSettings g,IResourceModelFactory factory,IResourceModel resource,ObjectModel objects,EconomyModel economy,RoutingModel routing,KnowledgeModel knowledge,bool initialize,EconomyAI.Policy? policy=null){var adapter=new ResourceModule(factory,resource);var interactions=new EconomicInteractions(()=>adapter.Model,objects,economy,knowledge,routing,g.Seed,policy);var sim=new WorldSimulator([adapter,objects,economy,knowledge,routing,interactions]);var world=new BuiltWorld(g,sim,adapter,objects,economy,knowledge,routing);if(initialize)interactions.Initialize();return world;}
    public static BuiltWorld Restore(SimulationSave save){if(save.Schema!=3||save.World.Schema!=1)throw new InvalidDataException("Incompatible simulation save");System.Text.Json.JsonElement JsonElementFor(string id)=>save.World.Modules.Single(x=>x.Id==id).State;
        var factory=new ResourceModelFactory();var resource=factory.Restore(StateJson.Unpack<Snapshot>(JsonElementFor("resources")));var objectState=StateJson.Unpack<ObjectStateData>(JsonElementFor("objects"));var economyState=StateJson.Unpack<EconomyState>(JsonElementFor("economy"));var world=Compose(save.Generation,factory,resource,new ObjectModel(objectState.Sites,objectState.Definitions),new EconomyModel(economyState.Settings,economyState.Wallets),new RoutingModel(StateJson.Unpack<RouteEdge[]>(JsonElementFor("routing"))),new KnowledgeModel(),initialize:false);world.Simulator.Restore(save.World);return world;}
}
