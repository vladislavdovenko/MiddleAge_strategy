using Economy.API;
using WorldObjects.API;
using Resources.API;
using Routing.API;
using AI=EconomyAI;
using System.Text.Json;
namespace World.Interactions;

// Boundary adapter only: translate authoritative model state to independent EconomyAI contracts.
// No forecast decision mutates the real world. Trade.cs remains the transaction executor.
public sealed partial class EconomicInteractions
{
    private AI.Policy aiPolicy=new();private bool forecastDirty;
    private double RouteHours(string from,string to)=>from==to?0:routing.FindRoute(from,to,S.RouteRiskWeightHours)?.Hours??double.PositiveInfinity;
    private AI.Flow[] ForecastTrips(Site home,double hour)
    {
        var flows=new List<AI.Flow>();
        foreach(var c in economy.Caravans().Where(c=>c.HomeId==home.Id))
        {
            string from=c.LegTo??c.Node;
            double remaining=c.ActiveEdge!=null?Math.Max(0,c.DueHour-hour):0;
            double time=remaining+RouteHours(from,c.Phase==TripPhase.Outbound?c.Itinerary[1]:home.Id);
            if(c.Phase==TripPhase.Outbound)time+=RouteHours(c.Itinerary[1],home.Id);
            if(!double.IsFinite(time)||time>aiPolicy.HorizonHours)continue;
            double arrival=hour+time;decimal wallet=economy.Money(c.Id);
            var cargo=S.TradeResources.ToDictionary(r=>r,r=>R.GetStored(c.Id,r));
            if(c.Phase==TripPhase.Outbound)
            {
                var route=routing.FindRoute(c.Itinerary[1],home.Id,S.RouteRiskWeightHours);
                double retain=Math.Clamp(1-(route?.Risk??0)*S.CargoLossFraction,0,1);
                // Planned sales/purchases are estimates, not guaranteed deliveries.
                foreach(var l in c.Lines.Where(l=>l.Sell)){double q=Math.Min(l.Quantity,cargo[l.ResourceId]);cargo[l.ResourceId]-=q;wallet+=Coin(q*l.Limit);}
                foreach(var l in c.Lines.Where(l=>!l.Sell&&l.Limit>0)){
                    double q=Math.Min(l.Quantity,Math.Min((double)wallet/l.Limit,Math.Max(0,S.CaravanCapacity-cargo.Values.Sum())));
                    wallet-=Math.Min(wallet,Coin(q*l.Limit));cargo[l.ResourceId]+=q;
                }
                foreach(var r in S.TradeResources)cargo[r]*=retain;
            }
            foreach(var r in S.TradeResources)if(cargo[r]>0)flows.Add(new(arrival,r,cargo[r]));
            flows.Add(new(arrival,Food,0,wallet));
        }
        return flows.ToArray();
    }
    private AI.Snapshot ForecastState(Site site,double hour)
    {
        var sites=objects.Sites();var definition=objects.Definition(site.Id);
        var fields=objects.Fields().Where(f=>f.VillageId==site.Id).ToArray();
        var resources=S.TradeResources.Select(r=>{
            double stock=R.GetStored(site.Id,r),direct=(r==Food?site.Population*S.FoodPerPersonDay:0)+Demand(site,r,sites);
            double norm=direct+definition.Production.Sum(p=>p.InputsPerPersonDay.GetValueOrDefault(r)*site.Population);
            if(r==S.ToolsResource)norm+=fields.Length*S.ToolReplacementPerFieldDay;
            return new AI.Resource(r,stock,stock+R.Room(site.Id,r),direct,definition.Purchases.Contains(r),definition.PreferredExports.Contains(r),norm*aiPolicy.ReserveDays);
        }).ToArray();
        var recipes=definition.Production.Select(p=>new AI.Recipe(p.InputsPerPersonDay,p.OutputsPerPersonDay,p.ScaleByNutrition)).ToArray();
        AI.Farm? farm=null;
        if(fields.Length>0&&definition.DevelopsLand)
        {
            var profiles=R.GetProfiles();
            var foodLayer=profiles.Single(x=>x.ResourceId==S.HarvestResource);
            var toolLayer=profiles.Single(x=>x.ResourceId==S.ToolsResource);
            var fp=foodLayer.TerrainProfiles[S.DevelopmentTargetTerrain];
            var gp=toolLayer.TerrainProfiles[S.DevelopmentTargetTerrain];
            var deps=fp.Dependencies??[];
            var seedDep=deps.FirstOrDefault(d=>d.ResourceId==S.HarvestResource);
            var toolDep=deps.FirstOrDefault(d=>d.ResourceId==S.ToolsResource);
            double other=fields.Average(f=>deps.Where(d=>d.ResourceId!=S.HarvestResource&&d.ResourceId!=S.ToolsResource).Aggregate(1d,(k,d)=>{
                double v=R.Stock(f.Cell,d.ResourceId);return k*(v<d.Minimum?0:d.Floor+(1-d.Floor)*Math.Clamp(v/d.Optimal,0,1));
            }));
            var estates=sites.Where(s=>objects.Definition(s.Id).ReceivesRent).ToArray();
            double rent=fields.Average(f=>RentRecipients(f.Cell,estates).Sum(x=>x.Weight))*S.RentFraction;
            farm=new(S.HarvestResource,S.ToolsResource,fields.Length,fields.Sum(f=>R.Stock(f.Cell,S.HarvestResource)),fields.Sum(f=>R.Stock(f.Cell,S.ToolsResource)),R.Stock(site.Cell,S.ToolsResource),fp.Capacity*fields.Length,
                foodLayer.Physics.Generate?fp.Generation:0,other,seedDep?.Minimum??0,seedDep?.Optimal??Math.Max(1,S.SeedFoodPerField),seedDep?.Floor??1,
                toolDep?.Minimum??0,toolDep?.Optimal??S.ToolsOptimalStock,toolDep?.Floor??1,
                toolLayer.Physics.Absorption?gp.Flat*24:0,foodLayer.Physics.Spoilage?fp.Decay:0,toolLayer.Physics.Spoilage?gp.Decay:0,S.SeedFoodPerField,rent,S.RentPeriodHours,S.SowingDelayHours,S.StorageReleaseRate,
                24,(fp.GenerationOverride??foodLayer.Physics.GenerationModel)==GenerationModel.Saturating);
        }
        var scheduled=ForecastTrips(site,hour).ToList();
        // Estate forecast uses its own observed rent receipts, not hidden stocks of other agents.
        if(definition.ReceivesRent)
        {
            double last=Math.Floor(hour/S.RentPeriodHours)*S.RentPeriodHours;
            var prior=economy.Events().Where(e=>e.Kind=="Rent"&&e.Subject==site.Id&&e.Hour<=hour&&e.Hour>last-3*S.RentPeriodHours).GroupBy(e=>e.Hour).Select(g=>g.Sum(e=>e.Quantity)).ToArray();
            double q=prior.DefaultIfEmpty(0).Average();
            for(double t=last+S.RentPeriodHours;t<=hour+aiPolicy.HorizonHours;t+=S.RentPeriodHours)if(q>0)scheduled.Add(new(t,S.RentResource,q));
        }
        return new(site.Id,hour,site.Population,Food,economy.Money(site.Id),resources,recipes,farm,scheduled.ToArray(),economy.Caravans().Where(c=>c.HomeId==site.Id).Sum(c=>economy.Money(c.Id)));
    }
    private MarketQuote[] ForecastQuotes(Site site)
    {
        var snap=ForecastState(site,R.Hour);
        var offers=AI.Planner.Offers(snap,aiPolicy);
        return snap.Resources.Select(r=>{
            var m=economy.GetMarket(site.Id,r.Id)!;var o=offers.Single(x=>x.Resource==r.Id);
            return new MarketQuote(r.Id,m.Ask,m.Bid,o.Sell,site.Population>0?o.Buy:0,snap.Cash,r.Stock);
        }).ToArray();
    }
    private Candidate? ForecastPlan(Site home,double hour)
    {
        var snap=ForecastState(home,hour);
        var routes=new Dictionary<string,RoutePlan>(StringComparer.Ordinal);
        var markets=new List<AI.Market>();
        foreach(var k in knowledge.Known(home.Id)){
            var report=k.Report;var route=routing.FindRoute(home.Id,report.SiteId,S.RouteRiskWeightHours);if(route==null)continue;
            routes[report.SiteId]=route;markets.Add(new(report.SiteId,route.Hours,route.Risk,report.Quotes.Select(q=>new AI.Quote(q.ResourceId,q.Ask,q.Bid,q.Offer,q.Want,q.Budget)).ToArray()));
        }
        var decision=AI.Planner.Choose(snap,aiPolicy,markets.ToArray(),S.CaravanCapacity,S.MinimumTradeQuantity,S.CargoLossFraction);
        var op=decision.Operation;
        // Compact but machine-readable traces: baseline and chosen 7/14-day checkpoints.
        object Check(AI.Forecast forecast)=>new{score=forecast.Score,points=forecast.Points.Where(p=>Math.Abs(p.Hour-hour-aiPolicy.CheckpointHours)<1e-7||Math.Abs(p.Hour-hour-aiPolicy.HorizonHours)<1e-7).ToArray()};
        Log(hour,"ForecastDecision",home.Id,JsonSerializer.Serialize(new{decision.Reason,decision.Candidates,operation=op,baseline=Check(decision.Baseline),selected=Check(decision.Selected)}));
        if(op==null)return null;
        return new(op.Market,routes[op.Market],op.Lines.Select(l=>new TradeLine(l.Resource,l.Sell,l.Quantity,l.Limit)).ToArray(),op.Cash,0,0);
    }
}
