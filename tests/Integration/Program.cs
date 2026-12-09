using Routing.API;
using Routing.Core;
using Economy.API;
using Economy.Core;
using Knowledge.Core;
using WorldObjects.API;
using Resources.API;
using Resources.Core;
using Resources.Support;
using World.Builder;
using World.Contracts;
using World.Generator;
using World.Simulator;
using System.Text.Json;

string root=args.Length>0?Path.GetFullPath(args[0]):Environment.CurrentDirectory;string data=Path.Combine(root,"Engine","Models","Resources","Data");var config=Files.Read<GenerationSettings>(Path.Combine(root,"Content","Campaigns","EconomyTest","Standard.json"));var e=Files.Read<EconomySettings>(Path.Combine(root,"Engine","Models","Economy","Data","Standard.json"));int tests=0;
void Check(bool ok,string message){if(!ok)throw new Exception("FAILED: "+message);tests++;Console.WriteLine("PASS "+message);}
SiteTemplate Empty()=>new(0,0,0,0,0,0,0,0,100,0,0);
SiteTemplate Village(int n=100,double foodDays=10)=>new(1,n,n,100,100,foodDays,0,0,5000,0,0);
GenerationSettings Small()=>config with{Width=14,Height=14,Seed=123,MinimumSiteDistanceCells=2,Cities=Empty(),Villages=Village(),Estates=Empty(),InfluenceWarmupIterations=100,Landscape="Uniform"};
// The Uniform resource preset is meadow; replace the generated map explicitly for deterministic fixtures.
GeneratedWorld Fixture(GenerationSettings g,EconomySettings s){var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",g.TerrainPreset));var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",g.PhysicsPreset));var map=Enumerable.Repeat("meadow",g.Width*g.Height).ToArray();var w=Files.CreateWorld(data,t,p,g.Width,g.Height,g.CellMeters,1,map);int cell=(g.Height/2)*g.Width+g.Width/2;var site=new Site("village:1",SiteKind.Village,"Village",cell,(cell%g.Width+.5)*g.CellMeters,(cell/g.Width+.5)*g.CellMeters,g.Villages.MinPopulation,0,null,g.Villages.StorageCapacity);var sites=new[]{new SiteInitial(site,100,site.Population*s.FoodPerPersonDay*g.Villages.InitialFoodDays,0,0)};return new(g,w,sites,[]);}
var g=Small();var initial=Fixture(g,e);var world=WorldBuilder.Build(initial,e,data);var v=world.Objects.Sites().Single();
Check(world.Simulator.Hour==0&&world.Resources.Hour==0,"Influence warmup consumes no model time");Check(world.Objects.Fields().Length==0,"No instant fields at generation");Check(world.Objects.Pending().Length==25,"100 people schedule 25 fields");Check(Math.Abs(world.Resources.GetStored(v.Id,"food")-975)<1e-8,"25 development operations cost exactly 25 food");Check(world.Objects.Pending().All(p=>p.DueHour==Math.Ceiling(Math.Sqrt(Math.Pow(p.Cell%g.Width-v.Cell%g.Width,2)+Math.Pow(p.Cell/g.Width-v.Cell/g.Width,2))*e.DevelopmentHoursPerCell)),"Development time proportional to distance");
world.Simulator.AdvanceTo(11.5);Check(world.Objects.Fields().Length==0,"No early development");world.Simulator.AdvanceTo(12);Check(world.Objects.Fields().Length==4,"Nearest four fields finish first");world.Simulator.AdvanceTo(60);Check(world.Objects.Fields().Length==25&&world.Objects.Fields().Select(f=>f.Cell).Distinct().Count()==25,"All 25 unique fields completed");
var before=world.Capture();double h=world.Simulator.Hour;world.Simulator.AdvanceTo(h+12.5);var middle=world.Capture();var restored=WorldBuilder.Restore(middle);world.Simulator.AdvanceTo(h+36);restored.Simulator.AdvanceTo(h+36);Check(JsonSerializer.Serialize(world.Capture(),StateJson.Options)==JsonSerializer.Serialize(restored.Capture(),StateJson.Options),"Save/restore at a fractional hour reproduces continuation");
// Terrain changes preserve physical stock, including stock above the new terrain capacity.
var cell=world.Objects.Fields().First().Cell;world.Resources.AddResource(cell,"food",123,"test abandonment stock");double old=world.Resources.GetCell(cell,"food").Stock;world.Resources.SetCellType(cell,"meadow");Check(world.Resources.GetCell(cell,"food").Stock==old,"Field -> meadow does not delete food");world.Resources.SetCellType(cell,"field");
var stored=world.Resources.GetStored(v.Id,"food");world.Resources.RegisterObjectType(new("test-carrier","carrier",[],[],[new StoragePort("food",500)]));world.Resources.CreateObject(new("test-cargo","test-carrier",v.Cell));world.Resources.TransferStored(v.Id,"test-cargo","food",Math.Min(stored,5),"test");Check(Math.Abs(world.Resources.GetSummary("food").Residual)<1e-6,"Isolated transfer conserves resource mass");world.Resources.TransferStored("test-cargo",v.Id,"food",world.Resources.GetStored("test-cargo","food"),"return");world.Resources.RemoveObject("test-cargo");
var market=LegacyPricing.Review(e,"x","food",120,10,null,20);Check(Math.Abs(market.Ask-e.BasePrice*e.AskMultiplier)<1e-10,"Legacy price formula at target supply");var shortage=LegacyPricing.Review(e,"x","food",10,10,null,20);Check(shortage.Ask>market.Ask,"Shortage raises price");
var knowledge=new KnowledgeModel();var report=new MarketReport("b",2,[new("food",2,1.8,10,0,100,15)]);knowledge.Send("a",report,10.5);var clock=new WorldSimulator([knowledge]);clock.AdvanceTo(10.49);Check(knowledge.Known("a").Length==0,"Market report not delivered early");clock.AdvanceTo(10.5);Check(knowledge.Known("a").Single().Report.ObservedHour==2,"Information retains observed timestamp");knowledge.Receive("a",report with{ObservedHour=1},11);Check(knowledge.Known("a").Single().Report.ObservedHour==2,"Old report does not replace newer report");
var graph=new RoutingModel([new("ab","a","b",[0,1],1,2,1,.01),new("ac","a","c",[0,2],2,3,1,.01),new("cb","c","b",[2,1],2,3,1,.01)]);Check(graph.FindRoute("a","b",0)!.Edges.SequenceEqual(new[]{"ab"}),"Direct route selected");graph.SetRouteOpen("ab",false);Check(graph.FindRoute("a","b",0)!.Edges.SequenceEqual(new[]{"ac","cb"}),"Closed route has alternate path");var finance=new EconomyModel(e,[new("a",100),new("b",100),new("c",100)]);finance.TransferMoney("a","b",25);Check(finance.TotalMoney==300&&finance.Money("a")==75,"Money transfers preserve total");
// A small randomized integrated world verifies the public module boundaries and long-lived invariants.
var small=config with{Width=20,Height=20,Seed=27,MinimumSiteDistanceCells=2,Cities=config.Cities with{Count=1,MinPopulation=40,MaxPopulation=50},Villages=config.Villages with{Count=2,MinPopulation=36,MaxPopulation=40},Estates=config.Estates with{Count=1},InfluenceWarmupIterations=100};var sample=WorldBuilder.Build(WorldGenerator.Generate(small,e,data,new TerrainGraphBuilder()),e,data);Check(sample.Resources.GetInfluenceGroups().Single().ResourceIds.Any(r=>r.StartsWith("influence:lord:")),"Manor owner has a distinct competitive influence layer");var estate=sample.Objects.Sites().Single(s=>s.Kind==SiteKind.Estate);Check(sample.Resources.GetCell(estate.Cell,"influence:"+estate.OwnerId).Stock>0,"Estate generates its own influence during warmup");Check(sample.Knowledge.Known(estate.Id).Length==0,"No global market knowledge at start");
for(int day=1;day<=14;day++){sample.Simulator.AdvanceTo(day*24);if(sample.Economy.TotalMoney!=sample.Economy.InitialMoney||sample.Objects.Sites().Any(s=>s.Population<0)||sample.Resources.GetResources().Any(r=>Math.Abs(sample.Resources.GetSummary(r.Id).Residual)>1e-5*Math.Max(1,sample.Resources.GetSummary(r.Id).Stock+sample.Resources.GetSummary(r.Id).IsolatedStock)))throw new Exception("Conservation failed at day "+day);}
Check(true,"14-day random economy: nonnegative population, money and resource balance");Check(sample.Objects.Fields().Any()&&sample.Economy.Events().Any(x=>x.Kind=="FieldCreated"),"Timed land development remains active (generation is tested separately)");
// Fixed, non-diffusing food fixture: check entitlement, harvest, tax, sowing and famine in isolation.
var ag=Small() with{Villages=Village(4,100),Estates=Empty()};
var agInitial=Fixture(ag,e);
var manor=new Site("estate:1",SiteKind.Estate,"Manor",0,125,125,4,0,"lord:1",5000);
agInitial=agInitial with{Sites=agInitial.Sites.Append(new SiteInitial(manor,100,0,0,0)).ToArray()};
var farm=WorldBuilder.Build(agInitial,e,data);
var rr=farm.Resources;
var vill=farm.Objects.Sites().Single(s=>s.Kind==SiteKind.Village);
var foodPhysics=rr.GetProfiles().Single(l=>l.ResourceId=="food").Physics;
rr.SetPhysics("food",foodPhysics with{Diffusion=false,Generate=false,Spoilage=false,Absorption=false});
rr.SetResourceStock(manor.Cell,"food",100,"fixture forbidden manor cell");
rr.SetResourceStock(vill.Cell,"food",100,"fixture forbidden village cell");
farm.Simulator.AdvanceTo(12);
var agField=farm.Objects.Fields().Single();
Check(rr.GetCell(manor.Cell,"food").Stock==100&&rr.GetStored(manor.Id,"food")==0,"Manor cannot eat or collect food from its site cell");
Check(rr.GetCell(vill.Cell,"food").Stock==100,"Village does not collect food from reeve site cell");
rr.SetResourceStock(agField.Cell,"food",40,"fixture harvest");
farm.Simulator.AdvanceTo(167);
Check(Math.Abs(rr.GetCell(agField.Cell,"food").Stock-40)<1e-8,"Village consumes communal storage before fields; no hourly harvest");
foreach(var id in rr.GetInfluenceGroups().Single().ResourceIds)
    rr.SetPhysics(id,rr.GetProfiles().Single(l=>l.ResourceId==id).Physics with{Diffusion=false,Generate=false,Production=false,Spoilage=false,Absorption=false});
