using Resources.API;
using World.Contracts;
using System.Text.Json;
namespace World.Builder;
public sealed class ResourceModule(IResourceModelFactory factory,IResourceModel model):IWorldModule
{
    public IResourceModel Model {get;private set;}=model;
    public string Id=>"resources";public int Version=>2;public IReadOnlyList<string> Dependencies=>[];
    public double? NextHour=>Model.NextUpdateHour;
    public void Tick(double hour)=>Model.AdvanceTo(hour);
    public JsonElement Capture()=>StateJson.Pack(Model.CaptureState());
    public void Restore(JsonElement state)=>Model=factory.Restore(StateJson.Unpack<Snapshot>(state));
}
