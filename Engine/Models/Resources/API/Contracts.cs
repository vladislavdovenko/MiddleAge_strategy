namespace Resources.API;

// Time is expressed in model hours, amounts in the units declared by each resource.
public enum DiffusionModel { A, B, C, Blend, Custom }
public enum GenerationModel { Constant, Saturating }
public enum Property { Capacity, Permeability, Generation, Flat, Decay, East, West, North, South, Minimum }
public enum Mechanic { Diffusion, Generation, Retention, Absorption, Spoilage, Directional, Diagonals, PreventCornerCut, Consumption, Production, Storage, Transfers }
public enum ModifierOperation { Multiply, Add, Replace }
public record TerrainType(string Id, string Name, string Color);
public record ResourceType(string Id, string Name, string Unit, string Color);
public record GenerationDependency(string ResourceId,double Minimum,double Optimal,double Floor=0);
public record StorageChannel(string ObjectId,string ResourceId,bool Intake,bool Release,double IntakeRate,double ReleaseRate,double? IntakeRemaining=null,double? ReleaseRemaining=null);
public record CellProfile(double Capacity=100, double Permeability=1, double Generation=0, double Flat=0,
    double Decay=0, double East=1, double West=1, double North=1, double South=1, double Minimum=0, double Initial=0, GenerationDependency[]? Dependencies=null, GenerationModel? GenerationOverride=null);
public record Physics(bool Diffusion=true, bool Generate=true, bool Retention=true, bool Absorption=true,
    bool Spoilage=true, bool Directional=true, bool Diagonals=true, bool PreventCornerCut=true,
    bool Consumption=true, bool Production=true, DiffusionModel Model=DiffusionModel.Blend,
    GenerationModel GenerationModel=global::Resources.API.GenerationModel.Constant, double Mobility=.12, double Alpha=1, double Beta=.7,
    string? Formula=null, bool Storage=true, bool Transfers=true);
public record LayerDefinition(string ResourceId, Physics Physics, Dictionary<string,CellProfile> TerrainProfiles);
public record WorldDefinition(int Width, int Height, double CellMeters, double StartHour, double StepHours,
    string[] TerrainIds, TerrainType[] Terrains, ResourceType[] Resources, LayerDefinition[] Layers,
    Dictionary<string,double[]>? InitialStocks=null);
public record CellResource(int Cell,string ResourceId);
public record CellOverride(int Cell, string ResourceId, Property Property, double Value);
// Cell=null targets the entire map; a region is represented by explicit cell IDs.
public record Modifier(string Id, string ResourceId, int[]? Cells, Property Property, ModifierOperation Operation,
    double Value, double StartHour, double? EndHour, int Priority=0);
public record Quantity(string ResourceId, double Amount);
// Rates per model hour, continuous proportional recipes. A source has no inputs, sink no outputs.
public record StoragePort(string ResourceId, double Capacity, double IntakePerHour=0, double ReleasePerHour=0);
public record ObjectDefinition(string Id, string Name, Quantity[] Inputs, Quantity[] Outputs, StoragePort[]? Storage=null);
public record StoredStock(string ObjectId,string ResourceId,double Amount);
public record TransferRule(string Id,int From,int To,string ResourceId,double RatePerHour,bool Enabled=true);
public record ObjectState(string Id, string TypeId, int Cell, bool Enabled=true, double Efficiency=1);
public record EdgeOverride(int From, int To, string ResourceId, double Multiplier);
public record InfluenceGroup(string Id, double Capacity, string[] ResourceIds);
public record ResourceBalance(double Initial, double ExternalIn=0, double ExternalOut=0, double Generated=0,
    double Consumed=0, double Lost=0, double Displaced=0);
