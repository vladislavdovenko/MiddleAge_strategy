namespace Economy.API.Graph;

// Templates are independent of identity, locations, governance and runtime balances.
public sealed record FamilyTemplate(int People, decimal Sown, decimal Water, decimal Efficiency, int Cattle);
public sealed record SettlementTemplate(string Type, int Population, int Count,
    Dictionary<string,decimal> Stock, decimal Coins, int Wagons, decimal ReserveDays,
    string? Recipe=null, int Workers=0, Dictionary<string,decimal>? Targets=null,
    Dictionary<string,decimal>? Asks=null, Dictionary<string,decimal>? Bids=null);
public sealed record ObjectTemplates(FamilyTemplate Household, SettlementTemplate Village,
    SettlementTemplate Manor);
// Only used when staging an experiment, never copied to the world's catalog.
public sealed record TrialConditions(decimal Food, decimal Tools, decimal Influence, decimal Distance,
    bool AutoTrade=true, bool RentSources=false, string Level="household", bool Linked=false, int Days=28);
public sealed record ModelProfile(string Format, int Version, string Name, Catalog Catalog, TrialConditions Trial);
