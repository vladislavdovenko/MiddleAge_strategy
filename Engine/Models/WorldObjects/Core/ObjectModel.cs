using WorldObjects.API;
using World.Contracts;
using System.Text.Json;
namespace WorldObjects.Core;
public sealed class ObjectModel:IObjectModel,IWorldModule
{
    private Dictionary<string,Site> sites;private Dictionary<string,SiteDefinition> definitions;
    private Dictionary<string,Demography> demographics=new();
    private Dictionary<int,Field> fields=new();private Dictionary<int,Development> pending=new();
    public ObjectModel(IEnumerable<Site> initial,IEnumerable<SiteDefinition> definitions){this.definitions=StateJson.Copy(definitions.ToArray()).ToDictionary(d=>d.Id,StringComparer.Ordinal);sites=initial.ToDictionary(x=>x.Id,StringComparer.Ordinal);if(sites.Values.Any(s=>s.Population<0||s.CaravanSlots<0||s.StorageCapacity<=0)||sites.Values.Select(s=>s.Cell).Distinct().Count()!=sites.Count)throw new ArgumentException("Invalid sites");foreach(var site in sites.Values)Definition(site.Id);}
    public string Id=>"objects";public int Version=>3;public IReadOnlyList<string> Dependencies=>[];public double? NextHour=>null;public void Tick(double hour)=>throw new InvalidOperationException();
    public SiteDefinition Definition(string siteId){var site=Get(siteId);return StateJson.Copy(definitions[site.DefinitionId??site.Kind.ToString().ToLowerInvariant()]);}
    public Site[] Sites()=>sites.Values.OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();public Site Get(string id)=>sites[id];
    public Field[] Fields()=>fields.Values.OrderBy(f=>f.Cell).ToArray();public Development[] Pending()=>pending.Values.OrderBy(f=>f.Cell).ToArray();
    public Demography GetDemography(string id)=>demographics.GetValueOrDefault(id)??new(id);public Demography[] Demographics()=>demographics.Values.OrderBy(x=>x.SiteId,StringComparer.Ordinal).ToArray();
    public void RecordNutrition(string id,double need,double fed){Get(id);if(!double.IsFinite(need)||!double.IsFinite(fed)||need<0||fed<0)throw new ArgumentException("Invalid nutrition");var d=GetDemography(id);demographics[id]=d with{Need=d.Need+need,Fed=d.Fed+fed};}
    public PopulationChange ReviewPopulation(string id,DemographicPolicy policy){var r=global::WorldObjects.Core.Demographics.Review(Get(id).Population,GetDemography(id),policy);SetPopulation(id,r.Population);demographics[id]=r.State;return r.Change;}
    public int DesiredFields(Site site,LandPolicy p)=>LandDevelopment.Desired(site,p);public int FamilyPeople(Site site,int index,LandPolicy p)=>LandDevelopment.People(site,index,p);public double DevelopmentDuration(double distance,LandPolicy p)=>LandDevelopment.Duration(distance,p);
    public LandCandidate[] LandCandidates(int w,int h,string[] terrain,LandPolicy p,Site[] villages)=>LandDevelopment.Candidates(w,h,terrain,p,villages,fields.Keys.Concat(pending.Keys).Concat(sites.Values.Select(s=>s.Cell)).ToHashSet());
    public void SetPopulation(string id,int n){if(n<0)throw new ArgumentOutOfRangeException(nameof(n));sites[id]=sites[id] with{Population=n};}
    public bool TryStartDevelopment(Development d){if(!Definition(d.VillageId).DevelopsLand||fields.ContainsKey(d.Cell)||pending.ContainsKey(d.Cell)||sites.Values.Any(s=>s.Cell==d.Cell)||d.DueHour<=d.StartedHour||d.FoodCost<0)return false;pending.Add(d.Cell,d);return true;}
    public void CompleteDevelopment(int cell,double hour){var d=pending[cell];if(hour<d.DueHour)throw new InvalidOperationException("Development not due");fields.Add(cell,new(cell,d.VillageId,hour));pending.Remove(cell);}
    public void CancelDevelopment(int cell)=>pending.Remove(cell);
    public void AbandonField(int cell)=>fields.Remove(cell);
    public JsonElement Capture()=>StateJson.Pack(new ObjectStateData(Sites(),Fields(),Pending(),Demographics(),definitions.Values.OrderBy(d=>d.Id,StringComparer.Ordinal).ToArray()));
    public void Restore(JsonElement state){var s=StateJson.Unpack<ObjectStateData>(state);definitions=s.Definitions.ToDictionary(d=>d.Id,StringComparer.Ordinal);demographics=s.Demography.ToDictionary(x=>x.SiteId,StringComparer.Ordinal);sites=s.Sites.ToDictionary(x=>x.Id,StringComparer.Ordinal);fields=s.Fields.ToDictionary(x=>x.Cell);pending=s.Pending.ToDictionary(x=>x.Cell);if(fields.Keys.Intersect(pending.Keys).Any()||fields.Values.Any(f=>!Definition(f.VillageId).DevelopsLand)||pending.Values.Any(f=>!Definition(f.VillageId).DevelopsLand))throw new InvalidDataException("Invalid land state");}
}
