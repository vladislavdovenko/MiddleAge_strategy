using Economy.API.Graph;
using Economy.Core.Graph;

namespace Economy.Composition;

public sealed record StudyDefaults(string Name,ObjectTemplates Templates,TrialConditions Trial);
public sealed record ApplyModel(GraphSetup Setup, ModelProfile Profile,
    bool Families=false, bool Policies=false, bool RemoveLocalCalendars=false);
public sealed record NewSite(GraphSetup Setup, Site Site);

public static class ModelLibrary
{
    public static ModelProfile Standard(Catalog catalog,StudyDefaults settings) =>
        new("economy.model",1,settings.Name,catalog with {Templates=settings.Templates},settings.Trial);

    static ObjectTemplates Validate(ModelProfile profile)
    {
        if(profile.Format!="economy.model" || profile.Version!=1 || string.IsNullOrWhiteSpace(profile.Name))
            throw new ArgumentException("Потрібна іменована модель economy.model версії 1.");
        var templates=profile.Catalog.Templates??throw new ArgumentException("Модель не містить шаблонів.");
        var types=profile.Catalog.Types;
        if(templates.Village.Type==templates.Manor.Type ||
           !types.Any(t=>t.Id==templates.Village.Type && t.Households) ||
           !types.Any(t=>t.Id==templates.Manor.Type && t.CollectsRent && !t.Households) ||
           templates.Village.Count is <1 or >20000 || templates.Manor.Count!=0)
            throw new ArgumentException("Перевірте типи поселень та кількість родин (1–20 000).");
        var t=profile.Trial;
        if(t.Food<0 || t.Tools<0 || t.Influence is <0 or >1 || t.Distance<=0 ||
           t.Level is not ("household" or "village" or "manor") || t.Days is <1 or >730)
            throw new ArgumentException("Перевірте умови досліду.");
        return templates;
    }

    static Household Family(FamilyTemplate t,string id) =>
        new(id,t.People,t.Sown,t.Water,t.Efficiency,t.Cattle);

    static Site Policies(Site n, SettlementTemplate t) => n with {
        Recipe=t.Recipe,Workers=t.Workers,ReserveDays=t.ReserveDays,
        Asks=t.Asks, Bids=t.Bids, Targets=t.Targets
    };

    // The editor and the anonymous experiment use precisely the same constructor.
    public static Site Instantiate(NewSite input)
    {
        var (setup,n)=input;
        var templates=setup.Catalog.Templates;
        if(templates==null)return n;
        var t=n.Type==templates.Village.Type ? templates.Village :
              n.Type==templates.Manor.Type ? templates.Manor : null;
        if(t==null)return n;
        if(t.Count is <0 or >20000)throw new ArgumentException("Некоректна кількість господарств.");
        var occupied=setup.Scenario.Sites.SelectMany(s=>s.Fields).Select(h=>h.Id).ToHashSet();
        var fields=new Household[t.Count];
        for(int i=0,next=1;i<fields.Length;i++)
        {
            string key;
            do key=n.Id+"-"+next++;while(!occupied.Add(key));
            fields[i]=Family(templates.Household,key);
        }
        return Policies(n,t) with {Fields=fields,Population=t.Population,Stock=new(t.Stock),Coins=t.Coins,Wagons=t.Wagons};
    }

    // Transient identities exist solely to connect objects during the trial.
    public static GraphSetup Example(ModelProfile profile)
    {
        var templates=Validate(profile);
        var trial=profile.Trial;
        var setup=new GraphSetup(profile.Catalog with {ProfileName=profile.Name},new(profile.Name,[],[],[],[],trial.AutoTrade));
        Site Create(SettlementTemplate t,string id,double x) =>
            Instantiate(new(setup,new(id,profile.Catalog.Types.Single(k=>k.Id==t.Type).Name,t.Type,
                0,[],0,new(),0,0,x,285)));
        var manor=Create(templates.Manor,"m",705);
        var village=Create(templates.Village,"v",290) with {Influence=new(){{manor.Id,trial.Influence}}};
        var scenario=setup.Scenario with {
            Sites=[village,manor], Ownership=[new(village.Id,manor.Id)],
            Trade=[new(village.Id,manor.Id)], Roads=[new(village.Id,manor.Id,trial.Distance)]
        };
        var result=setup with {Scenario=scenario};
        DefinitionCheck.Validate(result);
        return result;
    }

    public static StudyResult Study(ModelProfile profile)
    {
        var setup=Example(profile);
        var trial=profile.Trial;
        var target=setup.Scenario.Sites[trial.Level=="manor"?1:0];
        string? field=trial.Level=="household"?target.Fields[0].Id:null;
        return ObjectStudy.Run(new(setup,target.Id,field,trial.Linked,trial.Days,
            trial.Food,trial.Tools,trial.RentSources));
    }

    // Update only model parameters. World topology, identities, stocks and population
    // counts of settlements are not replaced by data from the trial.
    public static GraphSetup Apply(ApplyModel request)
    {
        var (setup,profile,families,policies,removeCalendars)=request;
        var templates=Validate(profile);
        _=Example(profile);
        var source=profile.Catalog;
        var target=setup.Catalog;
        if(target.Rules.Food!=source.Rules.Food || target.Rules.Tools!=source.Rules.Tools)
            throw new ArgumentException("У моделі й світі різні ідентифікатори їжі або реманенту.");
        var compatible=target.Types.Where(t=>t.Id==templates.Village.Type || t.Id==templates.Manor.Type).ToArray();
        if(!compatible.Any(t=>t.Id==templates.Village.Type && t.Households) ||
           !compatible.Any(t=>t.Id==templates.Manor.Type && t.CollectsRent && !t.Households))
            throw new ArgumentException("Світ не має сумісних типів села та маєтку.");
        var recipes=compatible.SelectMany(t=>t.Recipes).ToHashSet();
        var newRecipes=source.Recipes.ToDictionary(r=>r.Id);
        var prices=source.Goods.ToDictionary(g=>g.Id,g=>g.Price);
        var catalog=target with {
            Rules=source.Rules,Templates=templates,ProfileName=profile.Name,
            Goods=target.Goods.Select(g=>prices.TryGetValue(g.Id,out var price)?g with {Price=price}:g).ToArray(),
            Recipes=target.Recipes.Select(r=>recipes.Contains(r.Id)?newRecipes.GetValueOrDefault(r.Id,r):r).ToArray()
        };
        Site Update(Site n)
        {
            var isVillage=n.Type==templates.Village.Type;
            if(!isVillage && n.Type!=templates.Manor.Type)return n;
            if(policies)n=Policies(n,isVillage?templates.Village:templates.Manor);
            if(isVillage && families)n=n with {Fields=n.Fields.Select(h=>Family(templates.Household,h.Id)).ToArray()};
            if(isVillage && removeCalendars)n=n with {Calendar=null};
            return n;
        }
        var updated=new GraphSetup(catalog,setup.Scenario with {Sites=setup.Scenario.Sites.Select(Update).ToArray()});
        // Validate both future spawns and current objects before exposing the replacement.
        _=Example(profile with {Catalog=catalog});
        DefinitionCheck.Validate(updated);
        return updated;
    }
}
