namespace EconomyAI;
public static class Planner
{
    private static decimal Coin(double x)=>decimal.Round((decimal)Math.Max(0,x),8,MidpointRounding.ToZero);
    public static Offer[] Offers(Snapshot s,Policy p,Forecast? baseline=null)
    {
        var a=baseline??ForecastModel.Run(s,p);
        return s.Resources.Select(r=>{
            // Forecast shortages are cumulative unmet needs, never negative stocks.
            double missing=a.Points[^1].Deficits[r.Id]+Math.Max(0,r.Reserve-a.Points[^1].Stocks[r.Id]);
            if(s.Farm is Farm f&&r.Id==f.Tools)missing+=Math.Max(0,f.Count*f.ToolOptimal-a.Points[^1].FieldTools-a.Points[^1].DistributionStock);
            double safe=r.MaySell?Math.Max(0,a.Points.Min(x=>x.Stocks[r.Id])-r.Reserve):0;
            // Food-producing farms may not sell if seed deficit or hunger is forecast.
            if(r.Id==s.Food&&(a.Points[^1].SeedDeficit>p.Epsilon||a.Score[1]>p.Epsilon))safe=0;
            double want=r.MayBuy?Math.Min(r.Capacity-r.Stock,missing):0;
            if(want>p.Epsilon)safe=0;
            return new Offer(r.Id,Math.Max(0,want),Math.Min(r.Stock,safe));
        }).ToArray();
    }
    public static Decision Choose(Snapshot s,Policy p,Market[] markets,double capacity,double minQuantity,double cargoLossFraction)
    {
        var baseline=ForecastModel.Run(s,p);
        var offers=Offers(s,p,baseline);
        Operation? chosen=null;var best=baseline;int count=0;
        foreach(var m in markets.Where(m=>m.Hours>0&&2*m.Hours<=p.HorizonHours&&offers.Any(o=>m.Quotes.Any(q=>q.Resource==o.Resource&&((o.Buy>minQuantity&&q.Offer>minQuantity)||(o.Sell>minQuantity&&q.Want>minQuantity&&q.Budget>0))))).OrderBy(m=>m.Hours).ThenBy(m=>m.Id,StringComparer.Ordinal).Take(p.MaxMarkets))
        {
            var buys=new List<Line>();var sells=new List<Line>();
            foreach(var o in offers){var q=m.Quotes.FirstOrDefault(x=>x.Resource==o.Resource);if(q is null)continue;
                if(q.Ask>0&&o.Buy>minQuantity&&q.Offer>minQuantity)buys.Add(new(o.Resource,false,Math.Min(capacity,Math.Min(o.Buy,q.Offer)),q.Ask));
                if(q.Bid>0&&o.Sell>minQuantity&&q.Want>minQuantity)sells.Add(new(o.Resource,true,Math.Min(capacity,Math.Min(o.Sell,Math.Min(q.Want,(double)q.Budget/q.Bid))),q.Bid));
            }
            foreach(var b in buys)Evaluate(null,b);
            foreach(var sale in sells){Evaluate(sale,null);foreach(var b in buys.Where(x=>x.Resource!=sale.Resource))Evaluate(sale,b);}
            void Evaluate(Line? sale,Line? buy)
            {
                foreach(double portion in new[]{1d,.5}){
                    var lines=new List<Line>();var changes=new List<Flow>();double end=s.Hour+2*m.Hours,retain=Math.Clamp(1-m.Risk*cargoLossFraction,0,1);
                    decimal expectedRevenue=0,carried=0;
                    if(sale is not null){double q=sale.Quantity*portion;if(q>=minQuantity){lines.Add(sale with{Quantity=q});changes.Add(new(s.Hour,sale.Resource,-q));expectedRevenue=Coin(q*retain*sale.Limit);}}
                    if(buy is not null){double q=Math.Min(buy.Quantity*portion,(double)(s.Cash+expectedRevenue)/buy.Limit);if(q>=minQuantity){decimal cost=Coin(q*buy.Limit);carried=Math.Min(s.Cash,cost);lines.Add(buy with{Quantity=q});changes.Add(new(end,buy.Resource,q*retain));expectedRevenue-=cost;}}
                    if(lines.Count==0)continue;
                    changes.Add(new(s.Hour,s.Food,0,-carried));
                    changes.Add(new(end,s.Food,0,carried+expectedRevenue));
                    var op=new Operation(m.Id,2*m.Hours,m.Risk,lines.ToArray(),carried,changes.ToArray());var pred=ForecastModel.Run(s,p,op);count++;
                    if(ForecastModel.Compare(pred,best,p.Epsilon)<0){chosen=op;best=pred;}
                }
            }
        }
        return new(chosen,baseline,best,count,chosen is null?"No feasible operation improves baseline":"Lexicographic improvement: "+string.Join(",",best.Score.Zip(baseline.Score,(a,b)=>Math.Round(a-b,4))));
    }
}
