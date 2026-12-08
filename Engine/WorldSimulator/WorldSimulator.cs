using World.Contracts;
namespace World.Simulator;
public sealed class WorldSimulator
{
    private readonly IWorldModule[] modules;
    public double Hour {get;private set;}
    public WorldSimulator(IEnumerable<IWorldModule> input,double startHour=0){
        if(!double.IsFinite(startHour)||startHour<0)throw new ArgumentOutOfRangeException(nameof(startHour));Hour=startHour;
        var pending=input.ToDictionary(m=>m.Id,StringComparer.Ordinal);var ordered=new List<IWorldModule>();
        foreach(var m in pending.Values)if(m.Dependencies.Any(d=>!pending.ContainsKey(d)))throw new ArgumentException("Missing dependency: "+m.Id);
        while(pending.Count>0){var next=pending.Values.Where(m=>m.Dependencies.All(d=>ordered.Any(x=>x.Id==d))).OrderBy(m=>m.Id,StringComparer.Ordinal).FirstOrDefault()??throw new ArgumentException("Dependency cycle");ordered.Add(next);pending.Remove(next.Id);}modules=ordered.ToArray();
    }
    public void AdvanceTo(double target){if(!double.IsFinite(target)||target<Hour)throw new ArgumentOutOfRangeException(nameof(target));
        while(true){double next=modules.Where(m=>m.NextHour.HasValue).Select(m=>m.NextHour!.Value).DefaultIfEmpty(double.PositiveInfinity).Min();if(next>target)break;if(next<Hour||!double.IsFinite(next))throw new InvalidOperationException("Invalid module schedule");Hour=next;
            foreach(var m in modules){if(m.NextHour!=next)continue;m.Tick(next);if(m.NextHour.HasValue&&m.NextHour.Value<=next)throw new InvalidOperationException("Module did not advance: "+m.Id);}}
        Hour=target;
    }
    public WorldSave Capture()=>new(1,Hour,modules.Select(m=>new ModuleSave(m.Id,m.Version,m.Capture())).ToArray());
    public void Restore(WorldSave save){if(save.Schema!=1||!double.IsFinite(save.Hour)||save.Hour<0||save.Modules.Length!=modules.Length)throw new InvalidDataException("Incompatible save");foreach(var m in modules){var s=save.Modules.Single(x=>x.Id==m.Id);if(s.Version!=m.Version)throw new InvalidDataException("Module version mismatch: "+m.Id);}var previous=Capture();try{foreach(var m in modules)m.Restore(save.Modules.Single(x=>x.Id==m.Id).State);if(modules.Any(m=>m.NextHour.HasValue&&m.NextHour.Value<save.Hour))throw new InvalidDataException("Saved schedule in the past");Hour=save.Hour;}catch{foreach(var m in modules)m.Restore(previous.Modules.Single(x=>x.Id==m.Id).State);Hour=previous.Hour;throw;}}
}
