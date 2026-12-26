using System;

namespace Pathoschild.Stardew.LookupAnything.Framework;

// Stable keys for layout state, independent of translations and displayed labels.
internal enum DetailGroup
{
    Auto, Pinned, Water, Available, Unmet, Seasonal, Uncertain, Status, Basics, Acquisition, Processing, Growth,
    Harvest, Habitat, Combat, Friendship, Owned, Uses, Recipes, Gifts, Schedule, Collection,
    Pond, Drops, Other, Raw
}

internal static class DetailRules
{
    public static bool Folded(DetailGroup group, ModConfig settings)
    {
        if (!settings.AndroidCollapseGroups)
            return false;
        if (settings.AndroidRememberGroups && settings.AndroidGroupStates?.TryGetValue(group.ToString(), out bool folded) == true)
            return folded;
        return group is DetailGroup.Raw or DetailGroup.Recipes or DetailGroup.Gifts or DetailGroup.Seasonal or DetailGroup.Uncertain;
    }

    public static DetailGroup FishingStatus(bool otherSeason, bool failed, bool unknown) =>
        otherSeason ? DetailGroup.Seasonal : failed ? DetailGroup.Unmet : unknown ? DetailGroup.Uncertain : DetailGroup.Available;

    // Multiple alternatives for one fish are disjunctive. Never combine conditions from separate rules.
    public static int Rank(DetailGroup status) => status switch
    {
        DetailGroup.Available => 0,
        DetailGroup.Uncertain => 1,
        DetailGroup.Unmet => 2,
        _ => 3
    };

    public static bool InTime(int time, int start, int end) => time >= start && time < end;

    public static bool InArea(string? required, string? selected, bool bobber, bool player) =>
        (required == null || required == selected) && bobber && player;
}

/// <summary>UI pixels and elapsed time only. No dependency on device resolution or frame rate.</summary>
internal static class DetailScroll
{
    internal static int ThumbHeight(int view, int max) =>
        Math.Clamp((int)((long)view * view / Math.Max(1L, (long)view + max)), Math.Min(40, view), view);

    internal static int Offset(int top, int travel, int max) =>
        travel <= 0 ? 0 : (int)Math.Round((double)Math.Clamp(top, 0, travel) / travel * max);

    internal static float Fling(ref float speed, float dt)
    {
        dt = Math.Clamp(dt, 0, 0.06f);
        float previous = speed;
        speed *= MathF.Exp(-6f * dt);
        float shift = (previous - speed) / 6f;
        if (Math.Abs(speed) < 18)
            speed = 0;
        return shift;
    }

    internal static bool Tap(int start, int end, bool dragged, bool stopping, long duration, int threshold) =>
        start >= 0 && start == end && !dragged && !stopping && duration < threshold;

    internal static bool Stack(int width, int labelWidth, int valueWidth, bool custom) =>
        custom || width < 360 || labelWidth > width / 3 || valueWidth > width * 0.65f;
}
