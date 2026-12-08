using Economy.API;
namespace Economy.Core;
internal static class TradePlanner {
 private static decimal Coin(double x)=>decimal.Round((decimal)Math.Max(0,x),8,MidpointRounding.ToZero);
 public static TradePlan? Plan(EconomySettings S,TradePlanInput input){if(input.Hours<=0)return null;decimal fee=Coin(input.Fee*2),cash=input.Cash;if(cash<fee)return null;
        var own=input.Own.ToDictionary(q=>q.ResourceId);var other=input.Remote.ToDictionary(q=>q.ResourceId);if(S.TradeResources.Any(r=>!other.ContainsKey(r)))return null;
        double room=S.CaravanCapacity,remoteBudget=(double)input.Remote.Select(q=>q.Budget).DefaultIfEmpty(0).Min(),saleRevenue=0,buyCost=0,value=0,saleValue=0,buyValue=0;var lines=new List<TradeLine>();
        foreach(var r in S.TradeResources.OrderByDescending(r=>other[r].Bid-own[r].Ask)){var a=own[r];var b=other[r];if(b.Bid<a.Ask||b.Bid<=0)continue;double q=Math.Min(room,Math.Min(a.Offer,Math.Min(b.Want,remoteBudget/b.Bid)));if(q<S.MinimumTradeQuantity)continue;lines.Add(new(r,true,q,a.Ask));room-=q;remoteBudget-=q*b.Bid;saleRevenue+=q*b.Bid;saleValue+=q*a.Ask;value+=q*(b.Bid-a.Ask);}
        // Expected sale frees cargo space, but the actual purchase will recheck the physical hold.
        double buyRoom=S.CaravanCapacity,available=(double)(cash-fee)+saleRevenue;double daily=input.FoodDailyDemand,foodDays=daily<=0?double.PositiveInfinity:own[S.FoodResource].Stock/daily;bool urgent=foodDays<S.ReserveMarketDays;
        foreach(var r in S.TradeResources.OrderByDescending(r=>r==S.FoodResource&&urgent?double.MaxValue:own[r].Bid-other[r].Ask)){var a=own[r];var b=other[r];if(a.Bid<b.Ask||b.Ask<=0||lines.Any(l=>l.Sell&&l.ResourceId==r))continue;double want=Math.Max(0,a.Want-input.ExpectedInbound.GetValueOrDefault(r));double q=Math.Min(buyRoom,Math.Min(want,Math.Min(b.Offer,available/b.Ask)));if(q<S.MinimumTradeQuantity)continue;lines.Add(new(r,false,q,a.Bid));buyRoom-=q;available-=q*b.Ask;buyCost+=q*b.Ask;buyValue+=q*a.Bid;value+=q*(a.Bid-b.Ask);if(r==S.FoodResource&&urgent)value+=q*a.Bid*Math.Clamp(1-foodDays/Math.Max(.001,S.ReserveMarketDays),0,1);}
        if(lines.Count==0)return null;double expectedLoss=input.Risk*S.CargoLossFraction*(saleValue+buyValue);double score=(value-(double)fee-expectedLoss)/(2*input.Hours);if(score<=0)return null;
        // Carry the affordable planned purchase budget plus room for price changes, rather than an unlimited wallet.
        double maxCost=lines.Where(l=>!l.Sell).Sum(l=>l.Quantity*l.Limit);decimal carried=Math.Min(cash-fee,Coin(Math.Max(buyCost,maxCost)));return new(input.Destination,lines.ToArray(),carried,fee,score);}
}
