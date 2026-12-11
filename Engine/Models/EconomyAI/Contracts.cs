namespace EconomyAI;
// All amounts are in simulation units, time in hours, rates per day unless stated otherwise.
public sealed record Policy(double HorizonHours=336,double CheckpointHours=168,double ReserveDays=2,int MaxMarkets=3,double Epsilon=0.01,bool Enabled=true,Dictionary<string,double>? FixedPrices=null)
{
    public void Validate(){if(HorizonHours!=336||CheckpointHours!=168||!double.IsFinite(ReserveDays)||ReserveDays<0||MaxMarkets<1||!double.IsFinite(Epsilon)||Epsilon<0||FixedPrices?.Values.Any(x=>!double.IsFinite(x)||x<=0)==true)throw new ArgumentException("Invalid EconomyAI policy");}
}
public sealed record Resource(string Id,double Stock,double Capacity,double Demand,bool MayBuy,bool MaySell,double Reserve);
public sealed record Recipe(Dictionary<string,double> Inputs,Dictionary<string,double> Outputs,bool Nutrition);
public sealed record Farm(string Food,string Tools,int Count,double FoodStock,double ToolStock,double DistributionStock,double FoodCapacity,double FoodRateHour,double OtherFactor,double FoodMin,double FoodOptimal,double FoodFloor,double ToolMin,double ToolOptimal,double ToolFloor,double ToolWearDay,double FoodDecayHour,double ToolDecayHour,double SeedPerField,double RentFraction,double HarvestHours,double SowDelayHours,double ReleasePerHour,double DistributionDelayHours=24,bool Saturating=false);
public sealed record Flow(double Hour,string Resource,double Quantity,decimal Cash=0);
public sealed record Snapshot(string Id,double Hour,int Population,string Food,decimal Cash,Resource[] Resources,Recipe[] Recipes,Farm? Farm,Flow[] Scheduled,decimal ReservedCash=0);
public sealed record Quote(string Resource,double Ask,double Bid,double Offer,double Want,decimal Budget);
public sealed record Market(string Id,double Hours,double Risk,Quote[] Quotes);
public sealed record Line(string Resource,bool Sell,double Quantity,double Limit);
public sealed record Operation(string Market,double Hours,double Risk,Line[] Lines,decimal Cash,Flow[] Changes);
public sealed record Point(double Hour,Dictionary<string,double> Stocks,Dictionary<string,double> Deficits,decimal Cash,double SeedDeficit,double ProductionDeficit,double ToolDeficit,Dictionary<string,double> Produced,double FieldFood,double FieldTools,double DistributionStock);
public sealed record Forecast(Point[] Points,double[] Score);
public sealed record Decision(Operation? Operation,Forecast Baseline,Forecast Selected,int Candidates,string Reason);
public sealed record Offer(string Resource,double Buy,double Sell);