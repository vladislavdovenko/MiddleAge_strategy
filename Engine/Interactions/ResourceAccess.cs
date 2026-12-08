using Resources.API;
namespace World.Interactions;
internal static class ResourceAccess
{
    public static double Stock(this IResourceModel r,int cell,string resource)=>r.GetCell(cell,resource).Stock;
    public static double Room(this IResourceModel r,string store,string resource)=>Math.Max(0,r.GetStorageCapacity(store,resource)-r.GetStored(store,resource));
    public static double TakeField(this IResourceModel r,int cell,string resource,double desired,string reason){double q=Math.Min(Math.Max(0,desired),r.Stock(cell,resource));if(q>0)r.RemoveResource(cell,resource,q,reason);return q;}
    public static double TakeStore(this IResourceModel r,string store,string resource,double desired,string reason){double q=Math.Min(Math.Max(0,desired),r.GetStored(store,resource));if(q>0)r.WithdrawStored(store,resource,q,reason);return q;}
    public static double Collect(this IResourceModel r,int cell,string store,string resource,double desired,string reason){double q=Math.Min(Math.Max(0,desired),Math.Min(r.Stock(cell,resource),r.Room(store,resource)));if(q>0)r.CollectIntoStore(cell,store,resource,q,reason);return q;}
    public static double Move(this IResourceModel r,string from,string to,string resource,double desired,string reason){double q=Math.Min(Math.Max(0,desired),Math.Min(r.GetStored(from,resource),r.Room(to,resource)));if(q>0)r.TransferStored(from,to,resource,q,reason);return q;}
}
