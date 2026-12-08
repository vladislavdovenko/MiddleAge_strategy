using Economy.API;
using World.Contracts;
using System.Text.Json;
namespace Economy.Core;
public sealed class EconomyModel:IEconomyModel,IWorldModule
{
    private EconomySettings settings;
    private Dictionary<string,decimal> wallets;
    private Dictionary<(string,string),Market> markets=new();
    private Dictionary<string,Caravan> caravans=new();
    private List<EconomicEvent> events=[];private long sequence,nextCaravan;
    public EconomyModel(EconomySettings settings,IEnumerable<Wallet> funds){settings.Validate();this.settings=StateJson.Copy(settings);wallets=funds.ToDictionary(w=>w.Id,w=>w.Coins,StringComparer.Ordinal);if(wallets.Values.Any(x=>x<0))throw new ArgumentException("Invalid funds");InitialMoney=TotalMoney;}
    public string Id=>"economy";public int Version=>3;public IReadOnlyList<string> Dependencies=>[];public double? NextHour=>null;public void Tick(double hour)=>throw new InvalidOperationException();
    public EconomySettings Settings=>StateJson.Copy(settings);public decimal InitialMoney{get;private set;}public decimal TotalMoney=>wallets.Values.Sum();
    public decimal Money(string id)=>wallets[id];public Wallet[] Wallets()=>wallets.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new Wallet(x.Key,x.Value)).ToArray();
    public void OpenWallet(string id)=>wallets.Add(id,0);public void CloseWallet(string id){if(wallets[id]!=0)throw new InvalidOperationException("Nonempty wallet");wallets.Remove(id);}
    public void TransferMoney(string from,string to,decimal amount){if(amount<0||amount>wallets[from]||!wallets.ContainsKey(to))throw new InvalidOperationException("Payment cannot execute");if(from==to)return;decimal next=wallets[to]+amount;wallets[from]-=amount;wallets[to]=next;}
    public Market ReviewMarket(string site,string resource,double stock,double daily,double reserve){var m=LegacyPricing.Review(settings,site,resource,stock,Math.Max(settings.MinimumDailyDemand,daily),GetMarket(site,resource),reserve);SetMarket(m);return m;}
    public MarketQuote QuoteMarket(string site,string resource,double stock,double room,bool preferredExport,bool mayBuy){var m=GetMarket(site,resource)??throw new InvalidOperationException("Market missing");double reserve=preferredExport?m.Reserve:Math.Max(m.Reserve,m.DailyDemand*settings.PriceTargetDays);double offer=Math.Max(0,stock-reserve);double want=mayBuy?Math.Max(0,Math.Min(room,m.DailyDemand*settings.PriceTargetDays-stock)):0;return new(resource,m.Ask,m.Bid,offer,want,Money(site),stock);}
    public TradePlan? PlanTrade(TradePlanInput input)=>TradePlanner.Plan(settings,input);
    public RentWeight[] NormalizeRent(RentWeight[] owners,double neutral){double total=neutral+owners.Sum(x=>x.Influence);return total<=0?[]:owners.Select(x=>x with{Influence=x.Influence/total}).ToArray();}
    public ProductionPlan PlanProduction(int population,double nutrition,Dictionary<string,double> inputs,Dictionary<string,double> outputs,Dictionary<string,double> stocks,Dictionary<string,double> room)=>Production.Plan(population,nutrition,inputs,outputs,stocks,room);
    public Market? GetMarket(string site,string resource)=>markets.GetValueOrDefault((site,resource));public void SetMarket(Market m){if(m.Ask<=0||m.Bid<=0||m.DailyDemand<=0||m.Reserve<0||!double.IsFinite(m.Ask+m.Bid+m.DailyDemand+m.Reserve))throw new ArgumentException("Invalid market");markets[(m.SiteId,m.ResourceId)]=m;}
    public Market[] Markets()=>markets.Values.OrderBy(m=>m.SiteId,StringComparer.Ordinal).ThenBy(m=>m.ResourceId,StringComparer.Ordinal).ToArray();
    public Caravan[] Caravans()=>StateJson.Copy(caravans.Values.OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray());public string AllocateCaravanId()=>"caravan:"+(++nextCaravan).ToString(System.Globalization.CultureInfo.InvariantCulture);public void PutCaravan(Caravan c)=>caravans[c.Id]=StateJson.Copy(c);public void RemoveCaravan(string id)=>caravans.Remove(id);
    public EconomicEvent[] Events(long after=0)=>events.Where(x=>x.Sequence>after).ToArray();public void Record(double hour,string kind,string subject,string detail,double quantity=0,decimal coins=0){events.Add(new(++sequence,hour,kind,subject,detail,quantity,coins));if(events.Count>settings.EventLimit+1000)events.RemoveRange(0,events.Count-settings.EventLimit);}
    public JsonElement Capture()=>StateJson.Pack(new EconomyState(settings,Wallets(),Markets(),Caravans(),Events(),sequence,nextCaravan,InitialMoney));
    public void Restore(JsonElement state){var s=StateJson.Unpack<EconomyState>(state);s.Settings.Validate();settings=s.Settings;wallets=s.Wallets.ToDictionary(x=>x.Id,x=>x.Coins,StringComparer.Ordinal);markets=s.Markets.ToDictionary(x=>(x.SiteId,x.ResourceId));caravans=s.Caravans.ToDictionary(x=>x.Id,StringComparer.Ordinal);events=s.Events.ToList();sequence=s.Sequence;nextCaravan=s.NextCaravan;InitialMoney=s.InitialMoney;if(wallets.Values.Any(x=>x<0)||TotalMoney!=InitialMoney||caravans.Keys.Any(x=>!wallets.ContainsKey(x)))throw new InvalidDataException("Invalid money or caravan state");}
}
