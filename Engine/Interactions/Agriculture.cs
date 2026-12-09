using Economy.API;
using WorldObjects.API;
using Resources.API;

namespace World.Interactions;
public sealed partial class EconomicInteractions
{
    // Agricultural entitlement follows registered fields, not the settlement's map cell.
    // Harvest and tax use the same pre-harvest stock and current political shares.
    private void HarvestFields(double hour)
    {
        var estates=objects.Sites().Where(s=>objects.Definition(s.Id).ReceivesRent).ToArray();
        string resource=S.HarvestResource;
        foreach(var f in objects.Fields().OrderBy(f=>f.Cell))
        {
            double stock=R.Stock(f.Cell,resource);
            var claims=RentRecipients(f.Cell,estates).OrderBy(x=>x.Estate.Id,StringComparer.Ordinal)
                .Select(x=>(Estate:x.Estate,Due:stock*S.RentFraction*x.Weight)).ToArray();
            double villageDue=Math.Max(0,stock-claims.Sum(x=>x.Due));
            // No silent destruction or unpaid partial harvest on a full destination.
            // All destinations are preflighted before any transfer from this field.
            if(villageDue>R.Room(f.VillageId,resource)||claims.Any(c=>c.Due>R.Room(c.Estate.Id,resource)))
            {
                Log(hour,"HarvestDeferred",f.VillageId,$"field={f.Cell}; reason=storage capacity",stock);
                continue;
            }
            foreach(var claim in claims)
            {
                double actual=R.Collect(f.Cell,claim.Estate.Id,resource,claim.Due,"Harvest rent");
                Log(hour,"Rent",claim.Estate.Id,$"field={f.Cell}; village={f.VillageId}; harvest={stock:R}; due={claim.Due:R}",actual);
            }
            double gathered=R.Collect(f.Cell,f.VillageId,resource,R.Stock(f.Cell,resource),"Net harvest");
            localFoodCollected[f.VillageId]=localFoodCollected.GetValueOrDefault(f.VillageId)+gathered;
            R.SetGenerationEnabled(f.Cell,resource,false);
            Log(hour,"Harvest",f.VillageId,$"field={f.Cell}; gross={stock:R}; net={gathered:R}",stock);
        }
    }

    private void SeedNewField(string villageId,int cell,double hour)
    {
        // The registered field inherits existing stock; pay only the deficit from the village.
        double need=Math.Max(0,S.SeedFoodPerField-R.Stock(cell,S.HarvestResource));
        SeedField(villageId,cell,need,hour);
    }

    private void SeedField(string villageId,int cell,double requested,double hour)
    {
        double amount=Math.Min(Math.Max(0,requested),R.GetStored(villageId,S.HarvestResource));
        if(amount>0)R.ReleaseStoredToCell(villageId,cell,S.HarvestResource,amount,"Village sowing");
        R.SetGenerationEnabled(cell,S.HarvestResource,true);
        Log(hour,"Sowing",villageId,$"field={cell}; requested={requested:R}; stock={R.Stock(cell,S.HarvestResource):R}",amount);
    }

    private void SowFields(double hour)
    {
        foreach(var group in objects.Fields().OrderBy(f=>f.Cell).GroupBy(f=>f.VillageId))
        {
            var needs=group.Select(f=>(Field:f,Need:Math.Max(0,S.SeedFoodPerField-R.Stock(f.Cell,S.HarvestResource)))).ToArray();
            double total=needs.Sum(x=>x.Need);
            // If grain is scarce, all fields in the same village receive the same fraction of their deficit.
            double fraction=total>0?Math.Min(1,R.GetStored(group.Key,S.HarvestResource)/total):0;
            foreach(var n in needs)SeedField(group.Key,n.Field.Cell,n.Need*fraction,hour);
        }
    }

    private double ConsumeVillageOrStore(Site site,Field[] fields,double need,double hour)
    {
        double fed=R.TakeStore(site.Id,Food,need,"Population consumption");
        double direct=0;
        // Spend the communal stock first. Only registered village fields are a fallback.
        if(objects.Definition(site.Id).DevelopsLand)
        {
            foreach(var f in fields)
            {
                double q=Math.Min(Math.Max(0,need-fed-direct),Math.Max(0,R.Stock(f.Cell,Food)-S.SeedFoodPerField));
                direct+=R.TakeField(f.Cell,Food,q,"Village emergency field consumption");
            }
            foreach(var f in fields)
            {
                double q=R.TakeField(f.Cell,Food,Math.Max(0,need-fed-direct),"Village seed consumption");
                if(q>0)Log(hour,"SeedConsumed",site.Id,$"field={f.Cell}",q);
                direct+=q;
            }
        }
        localFood[site.Id]=localFood.GetValueOrDefault(site.Id)+direct;
        foodNeed[site.Id]=foodNeed.GetValueOrDefault(site.Id)+need;
        return fed+direct;
    }
}
