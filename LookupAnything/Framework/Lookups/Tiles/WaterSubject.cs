using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Models.FishData;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.ItemTypeDefinitions;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Tiles;

/// <summary>One read-only snapshot for the tapped tile, independent of the raw map inspector.</summary>
internal sealed class WaterSubject : TileSubject
{
    private readonly ISubjectRegistry Codex;
    private record Match(ParsedItemData Fish, DetailGroup Status, string Reason);

    public WaterSubject(GameHelper helper, ModConfig config, GameLocation location, Vector2 tile, bool raw, ISubjectRegistry codex)
        : base(helper, config, location, tile, raw)
    {
        this.Codex = codex;
        this.Name = L("钓鱼水域", "Fishing spot");
        this.Description = null;
    }

    public override IEnumerable<ICustomField> GetData()
    {
        this.Location.TryGetFishAreaForTile(this.Position, out string area, out _);
        this.Name = this.GameHelper.GetLocationDisplayName(this.Location, area);
        this.Type = L("钓鱼水域", "Fishing spot");
        var weather = Game1.IsRainingHere() ? L("雨天", "Rain") : L("非雨天", "Dry");
        string info = $"{I18n.Stringify(StardewModdingAPI.Utilities.SDate.Now())} · {CommonHelper.FormatTime(Game1.timeOfDay)} · {weather} · "
            + L($"钓鱼等级 {Game1.player.FishingLevel}", $"Fishing level {Game1.player.FishingLevel}");
        yield return new GenericField(L("当前", "Now"), info) { Section = DetailGroup.Water };
        var hidden = new HashSet<string>();
        var matches = new Dictionary<string, Match>();
        int skipped = 0;
        try { this.Load(area, matches, hidden, ref skipped); }
        catch (Exception) { skipped++; }

        if (hidden.Count > 0)
            yield return new GenericField(L("未捕获", "Uncaught"), I18n.Item_UncaughtFish(hidden.Count)) { Section = DetailGroup.Water };
        if (matches.Count == 0 && hidden.Count == 0)
            yield return new GenericField(L("提示", "Note"), L("没有找到适用于此水面和站位的鱼类记录。", "No records for this tile and standing position.")) { Section = DetailGroup.Water };

        var sorted = matches.Values.OrderBy(m => this.Config.AndroidFishFirst ? m.Status : DetailGroup.Auto)
            .ThenBy(m => m.Fish.DisplayName);
        foreach (var match in sorted)
        {
            ItemIconField? field;
            try
            {
                var sample = ItemRegistry.Create(match.Fish.QualifiedItemId, allowNull: true);
                if (sample == null)
                {
                    skipped++;
                    continue;
                }
                field = new ItemIconField(this.GameHelper, Label(match.Status), sample, this.Codex,
                    sample.DisplayName + " · " + match.Reason) { Section = match.Status };
            }
            catch (Exception) { skipped++; continue; }
            yield return field;
        }
        if (skipped > 0)
            yield return new GenericField("?", L("部分规则或物品无法解析。", "Some rules or items couldn't be read.")) { Section = DetailGroup.Water };
        yield return new GenericField(L("说明", "Note"), L("按查询时的普通钓鱼条件判断。点鱼名查看详情，不保证上钩。", "Standard fishing checks at lookup time. Tap a fish for details. Catches aren't guaranteed.")) { Section = DetailGroup.Water };
        if (this.ShowRawTileInfo)
            foreach (var field in base.GetData())
                yield return field.In(DetailGroup.Raw);
    }

    private static string Label(DetailGroup status) => status switch
    {
        DetailGroup.Available => L("符合", "Matches"),
        DetailGroup.Seasonal => L("其他季节", "Season"),
        DetailGroup.Unmet => L("不符合", "Unmet"),
        _ => L("待确认", "Unknown")
    };

    private void Load(string? area, Dictionary<string, Match> best, HashSet<string> hidden, ref int skipped)
    {
        var lookup = this.GameHelper.CreateFishLookup();
        var parsed = new Dictionary<string, FishSpawnData>();
        var encountered = new HashSet<string>();

        void Add(ParsedItemData data, SpawnFishData? rule, FishSpawnLocationData? custom)
        {
            string key = data.QualifiedItemId;
            if (!this.Config.ShowUncaughtFishSpawnRules && !FishSpawnRulesField.HasPlayerCaughtFish(data))
            {
                hidden.Add(key);
                return;
            }
            if (!parsed.TryGetValue(key, out var fish))
                parsed[key] = fish = lookup(data);
            var match = this.Evaluate(fish, rule, custom);
            if (!best.TryGetValue(key, out var previous) || DetailRules.Rank(match.Status) < DetailRules.Rank(previous.Status))
                best[key] = match;
        }

        if (this.Location.GetData()?.Fish is { } entries)
        {
            foreach (var rule in entries)
            {
                if (rule == null)
                    continue;
                try
                {
                    bool eligible = DetailRules.InArea(rule.FishAreaId, area,
                        rule.BobberPosition?.Contains(this.Position) != false,
                        rule.PlayerPosition?.Contains(Game1.player.TilePoint) != false);
                    foreach (var id in this.GameHelper.DataParser.GetItemIds(rule))
                    {
                        if (ItemRegistry.GetData(id) is not { ObjectType: "Fish" } item)
                            continue;
                        encountered.Add(item.QualifiedItemId);
                        if (eligible)
                            Add(item, rule, null);
                    }
                }
                catch (Exception) { skipped++; }
            }
        }
        foreach (var (id, info) in this.GameHelper.Metadata.CustomFishSpawnRules)
        {
            if (encountered.Contains(id) || info.Locations == null)
                continue;
            try
            {
                foreach (var place in info.Locations)
                    if (place.MatchesLocation(this.Location.Name)
                        && (place.LocationId == "UndergroundMine" || place.Area == null || place.Area == area)
                        && ItemRegistry.GetData(id) is { } data)
                        Add(data, null, place);
            }
            catch (Exception) { skipped++; }
        }
    }

