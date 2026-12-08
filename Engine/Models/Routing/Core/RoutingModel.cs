using Routing.API;
using World.Contracts;
using System.Text.Json;
namespace Routing.Core;
public sealed class RoutingModel:IRoutingModel,IWorldModule {
 private Dictionary<string,RouteEdge> routes;
 public RoutingModel(IEnumerable<RouteEdge> edges){routes=Validate(edges);}
 private static Dictionary<string,RouteEdge> Validate(IEnumerable<RouteEdge> edges){var r=StateJson.Copy(edges.ToArray()).ToDictionary(x=>x.Id,StringComparer.Ordinal);if(r.Values.Any(x=>x.A==x.B||x.Cells.Length<2||!double.IsFinite(x.Hours)||x.Hours<1||!double.IsFinite(x.Risk)||x.Risk<0||x.Risk>1||!double.IsFinite(x.Fee)||x.Fee<0))throw new ArgumentException("Invalid routes");return r;}
 public string Id=>"routing";public int Version=>1;public IReadOnlyList<string> Dependencies=>[];public double? NextHour=>null;public void Tick(double hour)=>throw new InvalidOperationException();
 public JsonElement Capture()=>StateJson.Pack(Routes());public void Restore(JsonElement state)=>routes=Validate(StateJson.Unpack<RouteEdge[]>(state));
    public RouteEdge[] Routes()=>StateJson.Copy(routes.Values.OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray());public RouteEdge GetRoute(string id)=>StateJson.Copy(routes[id]);public void SetRouteOpen(string id,bool open)=>routes[id]=routes[id] with{Open=open};
    public RoutePlan? FindRoute(string from,string to,double riskWeightHours){if(from==to)return new([],0,0,0,0);var dist=new Dictionary<string,double>{{from,0}};var prev=new Dictionary<string,(string Node,string Edge)>();var q=new PriorityQueue<string,(double Cost,string Node)>();q.Enqueue(from,(0,from));
        while(q.TryDequeue(out string? node,out var pr)){if(pr.Cost>dist[node])continue;if(node==to)break;foreach(var r in routes.Values.Where(r=>r.Open&&(r.A==node||r.B==node)).OrderBy(r=>r.Id,StringComparer.Ordinal)){string other=r.A==node?r.B:r.A;double cost=pr.Cost+r.Hours+riskWeightHours*r.Risk;if(cost>=dist.GetValueOrDefault(other,double.PositiveInfinity))continue;dist[other]=cost;prev[other]=(node,r.Id);q.Enqueue(other,(cost,other));}}
        if(!prev.ContainsKey(to))return null;var path=new List<string>();for(string node=to;node!=from;){var p=prev[node];path.Add(p.Edge);node=p.Node;}path.Reverse();var selected=path.Select(x=>routes[x]).ToArray();return new(path.ToArray(),selected.Sum(x=>x.Hours),selected.Sum(x=>x.Fee),1-selected.Aggregate(1d,(v,r)=>v*(1-r.Risk)),selected.Sum(x=>x.DistanceCells));}
}
