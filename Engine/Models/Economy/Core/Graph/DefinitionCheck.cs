using Economy.API.Graph;

namespace Economy.Core.Graph;

public static class DefinitionCheck
{
    static void Require(bool condition, string reason)
    {
        if (!condition) throw new ArgumentException(reason);
    }

    static HashSet<string> Ids(IEnumerable<string> ids, string kind)
    {
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in ids)
            Require(!string.IsNullOrWhiteSpace(id) && id == id.Trim() && unique.Add(id),
                $"Порожній або повторний ідентифікатор ({kind}) «{id}».");
        return unique;
    }

    public static void Validate(GraphSetup setup)
    {
        var (c, s) = setup;
        var r = c.Rules;
        var f = r.Farm;
        if (r.DefaultCalendar!=null) CropSchedule.Validate(r.DefaultCalendar,"спільний");
        Require(Enum.IsDefined(f.ToolCurve) && Enum.IsDefined(f.RentBasis), "Невідоме правило врожаю або ренти.");
        var goods = Ids(c.Goods.Select(x => x.Id), "товар");
        Ids(c.Types.Select(x => x.Id), "тип");
        var recipes = Ids(c.Recipes.Select(x => x.Id), "робота");
        Require(goods.Contains(r.Food) && goods.Contains(r.Tools) && r.Food != r.Tools &&
            c.Goods.All(g => g.Price > 0), "Перевірте ціни, їжу та реманент у каталозі.");
        Require(r.StepHours > 0 && 24 % r.StepHours == 0 && r.CycleDays is >= 2 and <= 3650 &&
            r.SpeedKmH > 0 && r.Load > 0 && r.RationPerDay > 0, "Некоректний час, швидкість, місткість або раціон.");
        Require(f.MinPeople >= 1 && f.MinPeople <= f.FullCrew && f.FullCrew <= f.MaxPeople &&
            f.SeedMax >= f.SeedMin && f.SeedMin > 0 && f.BaseYieldPerSeed > 0 &&
            f.BasicTools > 0 && f.OptimalTools >= f.BasicTools && f.BasicGain >= 0 && f.FurtherGain >= 0 &&
            f.RentCap is >= 0 and <= 1 && f.WearPerCycle is >= 0 and <= 1 &&
            f.MilkPerDay >= 0 && f.MeatPerHead >= 0, "Некоректний профіль господарства.");
        void Amounts(Dictionary<string,decimal>? values, bool prices = false)
        {
            if (values is not null)
                Require(values.All(p => goods.Contains(p.Key) && (prices ? p.Value > 0 : p.Value >= 0)),
                    "Невідомий товар, від’ємна кількість або недійсна ціна.");
        }
        foreach (var recipe in c.Recipes)
        {
            Require(recipe.CycleHours > 0, $"Тривалість роботи «{recipe.Name}» має бути додатною.");
            Amounts(recipe.Inputs);
            Amounts(recipe.Outputs);
            Require(recipe.Outputs.Values.Any(v => v > 0), "Рецепт без продукції.");
        }
        foreach (var type in c.Types)
            Require(type.Level >= 0 && type.Partners.All(n => n >= 0) && type.Recipes.All(recipes.Contains),
                $"Перевірте рівень і рецепти типу {type.Id}.");
        var types = c.Types.ToDictionary(x => x.Id);
        var ids = Ids(s.Sites.Select(x => x.Id), "поселення");
        Ids(s.Sites.SelectMany(x => x.Fields).Select(x => x.Id), "господарство");
        var nodes = s.Sites.ToDictionary(x => x.Id);
        foreach (var n in s.Sites)
        {
            Require(types.ContainsKey(n.Type) && !string.IsNullOrWhiteSpace(n.Name), $"Невідомий тип або відсутня назва у {n.Id}.");
            var type = types[n.Type];
            if (n.Calendar is { } calendar)
            {
                Require(type.Households, $"Польовий календар потребує господарств у {n.Name}.");
                CropSchedule.Validate(calendar, n.Name);
            }
            Require(n.Population >= 0 && n.Coins >= 0 && n.Wagons >= 0 && n.ReserveDays >= 0 &&
                    n.Workers >= 0 && double.IsFinite(n.X) && double.IsFinite(n.Y), $"Некоректні значення у {n.Name}.");
            Require(type.Households ? n.Population == 0 : n.Fields.Length == 0,
                $"Населення {n.Name} має обчислюватися одним способом.");
            Require(n.Recipe == null ? n.Workers == 0 : type.Recipes.Contains(n.Recipe),
                $"Перевірте ремесло й працівників у {n.Name}.");
            foreach (var h in n.Fields)
                Require(h.People >= f.MinPeople && h.People <= f.MaxPeople && h.Cattle >= 0 &&
                    (h.Sown == 0 || h.Sown >= f.SeedMin && h.Sown <= f.SeedMax) && h.Water >= 0 &&
                    h.Efficiency >= 0, $"Некоректне господарство {h.Id}.");
            Amounts(n.Stock);
            Amounts(n.Targets);
            Amounts(n.Asks,true);
            Amounts(n.Bids,true);
            if (n.Influence is not null)
                Require(n.Influence.All(p => p.Key != n.Id && ids.Contains(p.Key) &&
                    types.TryGetValue(nodes[p.Key].Type,out var claimant) && claimant.CollectsRent && p.Value >= 0)
                    && n.Influence.Values.Sum() <= 1, $"Частки впливу в {n.Name} мають давати суму від 0 до 1.");
        }
        var parents = new Dictionary<string,string>();
        foreach (var e in s.Ownership)
        {
            Require(e.Subject != e.Lord && ids.Contains(e.Subject) && ids.Contains(e.Lord) &&
                types[nodes[e.Lord].Type].CollectsRent && parents.TryAdd(e.Subject,e.Lord),
                "Перевірте власника, підлеглого та повторне підпорядкування.");
            for (string at = e.Lord; parents.TryGetValue(at, out var parent); at = parent)
                Require(parent != e.Lord, "Цикл підпорядкування.");
        }
        var pairs = new HashSet<(string,string)>();
        void Edge(string a, string b)
        {
            Require(ids.Contains(a) && ids.Contains(b) && a != b &&
                pairs.Add(string.CompareOrdinal(a,b)<0 ? (a,b) : (b,a)),
                $"Некоректне або повторне ребро «{a} — {b}».");
        }
        foreach (var e in s.Trade)
        {
            Edge(e.A,e.B);
            var a = types[nodes[e.A].Type];
            var b = types[nodes[e.B].Type];
            Require(a.Partners.Contains(b.Level) && b.Partners.Contains(a.Level),
                $"Пряма торгівля між рівнями {a.Level} і {b.Level} закрита.");
        }
        pairs.Clear();
        foreach (var e in s.Roads)
        {
            Edge(e.A,e.B);
            Require(e.Km > 0 && e.Difficulty > 0, "Довжина і складність шляху мають бути додатними.");
        }
    }
}
