using Economy.API.Graph;
using Economy.Composition;
using World.Contracts;
using System.Text.Json;

var count = 0;
void Test(string label, Action run)
{
    run();
    Console.WriteLine($"OK {++count} {label}");
}
void Check(bool condition,string why="Incorrect result")
{
    if(!condition)throw new Exception(why);
}
void Equal(decimal got,decimal expected) => Check(Math.Abs(got-expected)<0.000001m,$"{got} expected {expected}");
void Reject(Action body)
{
    try {body();} catch(Exception e) when(e is ArgumentException or InvalidDataException){return;}
    throw new Exception("Invalid input accepted");
}
T Read<T>(string id) => JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data",id+".json")),StateJson.Options)!;
GraphSetup Preset(string id="valley")=>new(Read<Catalog>("catalog"),Read<Scenario>(id));
GraphState At(EconomySession s,int hour)
{
    s.Clock.AdvanceTo(hour);
    return s.Economy.Inspect().State;
}
Account Ledger(GraphState s,string id)=>s.Accounts.Single(a=>a.Id==id);
GraphSetup Reference(decimal tools)
{
    var data=Preset("reference");
    foreach(var n in data.Scenario.Sites.Where(n=>n.Fields.Length>0))
        n.Stock["tools"]=tools*n.Fields.Length;
    return data;
}
Test("Unassisted households meet their food and seed needs after maximum rent",()=>{
    var run=new EconomySession(Reference(0));
    var a=At(run,168);
    var villages=a.Accounts.Where(a=>a.Fields.Length>0).ToArray();
    Equal(villages.Sum(a=>a.Fields.Length),200);
    Equal(villages.Sum(a=>a.Fields.Sum(h=>h.People)),800);
    Equal(villages.Sum(a=>a.Stock["food"]),5600);
    Equal(villages.Sum(a=>a.SeedFund),3200);
    var b=At(run,192);
    Equal(b.Accounts.Sum(a=>a.SeedFund),0);
    Equal(b.Accounts.Sum(a=>a.Fields.Sum(h=>h.Sown)),3200);
});
Test("Minimum tool coverage produces 1400 additional rations for the town",()=>{
    var a=At(new(Reference(1)),168);
    Equal(a.Accounts.Where(a=>a.Fields.Length>0).Sum(a=>a.Stock["food"])-5600,1400);
    Equal(a.Journal.Where(e=>e.Kind=="eat" && e.Site=="town").Sum(e=>e.Amount),1400);
});
Test("Tool replacement and a conditional balanced exchange",()=>{
    var a=At(new(Reference(5)),168);
    var output=Ledger(a,"town").Stock["tools"];
    Equal(output,100);
    Equal(a.Journal.Where(e=>e.Kind=="wear").Sum(e=>e.Amount),output);
    Equal(a.Setup.Catalog.Goods.Single(g=>g.Id=="tools").Price*output,1400);
});
Test("Physical, political and market edges have independent meaning",()=>{
    var original=Preset();
    var none=original with {Scenario=original.Scenario with{Trade=[]}};
    var run=new EconomySession(none);
    var path=run.Economy.RouteBetween("east","town")!;
    Equal(path.Hours,12);Equal(path.Km,48);
    Check(path.Stops.SequenceEqual(["east","court","town"]));
    Check(At(run,24).Shipments.Length==0);
    var zero=original with{Scenario=original.Scenario with{Roads=[]}};
    Check(At(new(zero),24).Shipments.Length==0);
    var closed=original.Scenario.Roads.Select(r=>r.B=="town"?r with{Open=false}:r).ToArray();
    Check(new EconomySession(original with{Scenario=original.Scenario with{Roads=closed}}).Economy.RouteBetween("east","town")==null);
});
Test("Village sells before buying, no consumption of goods in transit",()=>{
    var s=new EconomySession(Preset());
    var first=At(s,6);
    var sale=first.Shipments.Single(t=>t.Seller=="east" && t.Buyer=="town");
    Equal(Ledger(first,"east").Money,140);
    Equal(Ledger(first,"town").Stock["food"],80);
    Check(first.Shipments.All(t=>t.Buyer!="east"));
    var second=At(s,12);
    Check(second.Shipments.Any(t=>t.Buyer=="east"&&t.Good=="tools"));
    Equal(Ledger(second,"east").Stock["tools"],8);
    Equal(s.Economy.Inspect().Markets.Single(m=>m.Site=="town").Quotes.Single(q=>q.Good=="food").Incoming,
        second.Shipments.Where(t=>t.Buyer=="town" && !t.Delivered).Sum(t=>t.Amount));
    var third=At(s,(int)sale.Arrival);
    Check(third.Shipments.Single(t=>t.Number==sale.Number).Delivered);
    Equal(third.Accounts.Sum(a=>a.Money),first.Setup.Scenario.Sites.Sum(n=>n.Coins));
});
Test("No duplicate order or debit when offers are visible by two routes",()=>{
    var g=Preset();
    var nodes=g.Scenario.Sites;
    var x=Array.FindIndex(nodes,n=>n.Id=="town");
    nodes[x]=nodes[x] with{ReserveDays=2};
    var a=At(new(g),12);
    Equal(a.Journal.Where(e=>e.Kind=="dispatch" && e.Other=="town").Sum(e=>e.Amount),16);
});
Test("Reordering the scenario cannot determine the auction result",()=>{
    var a=Preset();var b=Preset();Array.Reverse(b.Scenario.Sites);
    var r1=At(new(a),48);var r2=At(new(b),48);
    Check(r1.Journal.SequenceEqual(r2.Journal));
});
Test("A checkpoint in transit resumes without a second payment",()=>{
    var one=new EconomySession(Preset());
    At(one,12);
    var snapshot=StateJson.Copy(one.Clock.Capture());
    var two=EconomySession.Load(snapshot);
    At(one,168);At(two,168);
    Check(JsonSerializer.Serialize(one.Clock.Capture())==JsonSerializer.Serialize(two.Clock.Capture()));
    Reject(()=>EconomySession.Load(snapshot with{Hour=42}));
});
Test("Snapshot edits do not leak into live state",()=>{
    var s=new EconomySession(Preset());
    s.Economy.Inspect().State.Accounts[0].Stock["food"]=-90;
    Check(At(s,0).Accounts[0].Stock["food"]>=0);
});
Test("Validation rejects dangling, repeated, cyclic and disallowed links",()=>{
    var g=Preset();var s=g.Scenario;
    void Bad(Scenario b)=>Reject(()=>new EconomySession(g with {Scenario=b}));
    Bad(s with {Trade=[new("east","town")]});
    Bad(s with {Trade=[new("court","west"),new("west","court")]});
    Bad(s with {Roads=[new("east","z",1)]});
    Bad(s with {Roads=[new("east","west",0)]});
    var other=s.Sites.Single(n=>n.Id=="court") with{Id="new"};
    Bad(s with {Sites=[..s.Sites,other],Ownership=[new("new","court"),new("court","new")]});
    Bad(s with {Ownership=[new("east","court"),new("east","new")],Sites=[..s.Sites,other]});
});
Test("No starvation deaths, penalties or food generation from an idle caravan",()=>{
    var g=Reference(0);var town=g.Scenario.Sites.Single(x=>x.Id=="town");
    town.Stock.Clear();
    var a=At(new(g),168);
    Equal(Ledger(a,"town").MissingFood,200);
    Equal(Ledger(a,"town").Stock["tools"],100);
});
Test("Livestock feeds residents before emergency slaughter",()=>{
    var g=Preset();var n=g.Scenario.Sites.Single(x=>x.Id=="west");n.Stock["food"]=20;
    var a=At(new(g with{Scenario=g.Scenario with {AutoTrade=false}}),24);
    Equal(Ledger(a,"west").Stock["food"],5.5m);
    Equal(Ledger(a,"west").Fields.Sum(h=>h.Cattle),0);
});
Test("Competing normalized shares are paid once, neutral share stays with village",()=>{
    var g=Reference(1);
    var site=g.Scenario.Sites.First(n=>n.Id=="a");
    var estate=g.Scenario.Sites.Single(n=>n.Id=="court");
    var village=site with {Influence=new(){{"court",.25m},{"other",.5m}}};
    var s=g.Scenario with {Sites=[village,estate,estate with{Id="other"}],Ownership=[],Trade=[],Roads=[]};
    var a=At(new(g with{Scenario=s}),168);
    Equal(Ledger(a,"court").Stock["food"],212.5m);
    Equal(Ledger(a,"other").Stock["food"],425);
    Equal(Ledger(a,"a").Stock["food"],1962.5m);
});
Console.WriteLine($"Passed {count} checks");
