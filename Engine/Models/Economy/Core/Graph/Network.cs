using Economy.API.Graph;

namespace Economy.Core.Graph;

internal sealed class Network
{
    public readonly GraphSetup Setup;
    public Rules Rules => Setup.Catalog.Rules;
    public readonly Site[] Sites;
    public readonly Site[] Workshops;
    public readonly Dictionary<string,Site> Nodes;
    public readonly Dictionary<string,SiteType> Types;
    public readonly Dictionary<string,Recipe> Recipes;
    public readonly Dictionary<string,CropSchedule> Crops;
    public readonly IRouteMap Roads;
    public readonly Dictionary<string,string[]> Partners;

    public Network(GraphSetup setup, RouteFactory routes)
    {
        DefinitionCheck.Validate(setup);
        Setup = setup;
        Sites = setup.Scenario.Sites.OrderBy(n => n.Id,StringComparer.Ordinal).ToArray();
        Workshops = Sites.Where(n => n.Recipe != null && n.Workers > 0).ToArray();
        Nodes = Sites.ToDictionary(n => n.Id);
        Types = setup.Catalog.Types.ToDictionary(t => t.Id);
        Recipes = setup.Catalog.Recipes.ToDictionary(r => r.Id);
        var standard = new CropSchedule(Rules.DefaultCalendar ?? new(Rules.CycleDays, [1], [Rules.CycleDays]));
        Crops = Sites.Where(n => n.Fields.Length > 0).ToDictionary(n => n.Id,
            n => n.Calendar is { } calendar ? new CropSchedule(calendar) : standard);
        Roads = routes(setup);
        var direct = Sites.ToDictionary(n => n.Id, _ => new HashSet<string>());
        foreach (var e in setup.Scenario.Trade)
        {
            direct[e.A].Add(e.B);
            direct[e.B].Add(e.A);
        }
        // Delegate the original order over one market tier. Never re-export a copy recursively.
        var reach = direct.ToDictionary(p => p.Key, p => p.Value.ToHashSet());
        foreach (var e in setup.Scenario.Ownership)
        {
            if (!direct[e.Subject].Contains(e.Lord) || !Types[Nodes[e.Lord].Type].Represents) continue;
            foreach (var other in direct[e.Lord])
            {
                if (other == e.Subject || Types[Nodes[other].Type].Level < Types[Nodes[e.Lord].Type].Level) continue;
                reach[e.Subject].Add(other);
                reach[other].Add(e.Subject);
            }
        }
        Partners = reach.ToDictionary(p => p.Key, p => p.Value.Order(StringComparer.Ordinal).ToArray());
    }

    public int People(Account a) => Nodes[a.Id].Population + a.Fields.Sum(h => h.People);
    public int Spare(Account a) => AvailableWorkers(Nodes[a.Id],a,Rules.Farm);
    internal static int AvailableWorkers(Site site, Account a, FarmRules farm) =>
        site.Population + a.Fields.Sum(h => Math.Max(0,Math.Max(0,h.People - farm.FullCrew) - h.Cattle));
}
