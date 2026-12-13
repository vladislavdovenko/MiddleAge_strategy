using Economy.API.Graph;

namespace Economy.Core.Graph;

internal sealed partial class Step
{
    void Arrive()
    {
        for(int i=0;i<trips.Count;i++)
        {
            var ship=trips[i];
            if(ship.Delivered || ship.Arrival>hour)continue;
            var store=accounts[ship.Buyer].Stock;
            store[ship.Good]=store.GetValueOrDefault(ship.Good)+ship.Amount;
            trips[i]=ship with { Delivered=true };
            Note("delivery",ship.Buyer,ship.Amount,ship.Good,ship.Seller,number:ship.Number);
        }
        trips.RemoveAll(t=>t.Return<=hour);
    }

    public Assessment[] Assess()
    {
        var incoming=trips.Where(t=>!t.Delivered).GroupBy(t=>(t.Buyer,t.Good))
            .ToDictionary(g=>g.Key,g=>g.Sum(t=>t.Amount));
        var busy=trips.GroupBy(t=>t.Carrier).ToDictionary(g=>g.Key,g=>g.Count());
        return world.Sites.Select(site=>{
            var a=accounts[site.Id];
            var daily=world.People(a)*R.RationPerDay;
            var fields=a.Fields.Length;
            var dates=world.Crops.GetValueOrDefault(site.Id)?.After(hour);
            // Meals are issued at day boundaries, including the meal just before harvest.
            var days=dates==null ? site.ReserveDays : Math.Min(site.ReserveDays,dates.NextHarvest/24-hour/24);
            var quotes=world.Setup.Catalog.Goods.Select(g=>{
                decimal goal=g.Id==R.Food?daily*days:g.Id==R.Tools?fields*F.OptimalTools:0;
                goal=Math.Max(goal,site.Targets?.GetValueOrDefault(g.Id)??0);
                var stock=a.Stock.GetValueOrDefault(g.Id);
                var expected=incoming.GetValueOrDefault((a.Id,g.Id));
                return new Quote(a.Id,g.Id,stock,expected,goal,Math.Max(0,stock-goal),
                    Math.Max(0,goal-stock-expected),site.Asks?.GetValueOrDefault(g.Id,g.Price)??g.Price,
                    site.Bids?.GetValueOrDefault(g.Id,g.Price)??g.Price);
            }).ToArray();
            return new Assessment(a.Id,world.People(a),world.Spare(a),busy.GetValueOrDefault(a.Id),daily,a.MissingFood,quotes,dates);
        }).ToArray();
    }

    sealed record Proposal(Quote Sell, Quote Buy, Route Route);
    void Trade()
    {
        var positions=Assess();
        var slots=positions.ToDictionary(p=>p.Site,p=>world.Nodes[p.Site].Wagons-p.BusyWagons);
        var quotes=positions.SelectMany(p=>p.Quotes).ToDictionary(q=>(q.Site,q.Good));
        var budget=accounts.ToDictionary(p=>p.Key,p=>p.Value.Money);
        var needs=quotes.ToDictionary(p=>p.Key,p=>p.Value.Need);
        var offers=quotes.ToDictionary(p=>p.Key,p=>p.Value.Offer);
        var candidates=new List<Proposal>();
        foreach(var sale in quotes.Values.Where(q=>q.Offer>0))
            foreach(var buyer in world.Partners[sale.Site])
            {
                var bid=quotes[(buyer,sale.Good)];
                if(bid.Need<=0 || sale.Ask>bid.Bid || budget[buyer]<=0)continue;
                var route=world.Roads.Between(sale.Site,buyer);
                if(route!=null)candidates.Add(new(sale,bid,route));
            }

        // A depleted food reserve outranks optional orders. One session cannot spend its own proceeds.
        var batches=candidates.OrderBy(p=>p.Sell.Good==R.Food?0:1)
            .ThenBy(p=>p.Sell.Good,StringComparer.Ordinal).ThenBy(p=>p.Sell.Ask)
            .ThenByDescending(p=>p.Buy.Bid).ThenBy(p=>p.Route.Hours)
            .ThenBy(p=>p.Sell.Site,StringComparer.Ordinal)
            .GroupBy(p=>(p.Sell.Site,p.Sell.Good,p.Buy.Bid));
        foreach(var batch in batches)
        {
            var (seller,good,_)=batch.Key;
            var key=(seller,good);
            if(offers[key]<=0)continue;
            var requests=batch.Select(p=>{
                var id=p.Buy.Site;
                var amount=Math.Min(R.Load, Math.Min(needs[(id,good)],budget[id]/p.Sell.Ask));
                return (p,amount);
            }).Where(x=>x.amount>0 && (slots[seller]>0 || slots[x.p.Buy.Site]>0))
              .OrderBy(x=>x.p.Route.Hours).ThenBy(x=>x.p.Buy.Site,StringComparer.Ordinal).ToArray();
            // Resolve scarce vehicles before sharing the lot among feasible orders.
            var remainingSlots=slots[seller];
            var eligible=requests.Where(x=>slots[x.p.Buy.Site]>0 || remainingSlots-- > 0).ToArray();
            decimal claim=eligible.Sum(x=>x.amount);
            foreach(var (p,amount) in eligible.OrderBy(x=>slots[x.p.Buy.Site]>0))
            {
                var buyer=p.Buy.Site;
                var carrier=slots[seller]>0?seller:buyer;
                var allocation=offers[key]>=claim ? amount : offers[key]*amount/claim;
                claim-=amount;
                var qty=Math.Min(offers[key], Math.Min(amount,decimal.Round(allocation,6,MidpointRounding.ToZero)));
                var cost=Round(qty*p.Sell.Ask);
                if(qty<=0 || cost<=0 || cost>budget[buyer] || slots[carrier]<=0)continue;
                Dispatch(p,carrier,qty,cost);
                slots[carrier]--;
                offers[key]-=qty;
                needs[(buyer,good)]-=qty;
                budget[buyer]-=cost;
            }
        }
    }

    void Dispatch(Proposal p,string carrier,decimal qty,decimal cost)
    {
        var seller=accounts[p.Sell.Site];
        var buyer=accounts[p.Buy.Site];
        var good=p.Sell.Good;
        var travel=(long)R.StepHours*((p.Route.Hours+(long)R.StepHours-1)/R.StepHours);
        var shipment=new Shipment(++sequence,seller.Id,buyer.Id,good,qty,cost,carrier,p.Route,
            hour,hour+(carrier==seller.Id?travel:2*travel),hour+2*travel);
        // The contract is signed and paid at dispatch. A pickup includes the empty outbound leg.
        seller.Stock[good]-=qty;
        accounts[seller.Id]=seller with { Money=seller.Money+cost };
        accounts[buyer.Id]=buyer with { Money=buyer.Money-cost };
        trips.Add(shipment);
        Note("dispatch",seller.Id,qty,good,buyer.Id,cost,shipment.Number);
    }
}
