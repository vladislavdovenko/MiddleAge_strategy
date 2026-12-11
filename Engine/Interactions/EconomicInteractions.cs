using Routing.API;
using Economy.API;
using WorldObjects.API;
using Knowledge.API;
using Resources.API;
using World.Contracts;
using System.Text.Json;
namespace World.Interactions;
public sealed partial class EconomicInteractions:IWorldModule
{
    private readonly Func<IResourceModel> resource;
    private readonly IObjectModel objects;private readonly IEconomyModel economy;private readonly IKnowledgeModel knowledge;private readonly int seed;private readonly IRoutingModel routing;
    private IResourceModel R=>resource();private EconomySettings S= new();private double next=1;
    public EconomicInteractions(Func<IResourceModel> resource,IObjectModel objects,IEconomyModel economy,IKnowledgeModel knowledge,IRoutingModel routing,int seed,EconomyAI.Policy? policy=null){aiPolicy=policy??new();aiPolicy.Validate();this.resource=resource;this.objects=objects;this.economy=economy;this.knowledge=knowledge;this.seed=seed;this.routing=routing;S=economy.Settings;}
    public string Id=>"world.economic-interactions";public int Version=>2;public IReadOnlyList<string> Dependencies=>["resources","objects","economy","knowledge","routing"];public double? NextHour=>next;
    private string Food=>S.FoodResource;
    private static string InfluenceId(string owner)=>"influence:"+owner;
    public void Initialize(){ReviewMarkets(0);SendReports(0);ReconcileLand(0);}
    public void Tick(double hour){S=economy.Settings;
        FinishDevelopment(hour);if(hour%S.RentPeriodHours==0)HarvestFields(hour);if(hour>=S.RentPeriodHours&&hour%S.RentPeriodHours==S.SowingDelayHours)SowFields(hour);ConsumeAndProduce(hour);if(hour%S.StorageReviewHours==0)ReviewStorage();
        if(hour%24==0){ReportLocalFood(hour);ReviewPopulation(hour);}
        if(hour%S.LandReviewHours==0)ReconcileLand(hour);
        if(hour%S.MarketReviewHours==0)ReviewMarkets(hour);
        AdvanceCaravans(hour);
        if(hour%S.MarketReportHours==0)SendReports(hour);
        if(aiPolicy.Enabled?(hour%24==0||hour%S.RentPeriodHours==0||(hour>=S.RentPeriodHours&&hour%S.RentPeriodHours==S.SowingDelayHours)||forecastDirty):hour%S.TradeReviewHours==0)Dispatch(hour);forecastDirty=false;
        if(economy.TotalMoney!=economy.InitialMoney)throw new InvalidOperationException("Money conservation failure");next=hour+1;
    }
    private Dictionary<int,double> rentBaseline=new();
    private Dictionary<string,double> localFood=new(),localFoodCollected=new(),foodNeed=new();
    public record InteractionState(double Next,Dictionary<int,double> RentBaseline,Dictionary<string,double> LocalFood,Dictionary<string,double> LocalFoodCollected,Dictionary<string,double> FoodNeed,EconomyAI.Policy? AiPolicy=null);
    public JsonElement Capture()=>StateJson.Pack(new InteractionState(next,rentBaseline,localFood,localFoodCollected,foodNeed,aiPolicy));public void Restore(JsonElement value){var state=StateJson.Unpack<InteractionState>(value);next=state.Next;rentBaseline=state.RentBaseline;localFood=state.LocalFood;localFoodCollected=state.LocalFoodCollected;foodNeed=state.FoodNeed;aiPolicy=state.AiPolicy??aiPolicy;aiPolicy.Validate();S=economy.Settings;}
    private double Dist(int a,int b)=>Math.Sqrt(Math.Pow(a%R.Width-b%R.Width,2)+Math.Pow(a/R.Width-b/R.Width,2));
    private LandPolicy Land=>new(S.HouseholdPeople,S.VillageRadiusCells,S.DevelopmentFoodCost,S.DevelopmentHoursPerCell,S.DevelopmentReserveDays,S.DevelopmentSourceTerrain,S.DevelopmentTargetTerrain);
    private int DesiredFields(Site v)=>objects.DesiredFields(v,Land);
    private int FamilyPeople(Site v,int index)=>objects.FamilyPeople(v,index,Land);
    private void Log(double h,string kind,string subject,string detail,double q=0,decimal money=0)=>economy.Record(h,kind,subject,detail,q,money);
    private void FinishDevelopment(double hour){var map=R.GetTerrainIds();foreach(var d in objects.Pending().Where(x=>x.DueHour<=hour).OrderBy(d=>d.DueHour).ThenBy(d=>d.Cell)){if(map[d.Cell]!=Land.SourceTerrain){objects.CancelDevelopment(d.Cell);Log(hour,"DevelopmentCancelled",d.VillageId,"Terrain changed; spent preparation resources not refunded",d.FoodCost);continue;}
        R.SetCellType(d.Cell,Land.FieldTerrain);objects.CompleteDevelopment(d.Cell,hour);SeedNewField(d.VillageId,d.Cell,hour);Log(hour,"FieldCreated",d.VillageId,$"cell={d.Cell}; started={d.StartedHour}; due={d.DueHour}",1);}}
    private void ReconcileLand(double hour){var villages=objects.Sites().Where(s=>objects.Definition(s.Id).DevelopsLand).ToArray();
        foreach(var v in villages){var fields=objects.Fields().Where(f=>f.VillageId==v.Id).OrderByDescending(f=>Dist(f.Cell,v.Cell)).ThenByDescending(f=>f.Cell).ToList();var pending=objects.Pending().Where(f=>f.VillageId==v.Id).OrderByDescending(f=>Dist(f.Cell,v.Cell)).ThenByDescending(f=>f.Cell).ToList();int excess=fields.Count+pending.Count-DesiredFields(v);
            foreach(var p in pending.Take(Math.Max(0,excess))){objects.CancelDevelopment(p.Cell);excess--;Log(hour,"DevelopmentCancelled",v.Id,$"Population fell; cell={p.Cell}",p.FoodCost);}
            foreach(var f in fields.Take(Math.Max(0,excess))){rentBaseline.Remove(f.Cell);R.SetGenerationEnabled(f.Cell,S.HarvestResource,true);R.SetCellType(f.Cell,Land.SourceTerrain);objects.AbandonField(f.Cell);Log(hour,"FieldAbandoned",v.Id,$"cell={f.Cell}; stock retained",R.Stock(f.Cell,Food));}}
        // All competing claims are ranked by distance, then stable cell and site ID. No duplicate cell ownership.
        var occupied=objects.Fields().Select(f=>f.Cell).Concat(objects.Pending().Select(f=>f.Cell)).Concat(objects.Sites().Select(s=>s.Cell)).ToHashSet();var map=R.GetTerrainIds();var needed=villages.ToDictionary(v=>v.Id,v=>Math.Max(0,DesiredFields(v)-objects.Fields().Count(f=>f.VillageId==v.Id)-objects.Pending().Count(p=>p.VillageId==v.Id)));
        var candidates=objects.LandCandidates(R.Width,R.Height,map,Land,villages.Where(v=>needed[v.Id]>0).ToArray());
        foreach(var c in candidates){if(needed[c.VillageId]<=0||occupied.Contains(c.Cell))continue;double reserve=objects.Get(c.VillageId).Population*S.FoodPerPersonDay*S.DevelopmentReserveDays;if(R.GetStored(c.VillageId,Food)-reserve<S.DevelopmentFoodCost)continue;double due=hour+objects.DevelopmentDuration(c.Distance,Land);var task=new Development(c.Cell,c.VillageId,hour,due,S.DevelopmentFoodCost);if(!objects.TryStartDevelopment(task))continue;R.WithdrawStored(c.VillageId,Food,S.DevelopmentFoodCost,"Land development");occupied.Add(c.Cell);needed[c.VillageId]--;Log(hour,"DevelopmentStarted",c.VillageId,$"cell={c.Cell}; due={due}",S.DevelopmentFoodCost);}
    }
    private (Site Estate,double Weight)[] RentRecipients(int cell,Site[] estates){var owners=estates.Where(e=>e.OwnerId!=null).GroupBy(e=>e.OwnerId!,StringComparer.Ordinal).Select(g=>(Estate:g.OrderBy(e=>Dist(e.Cell,cell)).ThenBy(e=>e.Id,StringComparer.Ordinal).First(),Weight:R.Stock(cell,InfluenceId(g.Key)))).Where(x=>x.Weight>0).ToArray();return economy.NormalizeRent(owners.Select(x=>new RentWeight(x.Estate.Id,x.Weight)).ToArray(),R.GetInfluenceGroups().Single(g=>g.Id=="political").Capacity-owners.Sum(x=>x.Weight)).Select(x=>(objects.Get(x.EstateId),x.Influence)).ToArray();}
    private void ConsumeAndProduce(double hour){var sites=objects.Sites();var fields=objects.Fields().GroupBy(f=>f.VillageId).ToDictionary(g=>g.Key,g=>g.OrderBy(f=>f.Cell).ToArray());
        foreach(var v in sites){
            double need=v.Population*S.FoodPerPersonDay/24;
            double received=ConsumeVillageOrStore(v,fields.GetValueOrDefault(v.Id,[]),need,hour);
            objects.RecordNutrition(v.Id,need,received);
            var definition=objects.Definition(v.Id);
            foreach(var r in definition.ConsumptionPerPersonDay.Keys.Concat(definition.FixedDemandPerDay.Keys).Concat(definition.DemandPerDependentFamilyDay.Keys).Distinct(StringComparer.Ordinal))R.TakeStore(v.Id,r,Demand(v,r,sites)/24,"Local resource consumption");
            foreach(var recipe in definition.Production){var plan=economy.PlanProduction(v.Population,recipe.ScaleByNutrition&&need>0?received/need:1,recipe.InputsPerPersonDay,recipe.OutputsPerPersonDay,recipe.InputsPerPersonDay.Keys.ToDictionary(r=>r,r=>R.GetStored(v.Id,r)),recipe.OutputsPerPersonDay.Keys.ToDictionary(r=>r,r=>R.Room(v.Id,r)));foreach(var input in plan.Inputs.Where(x=>x.Amount>0))R.WithdrawStored(v.Id,input.ResourceId,input.Amount,"Production input: "+recipe.Id);foreach(var output in plan.Outputs.Where(x=>x.Amount>0))R.DepositStored(v.Id,output.ResourceId,output.Amount,"Production output: "+recipe.Id);}
        }}
    private void ReportLocalFood(double hour){foreach(var site in objects.Sites()){
        double need=foodNeed.GetValueOrDefault(site.Id),direct=localFood.GetValueOrDefault(site.Id),collected=localFoodCollected.GetValueOrDefault(site.Id);Log(hour,"LocalFoodDaily",site.Id,$"need={need:R}; direct={direct:R}; collected={collected:R}; direct_plus_collected_over_need={(need>0?(direct+collected)/need:0):R}",direct+collected);
        }localFood.Clear();localFoodCollected.Clear();foodNeed.Clear();}
    private double Demand(Site site,string resource,Site[] sites){var d=objects.Definition(site.Id);double demand=site.Population*d.ConsumptionPerPersonDay.GetValueOrDefault(resource)+d.FixedDemandPerDay.GetValueOrDefault(resource);double perFamily=d.DemandPerDependentFamilyDay.GetValueOrDefault(resource);if(perFamily>0){var estates=sites.Where(s=>objects.Definition(s.Id).ReceivesRent).ToArray();double share=0;foreach(var f in objects.Fields())share+=RentRecipients(f.Cell,estates).Where(r=>r.Estate.Id==site.Id).Sum(r=>r.Weight);demand+=share*perFamily;}return demand;}
    private void ReviewPopulation(double hour){var policy=new DemographicPolicy(S.HungerGraceDays,S.HungerDeathPerDay,S.GrowthAfterFedDays,S.GrowthPerYear);foreach(var site in objects.Sites()){var c=objects.ReviewPopulation(site.Id,policy);if(c.Deaths>0||c.Births>0)Log(hour,"PopulationChanged",site.Id,$"births={c.Births}; deaths={c.Deaths}; deficit={c.Deficit:F3}",c.Births-c.Deaths);}}
}
