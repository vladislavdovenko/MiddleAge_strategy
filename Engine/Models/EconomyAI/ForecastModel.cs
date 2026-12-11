namespace EconomyAI;
public static class ForecastModel
{
    private const double Tiny=1e-8;
    public static Forecast Run(Snapshot s,Policy p,Operation? operation=null)
    {
        var stock=s.Resources.ToDictionary(r=>r.Id,r=>r.Stock);
        var deficit=s.Resources.ToDictionary(r=>r.Id,r=>0d);
        var produced=s.Resources.ToDictionary(r=>r.Id,r=>0d);
        var cap=s.Resources.ToDictionary(r=>r.Id,r=>r.Capacity);
        decimal cash=s.Cash; double seedDef=0,prodDef=0,toolDef=0;
        var f=s.Farm;double fieldFood=f?.FoodStock??0,fieldTools=f?.ToolStock??0,distribution=f?.DistributionStock??0;
        double start=s.Hour,end=start+p.HorizonHours,now=start;
        var flows=s.Scheduled.Concat(operation?.Changes??[]).Where(x=>x.Hour>=start&&x.Hour<=end).OrderBy(x=>x.Hour).ToArray();
        var queue=new List<Flow>(flows);
        var points=new List<Point>();
        double Take(string r,double amount){double q=Math.Min(Math.Max(0,amount),stock.GetValueOrDefault(r));stock[r]=stock.GetValueOrDefault(r)-q;return q;}
        void Add(string r,double q){if(!stock.ContainsKey(r))return;if(q>=0)stock[r]=Math.Min(cap[r],stock[r]+q);else {double missing=-q-Take(r,-q);if(missing>Tiny)deficit[r]+=missing;}}
        void Apply(){foreach(var x in queue.Where(x=>x.Hour<=now+Tiny).ToArray()){Add(x.Resource,x.Quantity);cash+=x.Cash;if(cash<0)throw new InvalidOperationException("Forecast negative available cash");queue.Remove(x);}}
        Point Capture()=>new(now,new(stock),new(deficit),cash,seedDef,prodDef,toolDef,new(produced),fieldFood,fieldTools,distribution);
        double NextCalendar(double interval,double offset){double t=(Math.Floor((now-offset)/interval)+1)*interval+offset;return t<=now+Tiny?t+interval:t;}
        double Factor(double per,double min,double opt,double floor)=>per<min?0:floor+(1-floor)*Math.Clamp(per/Math.Max(Tiny,opt),0,1);
        Apply();points.Add(Capture());
        while(now<end-Tiny)
        {
            double harvest=f is null?double.PositiveInfinity:NextCalendar(f.HarvestHours,0);
            double sow=f is null?double.PositiveInfinity:NextCalendar(f.HarvestHours,f.SowDelayHours);
            double next=new[]{end,start+p.CheckpointHours>now+Tiny?start+p.CheckpointHours:end,(Math.Floor(now/24)+1)*24,harvest,sow,queue.Select(x=>x.Hour).Where(h=>h>now+Tiny).DefaultIfEmpty(end).Min()}.Min();
            double hours=next-now,days=hours/24;
            double foodNeed=s.Resources.Single(r=>r.Id==s.Food).Demand*days;
            double fed=Take(s.Food,foodNeed);
            if(f is not null&&f.Count>0)
            {
                // The field pool is a forecast approximation, not a second resource simulator.
                double q=Math.Min(foodNeed-fed,Math.Max(0,fieldFood-f.Count*f.SeedPerField));fieldFood-=q;fed+=q;
                q=Math.Min(foodNeed-fed,fieldFood);fieldFood-=q;fed+=q;
                seedDef+=q;
                double phase=now%f.HarvestHours;
                if(phase>=f.SowDelayHours||now<f.HarvestHours){
                    double g=f.Count*f.FoodRateHour*f.OtherFactor*Factor(fieldFood/f.Count,f.FoodMin,f.FoodOptimal,f.FoodFloor)*Factor(fieldTools/f.Count,f.ToolMin,f.ToolOptimal,f.ToolFloor);
                    if(f.Saturating)g*=Math.Max(0,1-fieldFood/Math.Max(Tiny,f.FoodCapacity));
                    fieldFood=Math.Min(f.FoodCapacity,fieldFood*Math.Exp(-f.FoodDecayHour*hours)+g*hours);
                }
                fieldTools=Math.Max(0,fieldTools*Math.Exp(-f.ToolDecayHour*hours)-f.Count*f.ToolWearDay*days);
                double delivered=Math.Min(distribution,Math.Max(0,f.Count*f.ToolOptimal-fieldTools))*Math.Min(1,hours/Math.Max(Tiny,f.DistributionDelayHours));
                distribution-=delivered;fieldTools+=delivered;
                toolDef+=Math.Max(0,1-fieldTools/Math.Max(Tiny,f.Count*f.ToolOptimal))*days;
            }
            deficit[s.Food]+=Math.Max(0,foodNeed-fed);
            foreach(var r in s.Resources.Where(r=>r.Id!=s.Food)){double need=r.Demand*days;deficit[r.Id]+=need-Take(r.Id,need);}
            foreach(var recipe in s.Recipes){
                double potential=s.Population*days,scale=potential*(recipe.Nutrition&&foodNeed>Tiny?fed/foodNeed:1);
                foreach(var x in recipe.Inputs.Where(x=>x.Value>0))scale=Math.Min(scale,stock.GetValueOrDefault(x.Key)/x.Value);
                foreach(var x in recipe.Outputs.Where(x=>x.Value>0))scale=Math.Min(scale,Math.Max(0,cap.GetValueOrDefault(x.Key)-stock.GetValueOrDefault(x.Key))/x.Value);
                scale=Math.Max(0,scale);
                // Nutrition and storage saturation are not raw-material deficits.
                double nutritionScale=potential*(recipe.Nutrition&&foodNeed>Tiny?fed/foodNeed:1);
                foreach(var x in recipe.Inputs.Where(x=>x.Value>0)){double missing=Math.Max(0,nutritionScale*x.Value-stock.GetValueOrDefault(x.Key));prodDef+=missing/Math.Max(Tiny,x.Value*s.Population);deficit[x.Key]+=missing;}
                foreach(var x in recipe.Inputs)Take(x.Key,x.Value*scale);
                foreach(var x in recipe.Outputs){Add(x.Key,x.Value*scale);produced[x.Key]+=x.Value*scale;}
            }
            if(f is not null&&f.Count>0){
                double directReserve=s.Resources.Single(r=>r.Id==f.Tools).Demand*p.ReserveDays;
                double release=Math.Min(Math.Max(0,stock[f.Tools]-directReserve),Math.Max(0,f.Count*f.ToolOptimal-fieldTools-distribution));
                distribution+=Take(f.Tools,Math.Min(release,f.ReleasePerHour*hours));
            }
            now=next;
            if(f is not null&&Math.Abs(now-harvest)<Tiny){double net=fieldFood*(1-f.RentFraction);if(net<=cap[f.Food]-stock[f.Food]+Tiny){Add(f.Food,net);produced[f.Food]+=net;fieldFood=0;}}
            if(f is not null&&Math.Abs(now-sow)<Tiny){double need=Math.Max(0,f.Count*f.SeedPerField-fieldFood);double q=Take(f.Food,need);fieldFood+=q;seedDef+=need-q;}
            Apply();points.Add(Capture());
        }
        var week=points.First(x=>x.Hour>=start+p.CheckpointHours-Tiny);var last=points[^1];
        double Prod(Point x)=>x.SeedDeficit/Math.Max(1,(f?.Count??0)*(f?.SeedPerField??1))+x.ProductionDeficit+x.ToolDeficit;
        double Reserve(Point x)=>s.Resources.Sum(r=>Math.Max(0,r.Reserve-x.Stocks[r.Id])/Math.Max(1,r.Reserve));
        double Other(Point x)=>s.Resources.Where(r=>r.Id!=s.Food).Sum(r=>x.Deficits[r.Id]/Math.Max(1,r.Demand));
        return new(points.ToArray(),[week.Deficits[s.Food],last.Deficits[s.Food],Prod(week),Prod(last),Other(week),Other(last),Reserve(last),-(double)last.Cash,operation?.Hours??0]);
    }
    public static int Compare(Forecast a,Forecast b,double epsilon=0.01){for(int i=0;i<a.Score.Length;i++){double d=a.Score[i]-b.Score[i];if(Math.Abs(d)>epsilon)return d<0?-1:1;}return 0;}
}