    private Match Evaluate(FishSpawnData fish, SpawnFishData? rule, FishSpawnLocationData? custom)
    {
        List<string> failed = [], uncertain = [], notes = [];
        bool seasonal = false;
        if (rule?.Season is { } season && season != Game1.season)
        {
            seasonal = true;
            failed.Add(this.GameHelper.TranslateSeason(season.ToString().ToLowerInvariant()));
        }
        if (custom?.Seasons.Count > 0 && !custom.Seasons.Contains(Game1.currentSeason))
        {
            seasonal = true;
            failed.Add(string.Join("/", custom.Seasons.Select(this.GameHelper.TranslateSeason)));
        }

        // Some Android builds omit desktop properties. Read only on opening
        // a water page and cache member discovery, without hard IL references.
        object? Optional(string name) => rule == null ? null : MobileMembers.Read(rule, name);
        bool ignoreData = Optional("IgnoreFishDataRequirements") is true;
        int? limit = Optional("CatchLimit") as int?;
        int? minimum = Optional("MinFishingLevel") as int?;
        int? near = Optional("MinDistanceFromShore") as int?;
        int? far = Optional("MaxDistanceFromShore") as int?;
        bool? magic = Optional("RequireMagicBait") as bool?;
        if (rule != null && (minimum == null || limit == null || near == null || far == null || magic == null))
            uncertain.Add(L("部分条件不可用", "Some conditions unavailable"));
        bool caught = FishSpawnRulesField.HasPlayerCaughtFish(fish.FishItem);
        if ((fish.IsUnique || limit == 1) && caught)
            failed.Add(L("已捕获", "Already caught"));
        if (limit > 1 && caught)
            uncertain.Add(L("限量捕获", "Catch limit"));
        int level = Math.Max(minimum ?? 0, ignoreData ? 0 : fish.MinFishingLevel);
        if (level > Game1.player.FishingLevel)
            failed.Add(I18n.Item_FishSpawnRules_MinFishingLevel(level));
        if (magic == true)
            uncertain.Add(L("需要魔法鱼饵", "Requires magic bait"));
        if (near > 0 || far >= 0)
            uncertain.Add(L("有离岸距离要求", "Depth restriction"));
        if (!string.IsNullOrEmpty(Optional("PerItemCondition") as string))
            uncertain.Add(L("额外物品条件", "Extra item condition"));
        if (!string.IsNullOrWhiteSpace(rule?.Condition))
        {
            foreach (var q in GameStateQuery.Parse(rule.Condition))
            {
                if (q.Query.Length == 0)
                    continue;
                if (GameStateQuery.SeasonQueryKeys.Contains(q.Query[0]) && q.Query.Length > 1
                    && q.Query.Skip(1).All(s => s.ToLowerInvariant() is "spring" or "summer" or "fall" or "winter"))
                {
                    if (q.Negated == q.Query.Skip(1).Contains(Game1.currentSeason, StringComparer.OrdinalIgnoreCase))
                    {
                        seasonal = true;
                        failed.Add((q.Negated ? L("排除 ", "Except ") : "") + string.Join("/", q.Query.Skip(1).Select(s => this.GameHelper.TranslateSeason(s.ToLowerInvariant()))));
                    }
                }
                else if (q.Query is ["PLAYER_SPECIAL_ORDER_RULE_ACTIVE", "Current", "LEGENDARY_FAMILY"])
                {
                    if (Game1.player.team.SpecialOrderRuleActive("LEGENDARY_FAMILY") == q.Negated)
                        failed.Add(I18n.Item_FishSpawnRules_ExtendedFamilyQuestActive());
                }
                else
                    uncertain.Add(L("特殊条件", "Special condition"));
            }
        }
        if (!ignoreData)
        {
            if (fish.Weather == FishSpawnWeather.Sunny && Game1.IsRainingHere())
                failed.Add(I18n.Item_FishSpawnRules_WeatherSunny());
            if (fish.Weather == FishSpawnWeather.Rainy && !Game1.IsRainingHere())
                failed.Add(I18n.Item_FishSpawnRules_WeatherRainy());
            if (fish.TimesOfDay is { Length: > 0 } times)
            {
                var hours = string.Join(" / ", times.Select(t => $"{CommonHelper.FormatTime(t.MinTime)}–{CommonHelper.FormatTime(t.MaxTime)}"));
                (times.Any(t => DetailRules.InTime(Game1.timeOfDay, t.MinTime, t.MaxTime)) ? notes : failed).Add(hours);
            }
            else if (custom == null)
                uncertain.Add(L("时段未确认", "Time unchecked"));
        }
        var status = DetailRules.FishingStatus(seasonal, failed.Count > 0, uncertain.Count > 0);
        string reason = string.Join(" · ", failed.Concat(uncertain).Concat(notes).Distinct());
        return new Match(fish.FishItem, status, reason.Length > 0 ? reason : L("已知条件符合", "Known checks pass"));
    }
}
