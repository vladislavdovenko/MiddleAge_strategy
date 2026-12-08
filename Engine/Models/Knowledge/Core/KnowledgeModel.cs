using Economy.API;
using Knowledge.API;
using World.Contracts;
using System.Text.Json;
namespace Knowledge.Core;
public sealed class KnowledgeModel:IKnowledgeModel,IWorldModule
{
    private List<MarketMessage> messages=[];private Dictionary<(string,string),KnownMarket> known=new();private long sequence;
    public string Id=>"knowledge";public int Version=>1;public IReadOnlyList<string> Dependencies=>[];
    public double? NextHour=>messages.Count==0?null:messages.Min(x=>x.DeliveryHour);
    public void Tick(double hour){foreach(var m in messages.Where(x=>x.DeliveryHour==hour).OrderBy(x=>x.Sequence).ToArray()){Receive(m.RecipientId,m.Report,hour);messages.Remove(m);}}
    public void Send(string recipient,MarketReport report,double deliveryHour){if(recipient==report.SiteId||!double.IsFinite(deliveryHour)||deliveryHour<=report.ObservedHour)throw new ArgumentException("Invalid message delay");messages.Add(new(recipient,StateJson.Copy(report),deliveryHour,++sequence));}
    public void Receive(string recipient,MarketReport report,double receivedHour){if(receivedHour<report.ObservedHour)throw new ArgumentException("Information from future");var key=(recipient,report.SiteId);if(known.TryGetValue(key,out var previous)&&previous.Report.ObservedHour>report.ObservedHour)return;known[key]=new(recipient,StateJson.Copy(report),receivedHour);}
    public KnownMarket[] Known(string observer)=>StateJson.Copy(known.Values.Where(x=>x.ObserverId==observer).OrderBy(x=>x.Report.SiteId,StringComparer.Ordinal).ToArray());public MarketMessage[] Pending()=>StateJson.Copy(messages.OrderBy(x=>x.DeliveryHour).ThenBy(x=>x.Sequence).ToArray());
    public JsonElement Capture()=>StateJson.Pack(new KnowledgeState(Pending(),StateJson.Copy(known.Values.OrderBy(x=>x.ObserverId,StringComparer.Ordinal).ThenBy(x=>x.Report.SiteId,StringComparer.Ordinal).ToArray()),sequence));
    public void Restore(JsonElement state){var s=StateJson.Unpack<KnowledgeState>(state);messages=s.Pending.ToList();known=s.Known.ToDictionary(x=>(x.ObserverId,x.Report.SiteId));sequence=s.Sequence;}
}
