using System;

namespace Pathoschild.Stardew.LookupAnything.Framework;

internal static class QueryMath
{
    // Day 28 is still a harvest day. A gap between valid seasons kills the plant.
    public static int? Runway(int day, int season, Func<int, bool> grows, bool ignoresSeasons)
    {
        if (ignoresSeasons)
            return null;
        if (!grows(season))
            return -1;
        for (int i = 1; i < 4; i++)
            if (!grows((season + i) % 4))
                return 28 * i - day;
        return null;
    }

    public static int HarvestCount(int runway, int remaining, int regrow, int delay)
    {
        int spare = runway - remaining - delay;
        return spare < 0 ? 0 : regrow > 0 ? 1 + spare / regrow : 1;
    }

    public static long Total(int unit, int stack) => (long)unit * stack;
    public static string PriceLine(int unit, int stack) => $"{unit}g × {stack} = {Total(unit, stack)}g";
    public static bool CanCheckBag(bool simpleRecipe, int extraConditions, int slots, bool unknownSlot) =>
        simpleRecipe && extraConditions == 0 && slots is > 0 and <= 64 && !unknownSlot;

    public static decimal Share(int groups, int results) => 100m / groups / results;
    public static string Percent(decimal chance) => chance switch
    {
        > 0 and < 0.0001m => "<0.0001%",
        > 99.9999m and < 100 => ">99.9999%",
        _ => $"{chance:0.####}%"
    };

    // A stack can match both a named ingredient and a category. Reassign
    // earlier matches along augmenting paths instead of counting stacks twice.
    public static bool Covers(int[] stacks, int[] needs, Func<int, int, bool> matches)
    {
        int first = stacks.Length, source = first + needs.Length, sink = source + 1;
        var capacity = new int[sink + 1, sink + 1];
        for (int i = 0; i < first; i++)
        {
            capacity[source, i] = stacks[i];
            for (int j = 0; j < needs.Length; j++)
                if (matches(i, j))
                    capacity[i, first + j] = stacks[i];
        }
        for (int j = 0; j < needs.Length; j++)
            capacity[first + j, sink] = needs[j];

        var prev = new int[sink + 1];
        var queue = new int[sink + 1];
        while (true)
        {
            Array.Fill(prev, -1);
            queue[0] = prev[source] = source;
            for (int head = 0, tail = 1; head < tail && prev[sink] < 0; head++)
            {
                int from = queue[head];
                for (int to = 0; to <= sink; to++)
                    if (prev[to] < 0 && capacity[from, to] > 0)
                    {
                        prev[to] = from;
                        queue[tail++] = to;
                    }
            }
            if (prev[sink] < 0)
                break;
            int flow = int.MaxValue;
            for (int x = sink; x != source; x = prev[x])
                flow = Math.Min(flow, capacity[prev[x], x]);
            for (int x = sink; x != source; x = prev[x])
            {
                capacity[prev[x], x] -= flow;
                capacity[x, prev[x]] += flow;
            }
        }
        for (int j = 0; j < needs.Length; j++)
            if (capacity[first + j, sink] > 0)
                return false;
        return true;
    }
}
