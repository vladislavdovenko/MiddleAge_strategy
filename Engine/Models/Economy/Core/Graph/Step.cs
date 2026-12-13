using Economy.API.Graph;

namespace Economy.Core.Graph;

internal sealed partial class Step
{
    readonly Network world;
    readonly Dictionary<string,Account> accounts;
    readonly List<Shipment> trips;
    readonly List<Entry> journal;
    long hour, sequence;
    Rules R => world.Rules;
    FarmRules F => R.Farm;
    const int JournalLimit = 1000;
    public Step(Network world, GraphState prior)
    {
        this.world = world;
        accounts = prior.Accounts.ToDictionary(a => a.Id, a => a with { Stock=new(a.Stock), Fields=[..a.Fields] });
        trips = [..prior.Shipments];
        journal = [..prior.Journal];
        hour=prior.Hour;
        sequence=prior.Sequence;
    }
    static decimal Round(decimal v) => decimal.Round(v,8,MidpointRounding.ToEven);
    void Note(string kind, string site, decimal qty, string? good=null, string? other=null,
              decimal money=0, long? number=null)
        => journal.Add(new(hour,kind,site,other,good??R.Food,qty,money,number));

    public GraphState Advance(long target)
    {
        hour=target;
        Arrive();
        if (hour % 24 == 0)
        {
            foreach (var site in world.Sites)
            {
                AnimalYield(site.Id);
                Produce(site);
                Feed(site.Id);
            }
            if (hour % (24*R.CycleDays)==0)
                foreach (var site in world.Sites.Where(n=>n.Fields.Length>0)) Harvest(site);
            if (hour % (24*R.CycleDays)==24)
                foreach (var site in world.Sites.Where(n=>n.Fields.Length>0)) Sow(site.Id);
        }
        if (world.Setup.Scenario.AutoTrade) Trade();
        return new(world.Setup,hour,sequence,world.Sites.Select(s=>accounts[s.Id]).ToArray(),
            trips.ToArray(),journal.TakeLast(JournalLimit).ToArray());
    }

    void AnimalYield(string id)
    {
        var a=accounts[id];
        var daily=a.Fields.Sum(h=>Math.Min(h.Cattle,Math.Max(0,h.People-F.FullCrew)))*F.MilkPerDay;
        if(daily<=0)return;
        a.Stock[R.Food]=a.Stock.GetValueOrDefault(R.Food)+daily;
        Note("livestock",id,daily);
    }

    void Feed(string id)
    {
        var a=accounts[id];
        var need=world.People(a)*R.RationPerDay;
        var available=a.Stock.GetValueOrDefault(R.Food);
        for(int i=0;available<need && F.MeatPerHead>0 && i<a.Fields.Length;i++)
        {
            var h=a.Fields[i];
            var heads=(int)Math.Min(h.Cattle,decimal.Ceiling((need-available)/F.MeatPerHead));
            if(heads==0) continue;
            a.Fields[i]=h with { Cattle=h.Cattle-heads };
            available+=heads*F.MeatPerHead;
            Note("slaughter",id,heads*F.MeatPerHead,other:h.Id);
        }
        var eaten=Math.Min(need,available);
        a.Stock[R.Food]=available-eaten;
        accounts[id]=a with { MissingFood=need-eaten };
        if(need>0)Note("eat",id,eaten);
        if(need>eaten)Note("deficit",id,need-eaten);
    }

    void Produce(Site site)
    {
        if(site.Recipe is null || site.Workers==0)return;
        var a=accounts[site.Id];
        var work=world.Recipes[site.Recipe];
        decimal shifts=Math.Min(world.Spare(a),site.Workers);
        foreach(var (good,qty) in work.Inputs)
            if(qty>0)shifts=Math.Min(shifts,a.Stock.GetValueOrDefault(good)/qty);
        if(shifts<=0)return;
        foreach(var (good,qty) in work.Inputs)
        {
            var taken=Math.Min(a.Stock.GetValueOrDefault(good),Round(qty*shifts));
            a.Stock[good]=a.Stock.GetValueOrDefault(good)-taken;
            Note("input",site.Id,taken,good);
        }
        foreach(var (good,qty) in work.Outputs)
        {
            var made=Round(qty*shifts);
            a.Stock[good]=a.Stock.GetValueOrDefault(good)+made;
            Note("produce",site.Id,made,good);
        }
    }

    void Harvest(Site site)
    {
        var a=accounts[site.Id];
        int active=a.Fields.Count(h=>h.Sown>0);
        var tools=a.Stock.GetValueOrDefault(R.Tools);
        var perField=active==0?0:Math.Min(F.OptimalTools,tools/active);
        var yield=F.BaseYieldPerSeed + F.BasicGain*Math.Min(1,perField/F.BasicTools)
            + F.FurtherGain*Math.Max(0,perField-F.BasicTools);
        decimal gross=0;
        for(int i=0;i<a.Fields.Length;i++)
        {
            var h=a.Fields[i];
            var labor=Math.Min(1,h.People/(decimal)F.FullCrew);
            gross+=h.Sown*yield*h.Water*h.Efficiency*labor;
            a.Fields[i]=h with { Sown=0 };
        }
        gross=Round(gross);
        Note("harvest",site.Id,gross);
        decimal net=gross;
        // Shares are already normalized by the supplying layer. Neutral territory stays untaxed.
        if(site.Influence is not null)
            foreach(var (owner,share) in site.Influence.OrderBy(e=>e.Key,StringComparer.Ordinal))
            {
                var rent=Math.Min(net,Round(gross*F.RentCap*share));
                if(rent<=0)continue;
                var store=accounts[owner].Stock;
                store[R.Food]=store.GetValueOrDefault(R.Food)+rent;
                net-=rent;
                Note("rent",site.Id,rent,other:owner);
            }
        var available=a.Stock.GetValueOrDefault(R.Food)+net;
        var fund=Math.Min(available,Math.Max(0,F.SeedMax*a.Fields.Length-a.SeedFund));
        a.Stock[R.Food]=available-fund;
        accounts[site.Id]=a with { SeedFund=a.SeedFund+fund };
        var wear=Math.Min(tools,Round(perField*active*F.WearPerCycle));
        a.Stock[R.Tools]=tools-wear;
        if(wear>0)Note("wear",site.Id,wear,R.Tools);
    }

    void Sow(string id)
    {
        var a=accounts[id];
        if(a.Fields.All(h=>h.Sown>0))return;
        var free=a.Stock.GetValueOrDefault(R.Food);
        var open=a.Fields.Count(h=>h.Sown==0);
        var taken=Math.Min(free,Math.Max(0,open*F.SeedMax-a.SeedFund));
        var fund=a.SeedFund+taken;
        var count=(int)Math.Min(open,decimal.Floor(fund/F.SeedMin));
        decimal total=0;
        for(int i=0;count>0 && i<a.Fields.Length;i++)
        {
            if(a.Fields[i].Sown>0)continue;
            var qty=Math.Clamp(Round(fund/count),F.SeedMin,Math.Min(F.SeedMax,fund-(count-1)*F.SeedMin));
            a.Fields[i]=a.Fields[i] with {Sown=qty};
            fund-=qty;
            total+=qty;
            count--;
        }
        a.Stock[R.Food]=free-taken;
        accounts[id]=a with { SeedFund=fund };
        Note("sow",id,total);
    }
}
