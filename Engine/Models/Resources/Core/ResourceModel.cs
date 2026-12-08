using Resources.API;
using System.Text.Json;
namespace Resources.Core;

// Single-threaded owner of state; public values are defensive copies.
internal sealed partial class ResourceModel : IResourceModel
{
    const double Eps=1e-12;
    const double MaxScalar=1e12;
    private bool publishing;
    public event Action<ResourceEvent>? CriticalEvent;
    private void EnsureWritable()=>Require(!publishing,"Critical event listeners may query and enqueue commands, not mutate the model");
    private WorldDefinition world;
    private readonly Dictionary<string,(double[] Values,int Slots)> lastFlows=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double[]> stocks=new(StringComparer.Ordinal);
    private readonly Dictionary<string,ResourceBalance> balances=new(StringComparer.Ordinal);
    private readonly Dictionary<(int,string,Property),double> overrides=new();
    private readonly List<Modifier> modifiers=[];
    private readonly Dictionary<string,ObjectDefinition> types=new(StringComparer.Ordinal);
    private readonly Dictionary<string,ObjectState> objects=new(StringComparer.Ordinal);
    private readonly Dictionary<(int,int,string),double> edges=new();
    private readonly List<InfluenceGroup> groups=[];
    private readonly Dictionary<(string,string),double> storage=new();
    private readonly Dictionary<(string,string),StorageChannel> channels=new();
    private readonly Dictionary<string,double[]> generatedByCell=new();
    private readonly Dictionary<string,TransferRule> transfers=new(StringComparer.Ordinal);
    private readonly HashSet<(int,string)> generationDisabled=new();
    private readonly List<ResourceEvent> events=[];
    private readonly Dictionary<string,double> thresholds=new(StringComparer.Ordinal);
    private long sequence;
    private double next;
    public double Hour {get;private set;}
    public double NextUpdateHour=>modifiers.SelectMany(m=>new[]{m.StartHour,m.EndHour??double.PositiveInfinity}).Where(t=>t>Hour).Append(next).Min();
    public int Width=>world.Width;
    public int Height=>world.Height;
    public double StepHours=>world.StepHours;
    public TerrainType[] GetTerrains()=>world.Terrains.ToArray();
    public ResourceType[] GetResources()=>world.Resources.ToArray();
    public string[] GetTerrainIds()=>world.TerrainIds.ToArray();
    public LayerDefinition[] GetProfiles()=>Copy(world.Layers);
    public ObjectDefinition[] GetObjectTypes()=>Copy(types.Values.ToArray());
    public ObjectState[] GetObjects()=>objects.Values.ToArray();
    public Modifier[] GetModifiers()=>Copy(modifiers.ToArray());
    public InfluenceGroup[] GetInfluenceGroups()=>Copy(groups.ToArray());
    private int N=>world.TerrainIds.Length;
    private static T Copy<T>(T x)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(x))!;
    private static void Require(bool ok,string message){if(!ok)throw new ArgumentException(message);}
    private static void Nonneg(double x,string name)=>Require(double.IsFinite(x)&&x>=0&&x<=MaxScalar,name+" must be in [0, 1e12]");
    private static void Positive(double x,string name){Nonneg(x,name);Require(x>=1e-9,name+" must be >= 1e-9");}
    private void Cell(int i)=>Require(i>=0&&i<N,"Unknown cell");
    private LayerDefinition Layer(string id)=>world.Layers.FirstOrDefault(x=>x.ResourceId==id)??throw new ArgumentException("Unknown resource: "+id);
    private static void ValidatePhysics(Physics p){Nonneg(p.Mobility,"Mobility");Positive(p.Alpha,"Alpha");Require(p.Alpha<=100,"Alpha > 100");Require(double.IsFinite(p.Beta)&&p.Beta>=0&&p.Beta<=1,"Beta out of range");Require(Enum.IsDefined(p.Model)&&Enum.IsDefined(p.GenerationModel),"Unknown model");if(p.Model==DiffusionModel.Custom)_=new Formula(p.Formula??"");}
    private static void ValidateProfile(CellProfile p){Require(p.GenerationOverride==null||Enum.IsDefined(p.GenerationOverride.Value),"Invalid generation override");foreach(var d in p.Dependencies??[]){Nonneg(d.Minimum,"Dependency minimum");Positive(d.Optimal,"Dependency optimum");Require(d.Minimum<=d.Optimal&&double.IsFinite(d.Floor)&&d.Floor>=0&&d.Floor<=1,"Invalid dependency");}Positive(p.Capacity,"Capacity");foreach(var x in new[]{p.Permeability,p.Generation,p.Flat,p.Decay,p.East,p.West,p.North,p.South,p.Minimum,p.Initial})Nonneg(x,"Profile value");}
    private static bool Unique(IEnumerable<string> x)=>x.All(s=>!string.IsNullOrWhiteSpace(s))&&x.Distinct(StringComparer.Ordinal).Count()==x.Count();
    private void ValidateLayers(LayerDefinition[] ls){Require(Unique(ls.Select(x=>x.ResourceId)),"Duplicate layer");Require(ls.Select(x=>x.ResourceId).ToHashSet().SetEquals(world.Resources.Select(x=>x.Id)),"Resource/layer mismatch");foreach(var l in ls){ValidatePhysics(l.Physics);Require(l.TerrainProfiles.Keys.ToHashSet().SetEquals(world.Terrains.Select(x=>x.Id)),"Missing/unknown terrain profile: "+l.ResourceId);foreach(var p in l.TerrainProfiles.Values){ValidateProfile(p);Require(Unique((p.Dependencies??[]).Select(d=>d.ResourceId))&&(p.Dependencies??[]).All(d=>world.Resources.Any(r=>r.Id==d.ResourceId)),"Unknown dependency resource");}}}
    public ResourceModel(WorldDefinition definition){world=Copy(definition);Require(world.Width>0&&world.Height>0&&checked(world.Width*world.Height)==N,"Map size mismatch");Positive(world.CellMeters,"Cell size");Positive(world.StepHours,"Step");Nonneg(world.StartHour,"Start");Require(Unique(world.Terrains.Select(x=>x.Id))&&Unique(world.Resources.Select(x=>x.Id)),"Duplicate IDs");Require(Unique(world.Terrains.Select(x=>x.Color.ToUpperInvariant()))&&world.Terrains.All(x=>System.Text.RegularExpressions.Regex.IsMatch(x.Color,"^#[0-9a-fA-F]{6}$")),"Invalid/duplicate terrain color");Require(world.Resources.All(r=>!string.IsNullOrWhiteSpace(r.Unit)&&System.Text.RegularExpressions.Regex.IsMatch(r.Color,"^#[0-9a-fA-F]{6}$")),"Invalid resource unit/color");Require(world.Terrains.Length>0&&world.Resources.Length>0&&world.TerrainIds.All(x=>world.Terrains.Any(t=>t.Id==x)),"Unknown or empty terrain/resource catalogue");ValidateLayers(world.Layers);Hour=world.StartHour;next=Hour+world.StepHours;Require(next>Hour&&double.IsFinite(next),"Invalid step horizon");foreach(var l in world.Layers){var a=world.InitialStocks?.GetValueOrDefault(l.ResourceId)?.ToArray()??world.TerrainIds.Select(t=>l.TerrainProfiles[t].Initial).ToArray();Require(a.Length==N,"Stock size");foreach(var v in a)Nonneg(v,"Stock");stocks.Add(l.ResourceId,a);generatedByCell.Add(l.ResourceId,new double[N]);balances.Add(l.ResourceId,new(a.Sum()));}}
    private static double Read(CellProfile p,Property k)=>k switch {Property.Capacity=>p.Capacity,Property.Permeability=>p.Permeability,Property.Generation=>p.Generation,Property.Flat=>p.Flat,Property.Decay=>p.Decay,Property.East=>p.East,Property.West=>p.West,Property.North=>p.North,Property.South=>p.South,Property.Minimum=>p.Minimum,_=>throw new ArgumentException("Unknown property")};
    private static CellProfile Write(CellProfile p,Property k,double v)=>k switch {Property.Capacity=>p with{Capacity=v},Property.Permeability=>p with{Permeability=v},Property.Generation=>p with{Generation=v},Property.Flat=>p with{Flat=v},Property.Decay=>p with{Decay=v},Property.East=>p with{East=v},Property.West=>p with{West=v},Property.North=>p with{North=v},Property.South=>p with{South=v},Property.Minimum=>p with{Minimum=v},_=>throw new ArgumentException("Unknown property")};
    private static readonly Property[] Properties=Enum.GetValues<Property>();
    private CellProfile Effective(int cell,LayerDefinition l,double at){var p=l.TerrainProfiles[world.TerrainIds[cell]];foreach(var k in Properties)if(overrides.TryGetValue((cell,l.ResourceId,k),out var v))p=Write(p,k,v);foreach(var m in modifiers.Where(m=>m.ResourceId==l.ResourceId&&m.StartHour<=at&&(!m.EndHour.HasValue||at<m.EndHour.Value)&&(m.Cells==null||Array.IndexOf(m.Cells,cell)>=0)).OrderBy(m=>m.Priority).ThenBy(m=>m.Id,StringComparer.Ordinal)){double v=Read(p,m.Property);p=Write(p,m.Property,m.Operation switch{ModifierOperation.Multiply=>v*m.Value,ModifierOperation.Add=>v+m.Value,ModifierOperation.Replace=>m.Value,_=>throw new ArgumentException("Unknown modifier")});}if(generationDisabled.Contains((cell,l.ResourceId)))p=p with{Generation=0};ValidateProfile(p);return p;}
    public CellState GetCell(int cell,string id){Cell(cell);var l=Layer(id);var p=Effective(cell,l,Hour);double stock=stocks[id][cell];double rate=GenerationRate(l,p,cell);var bp=l.TerrainProfiles[world.TerrainIds[cell]];return new(cell,world.TerrainIds[cell],id,stock,bp.Dependencies==null?bp:bp with{Dependencies=bp.Dependencies.ToArray()},p.Dependencies==null?p:p with{Dependencies=p.Dependencies.ToArray()},l.Physics,rate);}
    public double[] GetStocks(string id)=>stocks[id].ToArray();
    public FlowSample[] GetLastFlows(string id,int maximum=2000){Layer(id);if(maximum<=0||!lastFlows.TryGetValue(id,out var frame))return [];double largest=frame.Values.Select(Math.Abs).DefaultIfEmpty(0).Max();if(largest<=Eps)return [];double threshold=Math.Max(Eps,largest*.035);var result=new List<FlowSample>();for(int i=0;i<N;i++)for(int d=0;d<frame.Slots;d++){double q=frame.Values[i*frame.Slots+d];if(Math.Abs(q)<threshold)continue;var(dx,dy)=Dirs[d];int j=i+dy*Width+dx;result.Add(q>0?new(i,j,q):new(j,i,-q));if(result.Count>=maximum)return result.ToArray();}return result.ToArray();}
    public LayerSummary GetSummary(string id){double sum=stocks[id].Sum(), isolated=storage.Where(x=>x.Key.Item2==id).Sum(x=>x.Value);var b=balances[id];return new(id,sum,b,b.Initial+b.ExternalIn-b.ExternalOut+b.Generated-b.Consumed-b.Lost-b.Displaced-sum-isolated,isolated);}
    public ResourceEvent[] ReadEvents(long afterSequence)=>events.Where(x=>x.Sequence>afterSequence).ToArray();
    private void Log(string kind,string r,int? cell,double q,string reason)=>events.Add(new(++sequence,Hour,kind,r,cell,q,reason));
    private ResourceEvent[] CriticalSince(long after){var found=new List<ResourceEvent>();for(int i=events.Count-1;i>=0&&events[i].Sequence>after;i--)if(events[i].Kind=="LowStock")found.Add(events[i]);found.Reverse();return found.ToArray();}
    private void PublishCritical(ResourceEvent[] batch){if(batch.Length==0||CriticalEvent==null)return;publishing=true;try{foreach(var e in batch)foreach(Action<ResourceEvent> receiver in CriticalEvent.GetInvocationList()){try{receiver(e);}catch(Exception ex){Log("EventDeliveryFailed",e.ResourceId,e.Cell,0,$"{e.Sequence}: {ex.Message}");}}}finally{publishing=false;}}
    private void Crossing(string id,int cell,double old,double value){if(thresholds.TryGetValue(id,out double t)&&old>t&&value<=t)Log("LowStock",id,cell,value,"Threshold crossed");}
    public void AdvanceTo(double hour){AdvanceInternal(hour,false);}
    public AdvanceReport AdvanceUntilCriticalOr(double hour)=>AdvanceInternal(hour,true);
    private AdvanceReport AdvanceInternal(double hour,bool stopAtCritical){EnsureWritable();Require(double.IsFinite(hour)&&hour>=Hour&&hour<=MaxScalar,"Invalid time target");long origin=sequence;while(Hour<hour){double end=Math.Min(NextUpdateHour,hour);Require(end>Hour,"Time resolution exceeded");bool due=end>=next;double newNext=due?next+world.StepHours:next;Require(double.IsFinite(newNext)&&newNext>end,"Time resolution exceeded");long before=sequence;Step(end);next=newNext;var batch=CriticalSince(before);PublishCritical(batch);if(stopAtCritical&&batch.Length>0)break;}return new(Hour,CriticalSince(origin));}

}

public sealed class ResourceModelFactory : IResourceModelFactory
{
    public IResourceModel Create(WorldDefinition definition)=>new ResourceModel(definition);
    public IResourceModel Restore(Snapshot state)=>ResourceModel.Restore(state);
}
