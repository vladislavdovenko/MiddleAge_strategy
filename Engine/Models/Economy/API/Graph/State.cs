namespace Economy.API.Graph;

// Materials have left the store. The site and its immutable recipe determine the output.
public sealed record WorkBatch(long Started, long Due, decimal Workers);
public sealed record Account(string Id, decimal Money, Dictionary<string,decimal> Stock,
    Household[] Fields, decimal MissingFood = 0, decimal SeedFund = 0, WorkBatch? Batch = null);
public sealed record Shipment(long Number, string Seller, string Buyer, string Good,
    decimal Amount, decimal Paid, string Carrier, Route Route, long Sent,
    long Arrival, long Return, bool Delivered = false);
public sealed record Entry(long Hour, string Kind, string Site, string? Other,
    string Good, decimal Amount, decimal Money = 0, long? Contract = null);
public sealed record GraphState(GraphSetup Setup, long Hour, long Sequence,
    Account[] Accounts, Shipment[] Shipments, Entry[] Journal);
public sealed record Quote(string Site, string Good, decimal OnHand, decimal Incoming,
    decimal Target, decimal Offer, decimal Need, decimal Ask, decimal Bid);
public sealed record Assessment(string Site, int Population, int FreeWorkers, int BusyWagons,
    decimal DayNeed, decimal LastDeficit, Quote[] Quotes, CropDates? Dates = null);
public sealed record GraphView(GraphState State, Assessment[] Markets);
// Optional observation, independent of the journal, saved state and simulation decisions.
public sealed record Watch(string Site, string? Field = null);
public sealed record Reading(long Hour, int People, int Cattle, decimal Sown,
    decimal Food, decimal Tools, decimal Fund, decimal Coins, int Spare,
    decimal SeedUsed, Entry[] Events);
public interface IGraphEconomy
{
    Reading? ReadWatch();
    GraphView Inspect();
    Route? RouteBetween(string from, string to);
}
