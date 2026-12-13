using System.Text.Json;
using Economy.API.Graph;
using World.Contracts;

namespace Economy.Core.Graph;

public sealed class GraphEconomy : IGraphEconomy, IWorldModule
{
    readonly RouteFactory routes;
    Network network;
    GraphState state;
    public string Id => "economy.graph";
    public int Version => 1;
    public IReadOnlyList<string> Dependencies => [];
    public double? NextHour => state.Hour + network.Rules.StepHours;

    public GraphEconomy(GraphSetup setup, RouteFactory routes)
    {
        this.routes = routes;
        network = new Network(StateJson.Copy(setup),routes);
        state = new GraphState(network.Setup,0,0,network.Sites.Select(n =>
            new Account(n.Id,n.Coins,new(n.Stock),[..n.Fields])).ToArray(),[],[]);
    }

    public void Tick(double hour)
    {
        if (hour != NextHour) throw new InvalidOperationException("Unexpected economy step");
        // All writes are private to this step until every operation succeeds.
        state = new Step(network,state).Advance((long)hour);
    }

    public GraphView Inspect() => StateJson.Copy(new GraphView(state,new Step(network,state).Assess()));
    public Route? RouteBetween(string from, string to) => network.Roads.Between(from,to) is { } r ? StateJson.Copy(r) : null;
    public JsonElement Capture() => StateJson.Pack(state);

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
            var original = next.Nodes[a.Id].Fields;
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
        network = next;
        state = candidate;
    }
}
