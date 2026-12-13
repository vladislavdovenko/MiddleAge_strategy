using Economy.API.Graph;

namespace Economy.Composition;

// A study is a projection of the same setup. It never holds a reference to a live world.
public sealed record StudyRequest(GraphSetup Setup, string Site, string? Field=null,
    bool Linked=false, int Days=28, decimal? Food=null, decimal? Tools=null,
    bool RentSources=false);

public sealed record StudyPoint(Reading Sample, decimal Balance, decimal Shortage,
    decimal? LastPeriod, decimal? LastPeriodShortage);
public sealed record StudyResult(StudyPoint[] Points, int PeriodDays, int Sites, int Fields,
    decimal InitialFood, decimal InitialTools, string ObservedSite);

public static class ObjectStudy
{
    public static GraphSetup Project(StudyRequest request)
    {
        var (catalog,scenario)=request.Setup;
        var rules=catalog.Rules;
        var types=catalog.Types.ToDictionary(t=>t.Id);
        var site=scenario.Sites.SingleOrDefault(s=>s.Id==request.Site)
            ?? throw new ArgumentException("Виберіть поселення.");
        if(!types.TryGetValue(site.Type,out var type) || !(type.Households || type.CollectsRent))
            throw new ArgumentException("Оберіть село або маєток.");
        var field=request.Field==null ? null : site.Fields.SingleOrDefault(f=>f.Id==request.Field)
            ?? throw new ArgumentException("Господарство не належить цьому селу.");
        if(request.Linked) return request.Setup;
        if(field!=null)
        {
            int people=site.Fields.Sum(h=>h.People);
            if(people<=0) throw new ArgumentException("Перевірте населення села.");
            var food=request.Food ?? decimal.Round(site.Stock.GetValueOrDefault(rules.Food)*field.People/people,8);
            var tools=request.Tools ?? decimal.Round(site.Stock.GetValueOrDefault(rules.Tools)/site.Fields.Length,8);
            // Only the village's food, sowing and rent functions remain active.
            site=site with {Fields=[field],Recipe=null,Workers=0,Coins=0,Wagons=0,
                Stock=new(){{rules.Food,food},{rules.Tools,tools}}};
        }
        var local=new List<Site>{site};
        if(request.RentSources && type.CollectsRent && field==null)
        {
            foreach(var other in scenario.Sites)
                if(other.Id!=site.Id && other.Fields.Length>0 && other.Influence?.GetValueOrDefault(site.Id)>0)
                    local.Add(other);
        }
        // Keep all claims, including competing claims. Passive recipients have no
        // consumption, production or market. No artificial inflows or sink fees.
        var receivers=local.SelectMany(s=>s.Influence?.Keys.AsEnumerable()??[])
            .Except(local.Select(n=>n.Id)).ToHashSet();
        foreach(var other in scenario.Sites.Where(n=>receivers.Contains(n.Id)))
            local.Add(other with {Population=0,Fields=[],Stock=new(),Coins=0,Wagons=0,
                Recipe=null,Workers=0,Influence=null,Calendar=null});
        return new(catalog,new Scenario(scenario.Name,[..local],[],[],[],false));
    }

    public static StudyResult Run(StudyRequest request)
    {
        if(request.Days is <1 or >730)
            throw new ArgumentException("Оберіть тривалість від 1 до 730 діб.");
        var setup=Project(request);
        var session=new EconomySession(setup,new Watch(request.Site,request.Field));
        var site=setup.Scenario.Sites.Single(n=>n.Id==request.Site);
        var rules=setup.Catalog.Rules;
        int days=site.Calendar?.PeriodDays??rules.DefaultCalendar?.PeriodDays??rules.CycleDays;
        var start=session.Economy.ReadWatch()!;
        List<StudyPoint> points=[new(start,0,0,null,null)];
        decimal balance=0, shortage=0, startBalance=0, startShortage=0;
        decimal? period=null, periodShortage=null;
        for(int time=rules.StepHours;time<=request.Days*24;time+=rules.StepHours)
        {
            session.Clock.AdvanceTo(time);
            var read=session.Economy.ReadWatch()!;
            // Count the seed used up at harvest once. Transfers between warehouse,
            // protected seed and field do not themselves produce or consume grain.
            balance-=read.SeedUsed;
            foreach(var e in read.Events.Where(e=>e.Good==rules.Food))
            {
                balance+=e.Kind switch
                {
                    "harvest" or "livestock" or "produce" => e.Amount,
                    "rent" => e.Site==site.Id ? -e.Amount : e.Amount,
                    "eat" or "deficit" or "input" => -e.Amount,
                    _ => 0
                };
                if(e.Kind=="deficit") shortage+=e.Amount;
            }
            if(time%(24L*days)==0)
            {
                period=balance-startBalance;
                periodShortage=shortage-startShortage;
                startBalance=balance;
                startShortage=shortage;
            }
            points.Add(new(read,balance,shortage,period,periodShortage));
        }
        return new([..points],days,setup.Scenario.Sites.Length,site.Fields.Length,start.Food,start.Tools,site.Id);
    }
}