double cap=rr.GetInfluenceGroups().Single().Capacity;
rr.SetResourceStock(agField.Cell,"influence_neutral",0,"fixture influence");
rr.SetResourceStock(agField.Cell,"influence:lord:1",cap,"fixture influence");
double beforeVillage=rr.GetStored(vill.Id,"food");
farm.Simulator.AdvanceTo(168);
var harvest=farm.Economy.Events().Single(x=>x.Kind=="Harvest"&&x.Hour==168);
var tax=farm.Economy.Events().Single(x=>x.Kind=="Rent"&&x.Hour==168);
Check(Math.Abs(harvest.Quantity-40)<1e-8&&Math.Abs(tax.Quantity-10)<1e-8,"Harvest taxes entire field stock at field influence times max rent");
Check(rr.GetCell(agField.Cell,"food").Stock<1e-8&&Math.Abs(rr.GetStored(vill.Id,"food")-(beforeVillage+30-4.0/24))<1e-7,"Net harvest goes to communal storage; no seed retained");
farm.Simulator.AdvanceTo(191);
Check(rr.GetCell(agField.Cell,"food").Stock<1e-8,"No sowing until 24 hours after harvest");
var savedBeforeSowing=farm.Capture();
var sowRestored=WorldBuilder.Restore(savedBeforeSowing);
double beforeSeed=rr.GetStored(vill.Id,"food");
farm.Simulator.AdvanceTo(192);sowRestored.Simulator.AdvanceTo(192);
Check(Math.Abs(rr.GetCell(agField.Cell,"food").Stock-e.SeedFoodPerField)<1e-8&&Math.Abs(rr.GetStored(vill.Id,"food")-(beforeSeed-e.SeedFoodPerField-4.0/24))<1e-7,"Next-day sowing transfers grain from communal store");
Check(JsonSerializer.Serialize(farm.Capture(),StateJson.Options)==JsonSerializer.Serialize(sowRestored.Capture(),StateJson.Options),"Save/restore preserves next-day sowing");
rr.WithdrawStored(vill.Id,"food",rr.GetStored(vill.Id,"food"),"fixture hunger");
farm.Simulator.AdvanceTo(193);
Check(rr.GetCell(agField.Cell,"food").Stock<e.SeedFoodPerField&&farm.Economy.Events().Any(x=>x.Kind=="SeedConsumed"&&x.Hour==193),"Hungry village may eat its seed grain after communal stocks run out");
Check(Math.Abs(rr.GetSummary("food").Residual)<1e-6,"Harvest, rent, sowing and consumption conserve accounted food");
Console.WriteLine($"{tests} assertions passed");
