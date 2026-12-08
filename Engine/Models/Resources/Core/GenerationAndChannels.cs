using Resources.API;
namespace Resources.Core;
internal sealed partial class ResourceModel
{
    private double GenerationRate(LayerDefinition l,CellProfile p,int cell){
        if(!l.Physics.Generate)return 0;
        double rate=p.Generation*((p.GenerationOverride??l.Physics.GenerationModel)==GenerationModel.Saturating?Math.Max(0,1-stocks[l.ResourceId][cell]/p.Capacity):1);
        foreach(var d in p.Dependencies??[]){double stock=stocks[d.ResourceId][cell];if(stock<d.Minimum)return 0;rate*=d.Floor+(1-d.Floor)*Math.Min(1,stock/d.Optimal);}
        return rate;
    }
    public double GetGenerated(int cell,string resourceId){Cell(cell);return generatedByCell[resourceId][cell];}
    public StorageChannel GetStorageChannel(string objectId,string resourceId){var p=Port(objectId,resourceId);return channels.GetValueOrDefault((objectId,resourceId))??new(objectId,resourceId,p.IntakePerHour>0,p.ReleasePerHour>0,p.IntakePerHour,p.ReleasePerHour);}
    public void SetStorageChannel(StorageChannel channel){EnsureWritable();_=Port(channel.ObjectId,channel.ResourceId);Nonneg(channel.IntakeRate,"Intake rate");Nonneg(channel.ReleaseRate,"Release rate");if(channel.IntakeRemaining is double a)Nonneg(a,"Intake quota");if(channel.ReleaseRemaining is double b)Nonneg(b,"Release quota");channels[(channel.ObjectId,channel.ResourceId)]=channel with{Intake=channel.Intake&&channel.IntakeRemaining!=0,Release=channel.Release&&channel.ReleaseRemaining!=0};}
}
