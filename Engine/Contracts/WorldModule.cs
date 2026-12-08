using System.Text.Json;
namespace World.Contracts;
public interface IWorldModule
{
    string Id {get;}
    int Version {get;}
    IReadOnlyList<string> Dependencies {get;}
    double? NextHour {get;}
    void Tick(double hour);
    JsonElement Capture();
    void Restore(JsonElement state);
}
public record ModuleSave(string Id,int Version,JsonElement State);
public record WorldSave(int Schema,double Hour,ModuleSave[] Modules);
public static class StateJson
{
    public static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=false,Converters={new System.Text.Json.Serialization.JsonStringEnumConverter()}};
    public static JsonElement Pack<T>(T value)=>JsonSerializer.SerializeToElement(value,Options);
    public static T Unpack<T>(JsonElement value){var result=value.Deserialize<T>(Options);if(result is null)throw new InvalidDataException("Empty state");return result;}
    public static T Copy<T>(T value)=>Unpack<T>(Pack(value));
}
