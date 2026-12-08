using Resources.API;
namespace Resources.Core;
internal sealed partial class ResourceModel
{
    private void ValidateEffective(LayerDefinition l){foreach(double at in modifiers.Where(m=>m.ResourceId==l.ResourceId).SelectMany(m=>new[]{m.StartHour,m.EndHour??Hour}).Where(t=>t>=Hour).Append(Hour).Distinct())_=BuildProfiles(l,at);}
    private CellProfile[] BuildProfiles(LayerDefinition l,double at){var result=new CellProfile[N];for(int i=0;i<N;i++)result[i]=l.TerrainProfiles[world.TerrainIds[i]];foreach(var (key,v) in overrides)if(key.Item2==l.ResourceId)result[key.Item1]=Write(result[key.Item1],key.Item3,v);foreach(var m in modifiers.Where(m=>m.ResourceId==l.ResourceId&&m.StartHour<=at&&(!m.EndHour.HasValue||at<m.EndHour.Value)).OrderBy(m=>m.Priority).ThenBy(m=>m.Id,StringComparer.Ordinal)){var cache=new Dictionary<CellProfile,CellProfile>();void Apply(int i){var p=result[i];if(!cache.TryGetValue(p,out var modified)){double v=Read(p,m.Property);modified=Write(p,m.Property,m.Operation switch{ModifierOperation.Multiply=>v*m.Value,ModifierOperation.Add=>v+m.Value,ModifierOperation.Replace=>m.Value,_=>throw new ArgumentException("Unknown modifier")});ValidateProfile(modified);cache[p]=modified;}result[i]=modified;}if(m.Cells==null){for(int i=0;i<N;i++)Apply(i);}else foreach(int i in m.Cells.Distinct())Apply(i);}foreach(var k in generationDisabled)if(k.Item2==l.ResourceId)result[k.Item1]=result[k.Item1] with{Generation=0};return result;}

}
