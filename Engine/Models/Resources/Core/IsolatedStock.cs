using Resources.API;
namespace Resources.Core;
internal sealed partial class ResourceModel
{
    public double GetStorageCapacity(string objectId,string resourceId)=>Port(objectId,resourceId).Capacity;
    private void CheckRoom(string objectId,string id,double amount){Nonneg(amount,"Amount");Require(storage[(objectId,id)]+amount<=Port(objectId,id).Capacity,"Storage capacity exceeded");}
    private void CheckStock(string objectId,string id,double amount){Nonneg(amount,"Amount");Require(amount<=storage[(objectId,id)],"Insufficient isolated stock");}
    private void MaterialOnly(string id){Layer(id);Require(groups.All(g=>!g.ResourceIds.Contains(id)),"Isolated operations require a material resource");}
    public void DepositStored(string objectId,string id,double amount,string reason){EnsureWritable();MaterialOnly(id);CheckRoom(objectId,id,amount);storage[(objectId,id)]+=amount;balances[id]=balances[id] with{ExternalIn=balances[id].ExternalIn+amount};Log("StoredExternalIn",id,objects[objectId].Cell,amount,reason);}
    public void WithdrawStored(string objectId,string id,double amount,string reason){EnsureWritable();MaterialOnly(id);CheckStock(objectId,id,amount);storage[(objectId,id)]-=amount;balances[id]=balances[id] with{ExternalOut=balances[id].ExternalOut+amount};Log("StoredExternalOut",id,objects[objectId].Cell,amount,reason);}
    public void TransferStored(string from,string to,string id,double amount,string reason){EnsureWritable();MaterialOnly(id);CheckStock(from,id,amount);if(from==to)return;CheckRoom(to,id,amount);storage[(from,id)]-=amount;storage[(to,id)]+=amount;Log("StoredTransfer",id,objects[to].Cell,amount,from+" -> "+to+": "+reason);}
    public void CollectIntoStore(int cell,string objectId,string id,double amount,string reason){EnsureWritable();MaterialOnly(id);Cell(cell);CheckRoom(objectId,id,amount);var a=stocks[id];Require(amount<=a[cell],"Insufficient field stock");long before=sequence;double old=a[cell];a[cell]-=amount;storage[(objectId,id)]+=amount;Log("Collected",id,cell,amount,objectId+": "+reason);Crossing(id,cell,old,a[cell]);PublishCritical(CriticalSince(before));}
    public void ReleaseStoredToCell(string objectId,int cell,string id,double amount,string reason){EnsureWritable();MaterialOnly(id);Cell(cell);CheckStock(objectId,id,amount);Nonneg(stocks[id][cell]+amount,"Destination stock");storage[(objectId,id)]-=amount;stocks[id][cell]+=amount;Log("ReleasedToCell",id,cell,amount,objectId+": "+reason);}
}
