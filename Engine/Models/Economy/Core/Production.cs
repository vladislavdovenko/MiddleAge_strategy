using Economy.API;
namespace Economy.Core;
internal static class Production {
 public static ProductionPlan Plan(int population,double nutrition,Dictionary<string,double> inputs,Dictionary<string,double> outputs,Dictionary<string,double> stocks,Dictionary<string,double> room){double scale=population*Math.Clamp(nutrition,0,1)/24d;foreach(var x in inputs.Where(x=>x.Value>0))scale=Math.Min(scale,stocks.GetValueOrDefault(x.Key)/x.Value);foreach(var x in outputs.Where(x=>x.Value>0))scale=Math.Min(scale,room.GetValueOrDefault(x.Key)/x.Value);scale=Math.Max(0,scale);return new(inputs.Select(x=>new ProductionAmount(x.Key,x.Value*scale)).ToArray(),outputs.Select(x=>new ProductionAmount(x.Key,x.Value*scale)).ToArray());}
}
