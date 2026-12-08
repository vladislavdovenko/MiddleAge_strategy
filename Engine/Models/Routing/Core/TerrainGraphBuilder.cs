using Routing.API;
namespace Routing.Core;
public sealed class TerrainGraphBuilder:IRouteGraphBuilder {
    // Dijkstra on traversable terrain; sparse graph joins each site's nearest reachable nodes.
    public RouteEdge[] Build(GraphSettings g,string[] map,RoutingNode[] sites){var edges=new Dictionary<string,RouteEdge>(StringComparer.Ordinal);int w=g.Width,h=g.Height;var dirs=new(int x,int y)[]{(1,0),(-1,0),(0,1),(0,-1)};
        foreach(var s in sites.OrderBy(s=>s.Id,StringComparer.Ordinal)){var distance=Enumerable.Repeat(double.PositiveInfinity,map.Length).ToArray();var previous=Enumerable.Repeat(-1,map.Length).ToArray();distance[s.Cell]=0;var q=new PriorityQueue<int,(double,int)>();q.Enqueue(s.Cell,(0,s.Cell));var targets=sites.Where(x=>x.Id!=s.Id).ToDictionary(x=>x.Cell);int found=0;
            while(q.TryDequeue(out int cell,out var key)&&found<g.Neighbors){if(key.Item1>distance[cell])continue;if(targets.TryGetValue(cell,out var dest)){found++;string a=string.CompareOrdinal(s.Id,dest.Id)<0?s.Id:dest.Id,b=a==s.Id?dest.Id:s.Id,id=a+"~"+b;if(!edges.ContainsKey(id)){var path=new List<int>{cell};for(int cur=cell;cur!=s.Cell;){cur=previous[cur];if(cur<0)throw new InvalidOperationException("Broken path");path.Add(cur);}path.Reverse();if(a!=s.Id)path.Reverse();double len=path.Count-1;edges[id]=new(id,a,b,path.ToArray(),len,Math.Max(1,Math.Ceiling(distance[cell]*g.CellMeters/g.MetersPerHour)),len*g.FeePerCell,1-Math.Exp(-len*g.RiskPerCell));}}
                foreach(var d in dirs){int x=cell%w+d.x,y=cell/w+d.y;if(x<0||x>=w||y<0||y>=h)continue;int v=y*w+x;if(!g.MovementCost.TryGetValue(map[v],out var c)||!g.MovementCost.TryGetValue(map[cell],out var c0))continue;double n=distance[cell]+(c+c0)/2;if(n>=distance[v])continue;distance[v]=n;previous[v]=cell;q.Enqueue(v,(n,v));}}
        }return edges.Values.OrderBy(r=>r.Id,StringComparer.Ordinal).ToArray();}
}
