using System.Text.Json;
using Economy.API.Graph;
using World.Contracts;

namespace Economy.Core.Graph;

public sealed class GraphEconomy : IGraphEconomy, IWorldModule
{
    readonly RouteFactory routes;
    readonly Watch? watch;
    Reading? reading;
    Network network;
    GraphState state;
    public string Id => "economy.graph";
    public int Version => 2;
    public IReadOnlyList<string> Dependencies => [];
    public double? NextHour => state.Hour + network.Rules.StepHours;

    public GraphEconomy(GraphSetup setup, RouteFactory routes, Watch? watch=null)
    {
        this.routes = routes;
        this.watch = watch;
        network = new Network(StateJson.Copy(setup),routes);
        state = new GraphState(network.Setup,0,0,network.Sites.Select(n =>
            new Account(n.Id,n.Coins,new(n.Stock),[..n.Fields])).ToArray(),[],[]);
        if(watch!=null) reading=new Step(network,state,watch).Read();
    }

    public void Tick(double hour)
    {
        if (hour != NextHour) throw new InvalidOperationException("Unexpected economy step");
        // All writes are private to this step until every operation succeeds.
        var step=new Step(network,state,watch);
        var updated=step.Advance((long)hour);
        if(watch!=null) reading=step.Read();
        state=updated;
    }

    public Reading? ReadWatch() => reading is null ? null : reading with {Events=[..reading.Events]};
    public GraphView Inspect() => StateJson.Copy(new GraphView(state,new Step(network,state).Assess()));
    public Route? RouteBetween(string from, string to) => network.Roads.Between(from,to) is { } r ? StateJson.Copy(r) : null;
    public JsonElement Capture() => StateJson.Pack(state);

    // In v1 the daily recipes had no work in progress. Only work with no required
    // inputs can safely be credited for the elapsed part of the current day.
    public static ModuleSave UpgradeV1(ModuleSave snapshot)
    {
        if (snapshot.Id != "economy.graph" || snapshot.Version != 1)
            throw new InvalidDataException("Потрібне збереження economy.graph версії 1.");
        var old = StateJson.Unpack<GraphState>(snapshot.State);
        DefinitionCheck.Validate(old.Setup);
        var sites = old.Setup.Scenario.Sites.ToDictionary(n => n.Id);
        var recipes = old.Setup.Catalog.Recipes.ToDictionary(r => r.Id);
        long start = old.Hour - old.Hour%24;
        Account Migrate(Account account)
        {
            if (account.Batch != null || !sites.TryGetValue(account.Id,out var site))
                throw new InvalidDataException("Невідомий об’єкт або партія у збереженні версії 1.");
            if (start==old.Hour || site.Recipe==null) return account;
            var recipe = recipes[site.Recipe];
            if (recipe.Inputs.Values.Any(q => q>0) || recipe.CycleHours!=24) return account;
            var workers = Math.Min(site.Workers, Network.AvailableWorkers(site,account,old.Setup.Catalog.Rules.Farm));
            return workers<=0 ? account : account with { Batch=new(start,checked(start+24),workers) };
        }
        return snapshot with {Version=2, State=StateJson.Pack(old with { Accounts=old.Accounts.Select(Migrate).ToArray() })};
    }

    public void Restore(JsonElement value)
    {
        var candidate = StateJson.Unpack<GraphState>(value);
        var next = new Network(candidate.Setup,routes);
        var goods = next.Setup.Catalog.Goods.Select(g => g.Id).ToHashSet();
        var accounts = candidate.Accounts.ToDictionary(a => a.Id);
        if (candidate.Hour < 0 || candidate.Hour % next.Rules.StepHours != 0 || candidate.Sequence < 0 ||
            accounts.Count != next.Sites.Length || next.Sites.Any(n => !accounts.ContainsKey(n.Id)) ||
            accounts.Values.Sum(a => a.Money) != next.Sites.Sum(n => n.Coins) ||
            candidate.Shipments.Select(t=>t.Number).Distinct().Count()!=candidate.Shipments.Length)
            throw new InvalidDataException("Несумісний час, склад учасників або баланс грошей.");
        foreach (var a in accounts.Values)
        {
            var site = next.Nodes[a.Id];
            var original = site.Fields;
            if (a.Batch is { } batch &&
                (site.Recipe==null || batch.Workers<=0 || batch.Workers>site.Workers || batch.Workers>next.Spare(a) ||
                batch.Started<0 || batch.Started>candidate.Hour || batch.Due<=candidate.Hour ||
                batch.Due-batch.Started!=next.Recipes[site.Recipe].CycleHours))
                throw new InvalidDataException($"Некоректна виробнича партія у {site.Name}.");
            if (a.Money < 0 || a.SeedFund < 0 || a.MissingFood < 0 ||
                a.Stock.Any(e => !goods.Contains(e.Key) || e.Value < 0) ||
                !a.Fields.Select(h=>(h.Id,h.People)).SequenceEqual(original.Select(h=>(h.Id,h.People))) ||
                a.Fields.Any(h=>h.Cattle<0 || h.Sown<0 || h.Sown>next.Rules.Farm.SeedMax || h.Water<0 || h.Efficiency<0) ||
                candidate.Shipments.Count(t => t.Carrier==a.Id)>next.Nodes[a.Id].Wagons)
                throw new InvalidDataException($"Некоректний стан {a.Id}.");
        }
        foreach (var t in candidate.Shipments)
        {
            if (!accounts.ContainsKey(t.Seller) || !accounts.ContainsKey(t.Buyer) || t.Seller==t.Buyer ||
                !(t.Seller==t.Carrier || t.Buyer==t.Carrier) || t.Paid<=0 || t.Amount<=0 || t.Amount>next.Rules.Load ||
                !goods.Contains(t.Good) || t.Number<=0 || t.Number>candidate.Sequence || t.Sent>candidate.Hour ||
                t.Sent<0 || t.Arrival<=t.Sent || t.Return<t.Arrival || t.Return<=candidate.Hour ||
                t.Delivered != (t.Arrival<=candidate.Hour))
                throw new InvalidDataException("Некоректний контракт.");
        }
        if(watch!=null) reading=new Step(next,candidate,watch).Read();
        network = next;
        state = candidate;
    }
}
