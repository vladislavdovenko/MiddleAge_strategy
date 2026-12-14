using System.Globalization;
using System.Text.Json;
using Resources.API;
using Resources.Core;
using Resources.Support;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
string root=Path.GetFullPath(args[0]), variant=args[1], output=Path.GetFullPath(args[2]);
Directory.CreateDirectory(output);
var settings=Files.Read<Experiment>(Path.Combine(root,"tests/Influence/Parameters.json"));
var choice=settings.Variants[variant];
string data=Path.Combine(root,"Engine/Models/Resources/Data");
var terrain=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain","InfluenceDemo"));
var physics=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics","InfluenceDemo"));
string lord="influence_a",neutral="influence_neutral";
string[] ids=[lord,neutral];
terrain=terrain with{ResourceIds=ids,Profiles=ids.ToDictionary(id=>id,id=>terrain.Profiles[id].ToDictionary(p=>p.Key,p=>p.Value with{Decay=choice.Decay,Capacity=settings.Capacity}))};
var group=new InfluenceGroup("political",settings.Capacity,ids);
physics=physics with{Layers=ids.ToDictionary(id=>id,id=>physics.Layers[id] with{Mobility=choice.Mobility}),InfluenceGroups=[group]};
int w=settings.Width,h=settings.Height,cx=w/2,cy=h/2,center=cy*w+cx;
var map=Enumerable.Repeat(settings.FillTerrain,w*h).ToArray();
map[center]=settings.SourceTerrain;
var model=new ResourceModelFactory().Create(Files.CreateWorld(data,terrain,physics,w,h,settings.CellMeters,settings.StepHours,map));
model.AddInfluenceGroup(group);
model.RegisterObjectType(new("estate_source","Single manor",[],[new Quantity(lord,settings.SourcePerHour)]));
model.CreateObject(new("estate:1","estate_source",center));
Files.Write(Path.Combine(output,"settings.json"),new{variant,choice,settings,terrain,physics});
using var profile=new StreamWriter(Path.Combine(output,"profile.csv"));
using var totals=new StreamWriter(Path.Combine(output,"summary.csv"));
profile.WriteLine("variant,hour,radius_cells,distance_m,cardinal_mean,ring_mean,ring_min,ring_max,neutral_ring_mean,ring_cells");
totals.WriteLine("variant,hour,center,lord_total,neutral_total,area_ge_1,area_ge_10,area_ge_25,area_ge_50,area_ge_75,lord_residual,neutral_residual");
var distances=Enumerable.Range(0,w*h).Select(i=>Math.Sqrt(Math.Pow(i%w-cx,2)+Math.Pow(i/w-cy,2))).ToArray();
foreach(var hour in settings.SampleHours)
{
    model.AdvanceTo(hour);
    var a=model.GetStocks(lord);var n=model.GetStocks(neutral);
    if(a.Any(x=>!double.IsFinite(x)||x<0)||n.Any(x=>!double.IsFinite(x)||x<0)||a.Zip(n).Any(p=>p.First+p.Second>settings.Capacity+1e-7))throw new Exception("Invalid influence state");
    var ls=model.GetSummary(lord);var ns=model.GetSummary(neutral);
    if(Math.Abs(ls.Residual)>1e-6*Math.Max(1,ls.Stock)||Math.Abs(ns.Residual)>1e-6*Math.Max(1,ns.Stock))throw new Exception("Ledger residual");
    double Area(double percent)=>a.Count(x=>x>=settings.Capacity*percent/100)*settings.CellMeters*settings.CellMeters/1e6;
    var line=FormattableString.Invariant($"{variant},{hour},{a[center]:R},{ls.Stock:R},{ns.Stock:R},{Area(1):R},{Area(10):R},{Area(25):R},{Area(50):R},{Area(75):R},{ls.Residual:R},{ns.Residual:R}");
    totals.WriteLine(line);totals.Flush();Console.WriteLine("TOTAL "+line);
    foreach(var radius in settings.RadiiCells)
    {
        int[] ring=Enumerable.Range(0,a.Length).Where(i=>Math.Abs(distances[i]-radius)<.5).ToArray();
        int[] card=[center+radius,center-radius,center+radius*w,center-radius*w];
        var row=FormattableString.Invariant($"{variant},{hour},{radius},{radius*settings.CellMeters:R},{card.Average(i=>a[i]):R},{ring.Average(i=>a[i]):R},{ring.Min(i=>a[i]):R},{ring.Max(i=>a[i]):R},{ring.Average(i=>n[i]):R},{ring.Length}");
        profile.WriteLine(row);Console.WriteLine("PROFILE "+row);
    }
    profile.Flush();
    using var grid=new StreamWriter(Path.Combine(output,$"map-{hour}.csv"));
    grid.WriteLine("x,y,lord,neutral");
    for(int i=0;i<a.Length;i++)grid.WriteLine(FormattableString.Invariant($"{i%w},{i/w},{a[i]:R},{n[i]:R}"));
}
Console.WriteLine("PASS all samples finite, nonnegative, capacity bounded, ledger conserved");
record Variant(double Mobility,double Decay);
record Experiment(int Width,int Height,double CellMeters,double StepHours,string FillTerrain,string SourceTerrain,double SourcePerHour,double Capacity,int[] SampleHours,int[] RadiiCells,Dictionary<string,Variant> Variants);
