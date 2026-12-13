using Economy.API.Graph;

namespace Economy.Core.Graph;

internal sealed partial class Step
{
    readonly Watch? watch;
    readonly int firstNewEntry;
    decimal fieldMilk, fieldGross, fieldSown, spentSeed, harvestShare, wearShare;

    // Only read the entries created by this transaction, before the history limit.
    // Shared stock always describes the site. Attributions do not transfer assets.
    internal Reading Read()
    {
        var a = accounts[watch!.Site];
        var field = watch.Field==null ? null : a.Fields.Single(h=>h.Id==watch.Field);
        int population = world.People(a);
        var events = new List<Entry>();
        for(int i=firstNewEntry; i<journal.Count; i++)
        {
            var e=journal[i];
            if(field==null)
            {
                if(e.Site==a.Id || (e.Other==a.Id && e.Kind is "rent" or "dispatch"))
                    events.Add(e);
                continue;
            }
            if(e.Site!=a.Id) continue;
            decimal? qty=e.Kind switch
            {
                "harvest" => Round(fieldGross),
                "rent" => Round(e.Amount*harvestShare),
                "wear" => Round(e.Amount*wearShare),
                "sow" => fieldSown,
                "livestock" => fieldMilk,
                "slaughter" when e.Other==field.Id => e.Amount,
                "eat" or "deficit" => Round(e.Amount*field.People/population),
                _ => null
            };
            if(qty.HasValue && (qty.Value>0 || e.Kind is "harvest" or "eat"))
                events.Add(e with {Amount=qty.Value});
        }
        return new(hour,field?.People??population,field?.Cattle??a.Fields.Sum(h=>h.Cattle),
            field?.Sown??a.Fields.Sum(h=>h.Sown),a.Stock.GetValueOrDefault(R.Food),
            a.Stock.GetValueOrDefault(R.Tools),a.SeedFund,a.Money,world.Spare(a),spentSeed,[..events]);
    }
}
