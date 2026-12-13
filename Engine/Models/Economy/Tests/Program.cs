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

GraphSetup Workshop(int cycle, int step=6, decimal material=24)
{
    var g=Preset();
    var recipe=new Recipe("guild","Тест",new(){{"clay",2}},new(){{"tools",3}},cycle);
    var catalog=g.Catalog with {
        Goods=[..g.Catalog.Goods,new("clay","Глина",1)],
        Recipes=[recipe,..g.Catalog.Recipes.Where(x=>x.Id!=recipe.Id)],
        Rules=g.Catalog.Rules with {StepHours=step}
    };
    var town=g.Scenario.Sites.Single(n=>n.Id=="town") with {
        Workers=1, Stock=new(){{"food",5000},{"clay",material},{"tools",0}}
    };
    return new(catalog,new("Тест",[town],[],[],[],false));
}
Test("Short and uneven batches complete once regardless of the simulation step",()=>{
    foreach(int duration in new[]{2,5,6,11,24})
    foreach(int step in new[]{1,6,24})
    {
        var state=At(new(Workshop(duration,step,100)),24);
        var a=Ledger(state,"town");
        int count=24/duration;
        Equal(a.Stock["tools"],3*count);
        Equal(a.Stock["clay"],100-2*(count+1));
        Check(state.Journal.Where(e=>e.Kind=="produce").Select(e=>e.Hour)
            .SequenceEqual(Enumerable.Range(1,count).Select(n=>(long)n*duration)));
        Equal(a.Batch!.Due,(count+1)*duration);
    }
});
Test("Concurrent workshops have independent deadlines, no synthetic shared day",()=>{
    var g=Workshop(5);
    var first=g.Scenario.Sites.Single();
    var second=first with {Id="second",Recipe="turn",Stock=new(first.Stock)};
    var c=g.Catalog with {
        Recipes=[..g.Catalog.Recipes,g.Catalog.Recipes.First() with {Id="turn",CycleHours=13}],
        Types=g.Catalog.Types.Select(t=>t.Id==first.Type?t with {Recipes=[..t.Recipes,"turn"]}:t).ToArray()
    };
    var state=At(new(new GraphSetup(c,g.Scenario with {Sites=[first,second]})),24);
    Equal(Ledger(state,first.Id).Stock["tools"],12);
    Equal(Ledger(state,second.Id).Stock["tools"],3);
    Check(state.Journal.Select(e=>e.Hour).SequenceEqual(state.Journal.Select(e=>e.Hour).Order()));
});
Test("Long work reserves inputs once, survives reload and cannot restart without stock",()=>{
    var s=new EconomySession(Workshop(37,6,2));
    var before=At(s,36);
    var a=Ledger(before,"town");
    Equal(a.Stock["clay"],0);Equal(a.Stock["tools"],0);Equal(a.Batch!.Due,37);
    var snapshot=s.Clock.Capture();
    var resumed=EconomySession.Load(StateJson.Copy(snapshot));
    var after=At(resumed,84);
    Equal(Ledger(after,"town").Stock["tools"],3);
    Check(Ledger(after,"town").Batch==null);
    Equal(after.Journal.Single(e=>e.Kind=="input").Hour,0);
    Equal(after.Journal.Single(e=>e.Kind=="produce").Hour,37);
    At(s,84);
    Check(JsonSerializer.Serialize(s.Clock.Capture())==JsonSerializer.Serialize(resumed.Clock.Capture()));
    var bad=before with {Accounts=[a with{Batch=a.Batch with {Due=36}}]};
    Reject(()=>EconomySession.Load(snapshot with {Modules=[snapshot.Modules.Single() with {State=StateJson.Pack(bad)}]}));
});
Test("Delivered material cannot feed an earlier cycle or get resold while in use",()=>{
    var g=Workshop(5,6,0);
    var buyer=g.Scenario.Sites.Single() with {Targets=new(){{"clay",2}},Coins=2};
    var seller=buyer with {Id="source",Type="estate",Population=0,Recipe=null,Workers=0,
        Stock=new(){{"clay",2}},Targets=null,Coins=0};
    var scenario=new Scenario("Поставка",[buyer,seller],[],[new("source","town")],[new("source","town",4)]);
    var s=new EconomySession(g with {Scenario=scenario});
    var twelve=At(s,12);
    var a=Ledger(twelve,"town");
    Equal(twelve.Journal.Single(e=>e.Kind=="delivery").Hour,12);
    Equal(a.Stock["tools"],0);
    Equal(a.Stock["clay"],0);
    Equal(a.Batch!.Started,12);
    Equal(a.Batch.Due,17);
    Equal(s.Economy.Inspect().Markets.Single(m=>m.Site=="town").Quotes.Single(q=>q.Good=="clay").Offer,0);
    Equal(At(s,18).Journal.Single(e=>e.Kind=="produce").Hour,17);
});
Test("Version one saves retain their daily clock without double output",()=>{
    var original=new EconomySession(Preset());
    var mid=At(original,12);
    var old=mid with {Accounts=mid.Accounts.Select(a=>a with {Batch=null}).ToArray()};
    var v1=JsonSerializer.Serialize(old,StateJson.Options).Replace(",\"cycleHours\":24","");
    var session=EconomySession.Load(new WorldSave(1,12,[new("economy.graph",1,JsonDocument.Parse(v1).RootElement)]));
    var a=At(session,24);
    Equal(Ledger(a,"town").Stock["tools"],Ledger(At(original,24),"town").Stock["tools"]);
    Equal(a.Journal.Single(e=>e.Kind=="produce"&&e.Site=="town").Hour,24);
});
GraphSetup LocalCrops(CropCalendar calendar)
{
    var g=Preset();
    var sites=g.Scenario.Sites.Select(n=>n.Id=="east"?n with {Calendar=calendar,ReserveDays=400}:n).ToArray();
    return g with {Scenario=g.Scenario with {Sites=sites,AutoTrade=false}};
}
Assessment East(EconomySession s)=>s.Economy.Inspect().Markets.Single(m=>m.Site=="east");
Test("Irregular crop dates control stocks, rent, sowing and the market, independently of a neighbour",()=>{
    var s=new EconomySession(LocalCrops(new(16,[1,9],[6,15])));
    Equal(East(s).Quotes.Single(q=>q.Good=="food").Target,6*32);
    At(s,144);
    Equal(East(s).Quotes.Single(q=>q.Good=="food").Target,9*32);
    Equal(East(s).Dates!.NextSow,216);
    Equal(East(s).Dates!.NextHarvest,360);
    var resumed=EconomySession.Load(s.Clock.Capture());
    var end=At(resumed,17*24);
    long[] Events(string id,string kind)=>end.Journal.Where(e=>e.Site==id&&e.Kind==kind).Select(e=>e.Hour).ToArray();
    Check(Events("east","harvest").SequenceEqual([144L,360L]));
    Check(Events("east","rent").SequenceEqual([144L,360L]));
    Check(Events("east","sow").SequenceEqual([216L,408L]));
    Check(Events("west","harvest").SequenceEqual([168L,336L]));
    Equal(East(resumed).Dates!.NextHarvest,22*24);
});
Test("Overwintered crops schedule the next harvest in the following year",()=>{
    var s=new EconomySession(LocalCrops(new(365,[300],[2])));
    At(s,48);
    Equal(East(s).Dates!.NextSow,300*24);
    Equal(East(s).Dates!.NextHarvest,367*24);
    Equal(East(s).Quotes.Single(q=>q.Good=="food").Target,365*32);
});
Test("Invalid workshop durations and conflicting crop dates are rejected",()=>{
    Reject(()=>new EconomySession(Workshop(0)));
    foreach(var bad in new CropCalendar[]{
        new(7,[0],[7]),new(7,[1],[8]),new(7,[3],[3]),new(7,[],[]),
        new(7,[1,1],[2,6]),new(7,[1,2],[3,7]),new(7,[1],[2,6])})
        Reject(()=>new EconomySession(LocalCrops(bad)));
});
Console.WriteLine($"Passed {count} checks");
