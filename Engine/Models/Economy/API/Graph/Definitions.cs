namespace Economy.API.Graph;

// Identifiers belong to the external catalog. None of them is a C# settlement enum.
public sealed record Commodity(string Id, string Name, decimal Price);
// Amounts per worker and completed batch. Duration need not divide the simulation step.
public sealed record Recipe(string Id, string Name, Dictionary<string,decimal> Inputs,
    Dictionary<string,decimal> Outputs, int CycleHours = 24);
// Dates are the ends of days 1..PeriodDays. The period may cross a year boundary.
public sealed record CropCalendar(int PeriodDays, int[] SowDays, int[] HarvestDays);
public sealed record CropDates(long NextSow, long NextHarvest);
public sealed record SiteType(string Id, string Name, int Level, int[] Partners,
    bool Households, bool CollectsRent, bool Represents, string[] Recipes);
public enum ToolCurve { TwoStage, Linear }
public enum RentBasis { Gross, AfterSeed }
public sealed record FarmRules(
    int FullCrew, int MinPeople, int MaxPeople,
    decimal SeedMin, decimal SeedMax, decimal BaseYieldPerSeed,
    decimal BasicTools, decimal OptimalTools, decimal BasicGain, decimal FurtherGain,
    decimal WearPerCycle, decimal RentCap, decimal MilkPerDay, decimal MeatPerHead,
    ToolCurve ToolCurve=ToolCurve.TwoStage, RentBasis RentBasis=RentBasis.Gross,
    bool AllowSlaughter=true);
public sealed record Rules(string Food, string Tools, int StepHours, int CycleDays,
    decimal RationPerDay, decimal SpeedKmH, decimal Load, FarmRules Farm,
    CropCalendar? DefaultCalendar=null);
public sealed record Catalog(Rules Rules, Commodity[] Goods, SiteType[] Types, Recipe[] Recipes,
    ObjectTemplates? Templates=null, string? ProfileName=null);

// One household = one cultivated cell. Sown has already left the communal warehouse.
public sealed record Household(string Id, int People, decimal Sown, decimal Water = 1,
    decimal Efficiency = 1, int Cattle = 0);
public sealed record Site(string Id, string Name, string Type, int Population, Household[] Fields,
    decimal Coins, Dictionary<string,decimal> Stock, int Wagons, decimal ReserveDays,
    double X, double Y, string? Recipe = null, int Workers = 0,
    Dictionary<string,decimal>? Targets = null, Dictionary<string,decimal>? Asks = null,
    Dictionary<string,decimal>? Bids = null, Dictionary<string,decimal>? Influence = null,
    CropCalendar? Calendar = null);
public sealed record Ownership(string Subject, string Lord);
public sealed record MarketLink(string A, string B);
public sealed record Road(string A, string B, decimal Km, decimal Difficulty = 1, bool Open = true);
public sealed record Scenario(string Name, Site[] Sites, Ownership[] Ownership,
    MarketLink[] Trade, Road[] Roads, bool AutoTrade = true);
public sealed record GraphSetup(Catalog Catalog, Scenario Scenario);
public sealed record Route(string[] Stops, decimal Km, int Hours);

// Supplied by the composition root. Replacing route calculation does not change contracts.
public interface IRouteMap
{
    Route? Between(string from, string to);
}
public delegate IRouteMap RouteFactory(GraphSetup setup);
