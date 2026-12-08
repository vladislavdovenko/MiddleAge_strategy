namespace Routing.API;
public record RouteEdge(string Id,string A,string B,int[] Cells,double DistanceCells,double Hours,double Fee,double Risk,bool Open=true);
public record RoutePlan(string[] Edges,double Hours,double Fee,double Risk,double DistanceCells);
public interface IRoutingModel { RouteEdge[] Routes(); RouteEdge GetRoute(string id); RoutePlan? FindRoute(string from,string to,double riskWeightHours); void SetRouteOpen(string id,bool open); }
public record RoutingNode(string Id,int Cell);
public record GraphSettings(int Width,int Height,double CellMeters,int Neighbors,double MetersPerHour,double FeePerCell,double RiskPerCell,Dictionary<string,double> MovementCost);
public interface IRouteGraphBuilder { RouteEdge[] Build(GraphSettings settings,string[] map,RoutingNode[] nodes); }
