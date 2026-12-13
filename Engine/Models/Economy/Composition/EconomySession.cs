using Economy.API.Graph;
using Economy.Core.Graph;
using Routing.API;
using Routing.Core;
using World.Contracts;
using World.Simulator;

namespace Economy.Composition;

// Composition is the only boundary that constructs concrete implementations.
public sealed class EconomySession
{
    public IGraphEconomy Economy {get;}
    public WorldSimulator Clock {get;}

    public EconomySession(GraphSetup setup, Watch? watch=null)
    {
        var model=new GraphEconomy(setup,config=>new LabRoutes(config),watch);
        Economy=model;
        Clock=new WorldSimulator([model]);
    }

    public static EconomySession Load(WorldSave save)
    {
        var snapshot=save.Modules.Single(m=>m.Id=="economy.graph");
        if(snapshot.Version==1)
        {
            snapshot=GraphEconomy.UpgradeV1(snapshot);
            save=save with { Modules=save.Modules.Select(m=>m.Id==snapshot.Id?snapshot:m).ToArray() };
        }
        var state=StateJson.Unpack<GraphState>(snapshot.State);
        if(state.Hour!=save.Hour)throw new InvalidDataException("Різний час лабораторії й економіки.");
        var session=new EconomySession(state.Setup);
        session.Clock.Restore(save);
        return session;
    }
}

internal sealed class LabRoutes : IRouteMap
{
    readonly IRoutingModel routing;
    readonly Dictionary<(string,string),Route?> cache=[];
    readonly Dictionary<string, Road> roads;

    public LabRoutes(GraphSetup setup)
    {
        var index=setup.Scenario.Sites.Select((s,i)=>(s.Id,i)).ToDictionary(x=>x.Id,x=>x.i);
        var speed=setup.Catalog.Rules.SpeedKmH;
        roads=setup.Scenario.Roads.Select((r,i)=>(Id:i.ToString("D8"),Road:r)).ToDictionary(x=>x.Id,x=>x.Road);
        routing=new RoutingModel(roads.Select(pair=>{
            var (id,road)=pair;
            var hours=road.Km*road.Difficulty/speed;
            return new RouteEdge(id,road.A,road.B,[index[road.A],index[road.B]],(double)road.Km,
                Math.Max(1,(double)hours),0,0,road.Open);
        }));
    }

    public Route? Between(string from,string to)
    {
        if(cache.TryGetValue((from,to),out var cached))return cached;
        var path=routing.FindRoute(from,to,0);
        if(path==null)return cache[(from,to)]=null;
        var stops=new List<string>{from};
        foreach(string id in path.Edges)
        {
            var road=roads[id];
            stops.Add(stops[^1]==road.A?road.B:road.A);
        }
        return cache[(from,to)]=new Route([..stops],(decimal)path.DistanceCells,checked((int)Math.Ceiling(path.Hours)));
    }
}