public record ResourceEvent(long Sequence, double Hour, string Kind, string ResourceId, int? Cell, double Amount, string Reason);
public record FlowSample(int From,int To,double Amount);
public record AdvanceReport(double Hour,ResourceEvent[] CriticalEvents);
public record CellState(int Cell, string TerrainId, string ResourceId, double Stock, CellProfile Base, CellProfile Effective, Physics Physics, double CurrentGenerationRate);
public record LayerSummary(string ResourceId, double Stock, ResourceBalance Balance, double Residual, double IsolatedStock=0);
public record Snapshot(WorldDefinition Definition, double Hour, double NextStepHour, Dictionary<string,double[]> Stocks,
    Dictionary<string,ResourceBalance> Balances, CellOverride[] Overrides, Modifier[] Modifiers, ObjectDefinition[] ObjectTypes,
    ObjectState[] Objects, EdgeOverride[] Edges, InfluenceGroup[] InfluenceGroups, ResourceEvent[] Events, long Sequence,
    Dictionary<string,double>? EventThresholds=null, StoredStock[]? Storage=null, TransferRule[]? Transfers=null, CellResource[]? DisabledGeneration=null, StorageChannel[]? Channels=null, Dictionary<string,double[]>? GeneratedByCell=null);

public interface IResourceModel
{
    event Action<ResourceEvent>? CriticalEvent;
    double Hour {get;}
    double NextUpdateHour {get;}
    int Width {get;}
    int Height {get;}
    double StepHours {get;}
    TerrainType[] GetTerrains();
    ResourceType[] GetResources();
    string[] GetTerrainIds();
    LayerDefinition[] GetProfiles();
    ObjectDefinition[] GetObjectTypes();
    ObjectState[] GetObjects();
    Modifier[] GetModifiers();
    InfluenceGroup[] GetInfluenceGroups();
    CellState GetCell(int cell, string resourceId);
    double[] GetStocks(string resourceId);
    FlowSample[] GetLastFlows(string resourceId,int maximum=2000);
    LayerSummary GetSummary(string resourceId);
    ResourceEvent[] ReadEvents(long afterSequence);
    void AdvanceTo(double hour);
    AdvanceReport AdvanceUntilCriticalOr(double hour);
    void AddResource(int cell,string resourceId,double amount,string reason);
    void SetResourceStock(int cell,string resourceId,double amount,string reason);
    void RemoveResource(int cell,string resourceId,double amount,string reason);
    void TransferResource(int from,int to,string resourceId,double amount,string reason);
    void SetCellType(int cell,string terrainId);
    void SetCellProperty(int cell,string resourceId,Property property,double value);
    void ClearCellProperty(int cell,string resourceId,Property property);
    void AddModifier(Modifier modifier);
    void RemoveModifier(string id);
    void SetPhysics(string resourceId,Physics physics);
    void SetMechanicEnabled(Mechanic mechanic,bool enabled,string? resourceId=null);
    void ApplyProfiles(LayerDefinition[] profiles);
    void RegisterObjectType(ObjectDefinition definition);
    void ApplyObjectTypes(ObjectDefinition[] definitions);
    void CreateObject(ObjectState state);
    void SetObjectEnabled(string id,bool enabled);
    void SetObjectEfficiency(string id,double efficiency);
    void RemoveObject(string id);
    void SetEdge(EdgeOverride edge);
    void SetGenerationEnabled(int cell,string resourceId,bool enabled);
    double GetGenerated(int cell,string resourceId);
    void SetStorageChannel(StorageChannel channel);
    StorageChannel GetStorageChannel(string objectId,string resourceId);
    double GetStored(string objectId,string resourceId);
    double GetStorageCapacity(string objectId,string resourceId);
    // Explicit isolated-stock operations; no intermediate addition to the diffusive field.
    void DepositStored(string objectId,string resourceId,double amount,string reason);
    void WithdrawStored(string objectId,string resourceId,double amount,string reason);
    void TransferStored(string fromObjectId,string toObjectId,string resourceId,double amount,string reason);
    void CollectIntoStore(int fromCell,string objectId,string resourceId,double amount,string reason);
    void ReleaseStoredToCell(string objectId,int toCell,string resourceId,double amount,string reason);
    void StoreResource(string objectId,string resourceId,double amount);
    void ReleaseResource(string objectId,string resourceId,double amount);
    void SetTransfer(TransferRule rule);
    void RemoveTransfer(string id);
    void AddInfluenceGroup(InfluenceGroup group);
    void RemoveInfluenceGroup(string id);
    void SetLowStockEvent(string resourceId,double? threshold);
    Snapshot CaptureState();
    IResourceModel Fork();
}

public interface IResourceModelFactory
{
    IResourceModel Create(WorldDefinition definition);
    IResourceModel Restore(Snapshot state);
}
