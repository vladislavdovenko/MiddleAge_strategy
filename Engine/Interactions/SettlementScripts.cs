using Economy.API;
using WorldObjects.API;
using Resources.API;
namespace World.Interactions;
public sealed partial class EconomicInteractions
{
    private (Site Estate,double Weight)[] PaymentShares(int cell){var estates=objects.Sites().Where(s=>objects.Definition(s.Id).ReceivesRent&&s.OwnerId!=null).GroupBy(s=>s.OwnerId!).Select(g=>(Estate:g.OrderBy(e=>Dist(e.Cell,cell)).ThenBy(e=>e.Id,StringComparer.Ordinal).First(),Weight:R.Stock(cell,InfluenceId(g.Key)))).ToArray();
        double capacity=R.GetInfluenceGroups().Single(g=>g.Id=="political").Capacity;return estates.Where(x=>x.Weight>0).Select(x=>(x.Estate,x.Weight/capacity)).ToArray();}
    private double PaidQuantity(Site payer,int cell,string r,double desired,string? store,string reason){
        double q=Math.Min(Math.Max(0,desired),R.Stock(cell,r));if(store!=null)q=Math.Min(q,R.Room(store,r));if(q<=0)return 0;
        double price=economy.GetMarket(payer.Id,r)?.Ask??S.BasePrice*S.ResourceBasePriceMultipliers.GetValueOrDefault(r,1);// Own cultivated food is exempt from local access payment; periodic rent remains unchanged.
        bool ownFieldFood=r==Food&&objects.Fields().Any(f=>f.Cell==cell&&f.VillageId==payer.Id);
        var shares=PaymentShares(cell).Where(x=>!ownFieldFood&&x.Estate.Id!=payer.Id).ToArray();double unit=price*shares.Sum(x=>x.Weight);
        if(unit>0)q=Math.Min(q,(double)economy.Money(payer.Id)/unit);if(q<=0)return 0;
        var payments=shares.Select(x=>(x.Estate.Id,Amount:Coin(q*price*x.Weight))).ToArray();if(payments.Sum(x=>x.Amount)>economy.Money(payer.Id))return 0;
        if(store==null)R.RemoveResource(cell,r,q,reason);else R.CollectIntoStore(cell,store,r,q,reason);
        foreach(var pay in payments)if(pay.Amount>0){economy.TransferMoney(payer.Id,pay.Id,pay.Amount);Log(R.Hour,"LocalPayment",payer.Id,$"recipient={pay.Id}; resource={r}; cell={cell}",q,pay.Amount);}return q;
    }
    private double TakePaidField(Site site,int cell,string r,double q,string reason)=>PaidQuantity(site,cell,r,q,null,reason);
    private double CollectPaidField(Site site,int cell,string r,double q){double got=PaidQuantity(site,cell,r,q,site.Id,"Local paid intake");if(r==Food)localFoodCollected[site.Id]=localFoodCollected.GetValueOrDefault(site.Id)+got;return got;}
    private double ToolDemand(Site site,string r){if(r!=S.ToolsResource||!objects.Definition(site.Id).DevelopsLand)return 0;var fields=objects.Fields().Where(f=>f.VillageId==site.Id).ToArray();double missing=Math.Max(0,fields.Sum(f=>Math.Max(0,S.ToolsOptimalStock-R.Stock(f.Cell,r)))-R.Stock(site.Cell,r));return fields.Length*S.ToolReplacementPerFieldDay+missing/S.PriceTargetDays;}
    private void ReviewStorage(){var sites=objects.Sites();foreach(var site in sites)foreach(var r in S.TradeResources){
        double stock=R.GetStored(site.Id,r);double reserve=DailyDemand(site,r,sites)*S.ReserveMarketDays;double release=0;
        if(r==S.ToolsResource&&objects.Definition(site.Id).DevelopsLand){double shortage=objects.Fields().Where(f=>f.VillageId==site.Id).Sum(f=>Math.Max(0,S.ToolsOptimalStock-R.Stock(f.Cell,r)));shortage=Math.Max(0,shortage-R.Stock(site.Cell,r));release=Math.Min(shortage,Math.Max(0,stock-Demand(site,r,sites)*S.ReserveMarketDays));}
        // Output quota is independent of intake; controlled paid intake uses explicit API, never a free automatic channel.
        var prior=R.GetStorageChannel(site.Id,r);if(release>0){
            // Explicit bounded delivery uses the existing release API; passive equilibrium remains unchanged.
            double q=Math.Min(release,S.StorageReleaseRate*S.StorageReviewHours);R.SetStorageChannel(new(site.Id,r,false,true,0,0,0,q));R.ReleaseStoredToCell(site.Id,site.Cell,r,q,"Settlement distribution");R.SetStorageChannel(new(site.Id,r,false,false,0,0,0,0));continue;
        }
        R.SetStorageChannel(new(site.Id,r,false,false,0,0,0,0));
        if(r==S.ToolsResource&&objects.Definition(site.Id).DevelopsLand)continue;
        double available=R.Stock(site.Cell,r);double target=objects.Definition(site.Id).PreferredExports.Contains(r)?R.Room(site.Id,r):Math.Max(0,reserve-stock);
        if(!prior.Release&&target>0&&available>0){R.SetStorageChannel(new(site.Id,r,true,false,0,0,target,0));CollectPaidField(site,site.Cell,r,target);R.SetStorageChannel(new(site.Id,r,false,false,0,0,0,0));}
    }}
}
