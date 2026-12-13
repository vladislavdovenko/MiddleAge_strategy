using Economy.API.Graph;

namespace Economy.Core.Graph;

internal sealed partial class Step
{
    // Intermediate completions are local to this transaction. A delivery at target
    // cannot supply an earlier batch. Equal deadlines follow the stable site order.
    void RunWorkshopsBefore(long target)
    {
        if (world.Workshops.Length == 0) return;
        var queue = new PriorityQueue<int,(long Due,int Order)>();
        void Schedule(int index)
        {
            var site = world.Workshops[index];
            StartBatch(site);
            if (accounts[site.Id].Batch is { } batch && batch.Due < target)
                queue.Enqueue(index, (batch.Due,index));
        }
        for (int i=0; i<world.Workshops.Length; i++) Schedule(i);
        while (queue.TryDequeue(out int index, out var deadline))
        {
            hour = deadline.Due;
            FinishBatch(world.Workshops[index]);
            Schedule(index);
        }
    }

    void StartBatch(Site site)
    {
        var account = accounts[site.Id];
        if (account.Batch != null) return;
        var recipe = world.Recipes[site.Recipe!];
        decimal workers = Math.Min(world.Spare(account), site.Workers);
        foreach (var (good, qty) in recipe.Inputs)
            if (qty > 0) workers = Math.Min(workers, account.Stock.GetValueOrDefault(good)/qty);
        if (workers <= 0 || recipe.Inputs.Values.Any(q => q > 0 && Round(q*workers)==0)) return;
        foreach (var (good, qty) in recipe.Inputs)
        {
            if (qty == 0) continue;
            decimal used = Math.Min(account.Stock[good], Round(qty*workers));
            account.Stock[good] -= used;
            Note("input",site.Id,used,good);
        }
        accounts[site.Id] = account with { Batch = new(hour, checked(hour+recipe.CycleHours), workers) };
    }

    void FinishBatch(Site site)
    {
        var account = accounts[site.Id];
        var recipe = world.Recipes[site.Recipe!];
        foreach (var (good, qty) in recipe.Outputs)
        {
            decimal made = Round(qty*account.Batch!.Workers);
            account.Stock[good] = account.Stock.GetValueOrDefault(good)+made;
            Note("produce",site.Id,made,good);
        }
        accounts[site.Id] = account with { Batch = null };
    }
}
