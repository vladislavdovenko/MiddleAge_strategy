using Economy.API;
namespace Economy.Core;
public static class LegacyPricing
{
    // EntityLab 0.7 Core/Market.cs: shortage measured as stock/daily demand; clamped, then smoothed bid and ask.
    public static Market Review(EconomySettings s,string site,string resource,double stock,double daily,Market? previous,double reserve){
        double demand=Math.Max(1e-9,daily+(previous?.SoldSinceReview??0)*s.ObservedSalesDemandWeight);
        double p=s.BasePrice*(s.ResourceBasePriceMultipliers.GetValueOrDefault(resource,1))*Math.Pow((s.PriceTargetDays+s.PriceBufferDays)/(stock/demand+s.PriceBufferDays),s.PriceAlpha);
        p=Math.Clamp(p,s.MinPrice,s.MaxPrice);double k=previous is null?1:s.PriceSmoothing;
        return new(site,resource,(previous?.Ask??0)+(p*s.AskMultiplier-(previous?.Ask??0))*k,(previous?.Bid??0)+(p*s.BidMultiplier-(previous?.Bid??0))*k,demand,reserve,0,0,previous?.Volume??0);
    }
}
