namespace Economy.API;
public sealed record EconomySettings
{
    public string DevelopmentSourceTerrain {get;init;}="meadow";
    public string DevelopmentTargetTerrain {get;init;}="field";
    public string FoodResource {get;init;}="food";
    public string HarvestResource {get;init;}="food";
    public int LandReviewHours {get;init;}=24;
    public int StorageReviewHours {get;init;}=6;
    public double StorageReleaseRate {get;init;}=20;
    public string ToolsResource {get;init;}="goods";
    public double ToolsOptimalStock {get;init;}=10;
    public double ToolReplacementPerFieldDay {get;init;}=.12;
    public string ObjectCatalog {get;init;}="Standard.json";
    public double PriceBufferDays {get;init;}=.1;
    public double ObservedSalesDemandWeight {get;init;}=.25;
    public double MinimumDailyDemand {get;init;}=.001;
    public Dictionary<string,double> ResourceBasePriceMultipliers {get;init;}=new(){{"goods",5}};
    public int HouseholdPeople {get;init;}=4;
    public int VillageRadiusCells {get;init;}=10;
    public double DevelopmentFoodCost {get;init;}=1;
    public double DevelopmentHoursPerCell {get;init;}=12;
    public double DevelopmentReserveDays {get;init;}=0;
    // Legacy parameter name retained for save/preset compatibility; now the harvest interval.
    public int RentPeriodHours {get;init;}=168;
    public int SowingDelayHours {get;init;}=24;
    public double SeedFoodPerField {get;init;}=14;
    public double RentFraction {get;init;}=.25;
    public double FoodPerPersonDay {get;init;}=1;
    public double HouseholdReserveDays {get;init;}=7;
    public double BasePrice {get;init;}=1;
    public double PriceTargetDays {get;init;}=12;
    public double ReserveMarketDays {get;init;}=2;
    public double PriceAlpha {get;init;}=.65;
    public double PriceSmoothing {get;init;}=.35;
    public double MinPrice {get;init;}=.05;
    public double MaxPrice {get;init;}=12;
    public double AskMultiplier {get;init;}=1.08;
    public double BidMultiplier {get;init;}=.92;
    public int MarketReviewHours {get;init;}=24;
    public int MarketReportHours {get;init;}=24;
    public double InfoHoursPerCell {get;init;}=.6;
    public double CaravanCapacity {get;init;}=360;
    public double RouteRiskWeightHours {get;init;}=48;
    public double CargoLossFraction {get;init;}=.35;
    public int TradeReviewHours {get;init;}=6;
    public int RouteRetryHours {get;init;}=6;
    public double HungerGraceDays {get;init;}=7;
    public double HungerDeathPerDay {get;init;}=.02;
    public double GrowthAfterFedDays {get;init;}=30;
    public double GrowthPerYear {get;init;}=.01;
    public double MinimumTradeQuantity {get;init;}=.01;
    public int EventLimit {get;init;}=20000;
    public string[] TradeResources {get;init;}=["food","wood","goods"];
    public string RentResource {get;init;}="food";
    public void Validate(){
        double[] nonnegative=[DevelopmentFoodCost,DevelopmentReserveDays,RentFraction,HouseholdReserveDays,ObservedSalesDemandWeight,ReserveMarketDays,RouteRiskWeightHours,CargoLossFraction,HungerGraceDays,HungerDeathPerDay,GrowthAfterFedDays,GrowthPerYear];
        double[] positive=[DevelopmentHoursPerCell,RentPeriodHours,FoodPerPersonDay,BasePrice,PriceBufferDays,MinimumDailyDemand,PriceTargetDays,PriceAlpha,PriceSmoothing,MinPrice,MaxPrice,AskMultiplier,BidMultiplier,InfoHoursPerCell,CaravanCapacity,MinimumTradeQuantity];
        if(SowingDelayHours<=0||SowingDelayHours>=RentPeriodHours||!double.IsFinite(SeedFoodPerField)||SeedFoodPerField<0||LandReviewHours<=0||StorageReviewHours<=0||!double.IsFinite(StorageReleaseRate)||StorageReleaseRate<=0||!double.IsFinite(ToolsOptimalStock)||ToolsOptimalStock<=0||!double.IsFinite(ToolReplacementPerFieldDay)||ToolReplacementPerFieldDay<0||!TradeResources.Contains(ToolsResource)||nonnegative.Any(x=>!double.IsFinite(x)||x<0)||positive.Any(x=>!double.IsFinite(x)||x<=0)||HouseholdPeople<=0||VillageRadiusCells<=0||RentFraction>1||PriceSmoothing>1||MaxPrice<MinPrice||CargoLossFraction>1||HungerDeathPerDay>1||BidMultiplier>AskMultiplier||MarketReviewHours<=0||MarketReportHours<=0||TradeReviewHours<=0||RouteRetryHours<=0||EventLimit<100||RentPeriodHours<1||TradeResources.Length==0||TradeResources.Any(string.IsNullOrWhiteSpace)||TradeResources.Distinct(StringComparer.Ordinal).Count()!=TradeResources.Length||!TradeResources.Contains(FoodResource)||!TradeResources.Contains(HarvestResource)||!TradeResources.Contains(RentResource)||RentResource!=HarvestResource||ResourceBasePriceMultipliers.Values.Any(x=>!double.IsFinite(x)||x<=0)||string.IsNullOrWhiteSpace(DevelopmentSourceTerrain)||string.IsNullOrWhiteSpace(DevelopmentTargetTerrain)||DevelopmentSourceTerrain==DevelopmentTargetTerrain)throw new ArgumentException("Invalid economy parameters");
    }
}
public record Wallet(string Id,decimal Coins);
public record Market(string SiteId,string ResourceId,double Ask,double Bid,double DailyDemand,double Reserve,double SoldSinceReview=0,double Volume=0,double LastVolume=0);
public record MarketQuote(string ResourceId,double Ask,double Bid,double Offer,double Want,decimal Budget,double Stock);
public record MarketReport(string SiteId,double ObservedHour,MarketQuote[] Quotes);
public record TradeLine(string ResourceId,bool Sell,double Quantity,double Limit);
public enum TripPhase { Outbound,Returning }
public record Caravan(string Id,string HomeId,string[] Itinerary,TripPhase Phase,string Node,string? ActiveEdge,string? LegTo,double LegStarted,double DueHour,int LegIndex,TradeLine[] Lines,MarketReport? Visited=null);
public record EconomicEvent(long Sequence,double Hour,string Kind,string Subject,string Detail,double Quantity=0,decimal Coins=0);
public record EconomyState(EconomySettings Settings,Wallet[] Wallets,Market[] Markets,Caravan[] Caravans,EconomicEvent[] Events,long Sequence,long NextCaravan,decimal InitialMoney);
public record TradePlanInput(string Destination,double Hours,double Fee,double Risk,decimal Cash,MarketQuote[] Own,MarketQuote[] Remote,Dictionary<string,double> ExpectedInbound,double FoodDailyDemand);
public record TradePlan(string Destination,TradeLine[] Lines,decimal Cash,decimal Fee,double Score);
public record ProductionAmount(string ResourceId,double Amount);
public record ProductionPlan(ProductionAmount[] Inputs,ProductionAmount[] Outputs);
public record RentWeight(string EstateId,double Influence);
public interface IEconomyModel
{
    EconomySettings Settings {get;}
    Market ReviewMarket(string site,string resource,double stock,double daily,double reserve);
    MarketQuote QuoteMarket(string site,string resource,double stock,double room,bool preferredExport,bool mayBuy);
    TradePlan? PlanTrade(TradePlanInput input);
    RentWeight[] NormalizeRent(RentWeight[] owners,double neutral);
    ProductionPlan PlanProduction(int population,double nutrition,Dictionary<string,double> inputRates,Dictionary<string,double> outputRates,Dictionary<string,double> stocks,Dictionary<string,double> room);

    decimal Money(string id); decimal TotalMoney {get;} decimal InitialMoney {get;}
    Wallet[] Wallets(); void OpenWallet(string id); void CloseWallet(string id); void TransferMoney(string from,string to,decimal amount);
    Market? GetMarket(string site,string resource); void SetMarket(Market market); Market[] Markets();
    Caravan[] Caravans(); string AllocateCaravanId(); void PutCaravan(Caravan caravan); void RemoveCaravan(string id);
    EconomicEvent[] Events(long after=0); void Record(double hour,string kind,string subject,string detail,double quantity=0,decimal coins=0);
}
