using Routing.API;
using Economy.API;
using WorldObjects.API;
using Resources.API;
using Resources.Support;
namespace World.Generator;
public record SiteTemplate(int Count,int MinPopulation,int MaxPopulation,decimal MinMoney,decimal MaxMoney,double InitialFoodDays,double InitialWood,double InitialGoods,double StorageCapacity,int MinCaravans,int MaxCaravans);
public sealed record GenerationSettings
{
    public int Width {get;init;}=48;public int Height {get;init;}=48;public double CellMeters {get;init;}=250;public int Seed {get;init;}=421;
    public string Landscape {get;init;}="Plains";public string TerrainPreset {get;init;}="EconomyIteration2";public string PhysicsPreset {get;init;}="NGStandard";
    public SiteTemplate Cities {get;init;}=new(2,500,800,2000,3500,5,500,300,10000,2,3);
    public SiteTemplate Villages {get;init;}=new(6,80,120,100,200,14,50,350,8000,0,0);
    public SiteTemplate Estates {get;init;}=new(3,12,20,800,1200,12,100,20,16000,1,1);
    public int MinimumSiteDistanceCells {get;init;}=4;public int RouteNeighbors {get;init;}=4;
    public double CaravanMetersPerHour {get;init;}=300;public double RouteFeePerCell {get;init;}=.08;public double RouteRiskPerCell {get;init;}=.0015;
    public int InfluenceWarmupIterations {get;init;}=100;public double InfluenceSourcePerHour {get;init;}=80;
    public double InfluenceCapacity {get;init;}=100;public string InfluenceTerrainPreset {get;init;}="InfluenceDemo";
    public Dictionary<string,double> MovementCost {get;init;}=new(){{"meadow",1},{"forest",2},{"mountain",4},{"swamp",5},{"pasture",1},{"settlement",1},{"field",1},{"road",.5},{"bridge",.5},{"woodland",2}};
    public string EconomyPreset {get;init;}="Standard.json";
    // Optional complete scenario-authored site layout, row-major cell indices. Null preserves procedural placement.
    public Dictionary<string,int>? SiteCells {get;init;}
    // Optional exact initial population overrides by site ID. Unlisted sites use their template.
    public Dictionary<string,int>? SitePopulations {get;init;}
    public void Validate(){if(Width<1||Height<1||!double.IsFinite(CellMeters)||CellMeters<=0||MinimumSiteDistanceCells<1||RouteNeighbors<1||!double.IsFinite(CaravanMetersPerHour)||CaravanMetersPerHour<=0||InfluenceWarmupIterations<0||!double.IsFinite(InfluenceCapacity)||InfluenceCapacity<=0||!double.IsFinite(InfluenceSourcePerHour)||InfluenceSourcePerHour<=0||!double.IsFinite(RouteFeePerCell)||RouteFeePerCell<0||!double.IsFinite(RouteRiskPerCell)||RouteRiskPerCell<0||MovementCost.Values.Any(x=>!double.IsFinite(x)||x<=0))throw new ArgumentException("Invalid world generation settings");foreach(var t in new[]{Cities,Villages,Estates})if(t.Count<0||t.MinPopulation<0||t.MaxPopulation<t.MinPopulation||t.MinMoney<0||t.MaxMoney<t.MinMoney||t.MinCaravans<0||t.MaxCaravans<t.MinCaravans||t.StorageCapacity<=0||t.InitialFoodDays<0||t.InitialWood<0||t.InitialGoods<0)throw new ArgumentException("Invalid site template");}
}
public record SiteInitial(Site Site,decimal Money,double Food,double Wood,double Goods,Dictionary<string,double>? InitialStocks=null);
public record GeneratedWorld(GenerationSettings Settings,WorldDefinition NaturalWorld,SiteInitial[] Sites,RouteEdge[] Routes);
public static class WorldGenerator
{
    public static GeneratedWorld Generate(GenerationSettings g,EconomySettings e,string data,IRouteGraphBuilder routing){g.Validate();e.Validate();
        var terrain=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",g.TerrainPreset));var physics=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",g.PhysicsPreset));var landscape=Files.Read<LandscapePreset>(Files.PresetPath(data,"Landscapes",g.Landscape));
        string[] map=MapGenerator.GenerateLandscape(g.Width,g.Height,g.Seed,landscape,terrain.TerrainIds);if(map.Any(t=>t=="field"||t=="settlement"))throw new ArgumentException("The natural map must not contain prepared fields or settlements");
        var world=Files.CreateWorld(data,terrain,physics,g.Width,g.Height,g.CellMeters,1,map);
        var rng=new Random(g.Seed);var locations=Enumerable.Range(0,map.Length).Where(i=>map[i]=="meadow").OrderBy(_=>rng.Next()).ToList();var sites=new List<SiteInitial>();
        double Dist(int a,int b)=>Math.Sqrt(Math.Pow(a%g.Width-b%g.Width,2)+Math.Pow(a/g.Width-b/g.Width,2));
        void Place(SiteKind kind,SiteTemplate t){for(int i=0;i<t.Count;i++){string id=kind.ToString().ToLowerInvariant()+":"+(i+1);int cell;
            if(g.SiteCells!=null){if(!g.SiteCells.TryGetValue(id,out cell)||!locations.Contains(cell)||sites.Any(s=>Dist(s.Site.Cell,cell)<g.MinimumSiteDistanceCells))throw new InvalidOperationException("Invalid explicit site cell: "+id);}
            else cell=locations.FirstOrDefault(c=>sites.All(s=>Dist(s.Site.Cell,c)>=g.MinimumSiteDistanceCells),-1);
            if(cell<0)throw new InvalidOperationException("Cannot place requested "+kind+" count; increase map or reduce spacing");locations.Remove(cell);
            int n=rng.Next(t.MinPopulation,t.MaxPopulation+1),slots=rng.Next(t.MinCaravans,t.MaxCaravans+1);if(g.SitePopulations!=null&&g.SitePopulations.TryGetValue(id,out int exact)){if(exact<0)throw new ArgumentException("Negative site population: "+id);n=exact;}decimal money=decimal.Round(t.MinMoney+(decimal)rng.NextDouble()*(t.MaxMoney-t.MinMoney),2);var site=new Site(id,kind,id,cell,(cell%g.Width+.5)*g.CellMeters,(cell/g.Width+.5)*g.CellMeters,n,slots,kind==SiteKind.Estate?"lord:"+(i+1):null,t.StorageCapacity);sites.Add(new(site,money,Math.Min(t.StorageCapacity,n*e.FoodPerPersonDay*t.InitialFoodDays),Math.Min(t.StorageCapacity,t.InitialWood),Math.Min(t.StorageCapacity,t.InitialGoods)));}}
        if(g.SiteCells!=null&&g.SiteCells.Count!=g.Cities.Count+g.Estates.Count+g.Villages.Count)throw new ArgumentException("Explicit site layout must cover every requested site exactly");
        Place(SiteKind.City,g.Cities);Place(SiteKind.Estate,g.Estates);Place(SiteKind.Village,g.Villages);
        if(g.SitePopulations!=null&&g.SitePopulations.Keys.Any(id=>sites.All(s=>s.Site.Id!=id)))throw new ArgumentException("Population override refers to unknown site");
        var routes=routing.Build(new(g.Width,g.Height,g.CellMeters,g.RouteNeighbors,g.CaravanMetersPerHour,g.RouteFeePerCell,g.RouteRiskPerCell,g.MovementCost),map,sites.Select(s=>new RoutingNode(s.Site.Id,s.Site.Cell)).ToArray());return new(g,world,sites.ToArray(),routes);
    }
}
