using Resources.API;
using Resources.Core;
using Resources.Support;
using System.Diagnostics;
try
{
    string data=Files.FindData(args.Length>0?args[0]:null);
    string output=args.Length>1?args[1]:"benchmarks.csv";
    int iterations=args.Length>2?int.Parse(args[2]):10;
    if(iterations<1||iterations>10000)throw new ArgumentException("Iterations out of range");
    var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain","Legacy"));
    var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics","Legacy"));
    string[] selected=["food","water","wood"];
    t=t with{ResourceIds=selected,Profiles=t.Profiles.Where(x=>selected.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value)};
    p=p with{Layers=p.Layers.Where(x=>selected.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value)};
    using var writer=new StreamWriter(output);writer.WriteLine("side,cells,layers,steps,mean_ms,min_ms,max_ms,allocated_bytes_per_step,max_abs_balance_error");
    foreach(int side in new[]{100,200,250,300,400,500,600,700,800,900,1000})
    {
        var map=MapGenerator.Generate(side,side,1327,t.TerrainIds.Select(id=>new GenerationRule(id,1)).ToArray(),16);
        var stocks=selected.ToDictionary(id=>id,id=>Enumerable.Range(0,side*side).Select(i=> (double)((i*17L+id.Length*11L)%103)).ToArray());
        var d=Files.CreateWorld(data,t,p,side,side,250,1,map) with{InitialStocks=stocks};
        IResourceModel m=new ResourceModelFactory().Create(d);m.AdvanceTo(2);GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        var times=new double[iterations];long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<iterations;i++){long start=Stopwatch.GetTimestamp();m.AdvanceTo(m.NextUpdateHour);times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;}
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        double residual=selected.Max(r=>Math.Abs(m.GetSummary(r).Residual));
        string row=FormattableString.Invariant($"{side},{side*side},{selected.Length},{iterations},{times.Average():F3},{times.Min():F3},{times.Max():F3},{allocated/(double)iterations:F0},{residual:R}");writer.WriteLine(row);writer.Flush();Console.WriteLine(row);
    }
    return 0;
}
catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
