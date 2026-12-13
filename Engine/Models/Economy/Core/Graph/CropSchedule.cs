using Economy.API.Graph;

namespace Economy.Core.Graph;

// The only place that maps time to field operations. Both production and demand use After().
internal sealed class CropSchedule
{
    readonly int period;
    readonly int[] sow, harvest;

    public CropSchedule(CropCalendar calendar)
    {
        period = calendar.PeriodDays;
        sow = calendar.SowDays.Order().ToArray();
        harvest = calendar.HarvestDays.Order().ToArray();
    }

    public static void Validate(CropCalendar plan, string name)
    {
        if (plan.PeriodDays < 2 || plan.SowDays is not {Length: >0} ||
            plan.HarvestDays is not {Length: >0} || plan.SowDays.Length != plan.HarvestDays.Length)
            throw new ArgumentException($"Календар «{name}» потребує однакової кількості посівів і зборів.");
        var events = plan.SowDays.Select(d => (Day:d, Sow:true))
            .Concat(plan.HarvestDays.Select(d => (Day:d, Sow:false))).OrderBy(e => e.Day).ToArray();
        var previous = events[^1];
        foreach (var item in events)
        {
            if (item.Day < 1 || item.Day > plan.PeriodDays || item.Day == previous.Day || item.Sow == previous.Sow)
                throw new ArgumentException($"Календар «{name}» має чергувати посів і збір у різні дні від 1 до {plan.PeriodDays}.");
            previous = item;
        }
    }

    // Strictly after the last committed instant, including when it was an event boundary.
    public CropDates After(long hour)
    {
        long day = hour / 24;
        int elapsed = (int)(day % period);
        long Next(int[] dates)
        {
            int index = Array.BinarySearch(dates, elapsed);
            index = index < 0 ? ~index : index + 1;
            long offset = index < dates.Length ? dates[index] : (long)period + dates[0];
            return checked((day - elapsed + offset) * 24);
        }
        return new(Next(sow), Next(harvest));
    }
}
