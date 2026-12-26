using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Pathoschild.Stardew.LookupAnything.Framework;

internal enum AcquisitionKind { Shop, Crop, Recipe, SeedMaker, Animal, Forage, Fish, Monster, FruitTree, Tapper, Pond, Dig, Geode }

/// <summary>One evidence-backed acquisition route; a candidate is not a guaranteed result.</summary>
internal sealed record AcquisitionSource(AcquisitionKind Kind, string Target, string Source)
{
    internal string? Related { get; init; }
    internal string? TradeItem { get; init; }
    internal string? DisplayName { get; init; }
    internal string? Additional { get; init; }
    internal string? Condition { get; init; }
    internal string? Seasons { get; init; }
    internal int? Price { get; init; }
    internal string? Currency { get; init; }
    internal int? Stock { get; init; }
    internal int? TradeCount { get; init; }
    internal int? Days { get; init; }
    internal int? Regrow { get; init; }
    internal int? Friendship { get; init; }
    internal int? Population { get; init; }
    internal string? Harvest { get; init; }
    internal string? Quantity { get; init; }
    internal double? Chance { get; init; }
    internal bool Candidate { get; init; }
    internal bool PriceVariable { get; init; }
    internal bool Deluxe { get; init; }
}

/// <summary>Build an inverse index from the loaded data, without executing item queries or advancing RNG.</summary>
internal sealed class AcquisitionIndex
{
    private readonly Dictionary<string, List<AcquisitionSource>> ByTarget = new(StringComparer.Ordinal);
    private readonly HashSet<AcquisitionSource> Seen = [];
    internal readonly HashSet<string> Unavailable = new(StringComparer.Ordinal);
    private readonly Func<string, string?> Qualify;

    internal AcquisitionIndex(Func<string, string?> qualify) => this.Qualify = qualify;

    internal static object? Field(object? value, string name)
    {
        if (value is null) return null;
        if (value is IDictionary dict) return dict.Contains(name) ? dict[name] : null;
        var type = value.GetType();
        return type.GetField(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(value)
            ?? type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(value);
    }

    internal static IEnumerable<object> List(object? value)
    {
        if (value is IEnumerable list && value is not string)
            foreach (var item in list)
                if (item != null)
                    yield return item;
    }

    internal static IEnumerable<(string Id, object Data)> Entries(object? value)
    {
        if (value is IDictionary dict)
            foreach (DictionaryEntry item in dict)
                if (item.Key is string id && item.Value != null)
                    yield return (id, item.Value);
    }

    internal static string? Text(object? value, string name) => Field(value, name)?.ToString();
    internal static int? Number(object? value, string name) =>
        int.TryParse(Text(value, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : null;
    internal static double? Real(object? value, string name)
    {
        object? field = Field(value, name);
        try { return field == null ? null : Convert.ToDouble(field, CultureInfo.InvariantCulture); }
        catch (Exception) { return null; }
    }
    internal static bool True(object? value, string name) => Field(value, name) is true;
    private static bool Any(object? value, string name) => List(Field(value, name)).Any();
    private static string? Join(IEnumerable<string?> values)
    {
        var result = string.Join(", ", values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase));
        return result.Length > 0 ? result : null;
    }
    private static string? Season(object? value) => Join(List(Field(value, "Seasons")).Select(v => v.ToString()));
    private static string? Combine(string? first, string? second) => Join(new[] { first, second });
    private static string? Quantity(object? row)
    {
        int? min = Number(row, "MinStack") ?? Number(row, "MinQuantity");
        int? max = Number(row, "MaxStack") ?? Number(row, "MaxQuantity");
        if (min is not > 0 && max is not > 0) return null;
        int from = Math.Max(1, min ?? max ?? 1);
        int to = Math.Max(from, max ?? from);
        return from == to ? from.ToString(CultureInfo.InvariantCulture) : $"{from}–{to}";
    }

    /// <summary>Only literal IDs that resolve in the registry; no dynamic query, wildcard or item-category guessing.</summary>
    internal string? Literal(string? id, bool objectsOnly = false)
    {
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || id.Any(char.IsWhiteSpace)
            || id.StartsWith("-", StringComparison.Ordinal)) return null;
        // A qualified ID may contain exactly one type prefix. Reject query syntax.
        if (id.IndexOfAny(new[] { ',', '*', '|', '[', ']', '{', '}', '"' }) >= 0) return null;
        string? qualified = this.Qualify(objectsOnly && !id.StartsWith("(", StringComparison.Ordinal) ? "(O)" + id : id);
        return objectsOnly && qualified?.StartsWith("(O)", StringComparison.Ordinal) != true ? null : qualified;
    }

    internal void Add(AcquisitionSource source)
    {
        if (!this.Seen.Add(source)) return;
        if (!this.ByTarget.TryGetValue(source.Target, out var rows))
            this.ByTarget.Add(source.Target, rows = []);
        rows.Add(source);
    }

    internal IEnumerable<AcquisitionSource> Crops() => this.ByTarget.Values.SelectMany(rows=>rows).Where(s=>s.Kind==AcquisitionKind.Crop);

    internal IReadOnlyList<AcquisitionSource> Get(string id) =>
        this.ByTarget.TryGetValue(id, out var rows) ? rows : Array.Empty<AcquisitionSource>();

    private IEnumerable<(string Id, bool Random)> SpawnIds(object row, bool objectsOnly = false)
    {
        // RandomItemId replaces ItemId, rather than representing alternative guaranteed routes.
        var random = List(Field(row, "RandomItemId")).ToArray();
        if (random.Length > 0)
        {
            foreach (object value in random)
                if (this.Literal(value.ToString(), objectsOnly) is string id)
                    yield return (id, true);
            yield break;
        }
        if (this.Literal(row as string ?? Text(row, "ItemId"), objectsOnly) is string literal)
            yield return (literal, false);
    }

    private void AddSpawn(AcquisitionKind kind, string source, object row, string? related = null,
        string? parentSeasons = null, bool candidate = true, string? parentCondition = null,
        int? days = null, int? friendship = null, bool deluxe = false, string? harvest = null, string? displayName = null, string? additional = null)
    {
        double? chance = Real(row, "Chance");
        if (chance is <= 0) return;
        foreach (var output in this.SpawnIds(row))
        {
            this.Add(new(kind, output.Id, source)
            {
                Related = related, Candidate = candidate || output.Random || chance is < 1,
                Condition = Combine(parentCondition, Text(row, "Condition")),
                Seasons = Text(row, "Season") ?? parentSeasons,
                Days = days, Population = Number(row, "RequiredPopulation"), Chance = chance,
                Quantity = Quantity(row), Friendship = friendship, Deluxe = deluxe, Harvest = harvest, DisplayName=displayName, Additional=additional
            });
        }
    }

    internal void Load(string data, object? table)
    {
        if (table == null) { this.Unavailable.Add(data); return; }
        // One malformed mod entry does not prevent other supported assets from indexing.
        foreach (var (id, row) in Entries(table))
        {
            try
            {
                switch (data)
                {
                    case "Shops":
                        foreach (var item in List(Field(row, "Items")))
                        {
                            if (True(item, "IsRecipe") || Number(item, "AvailableStock") == 0 && !Any(item, "AvailableStockModifiers"))
                                continue;
                            foreach (var output in this.SpawnIds(item))
                                this.Add(new(AcquisitionKind.Shop, output.Id, id)
                                {
                                    Condition = Text(item, "Condition"), Price = Number(item, "Price") is >= 0 ? Number(item, "Price") : null,
                                    Currency = Text(row, "Currency"), Stock = Number(item, "AvailableStock"),
                                    TradeItem = this.Literal(Text(item, "TradeItemId")),
                                    TradeCount = Number(item, "TradeItemAmount") ?? 1,
                                    Quantity = Quantity(item), Candidate = output.Random,
                                    PriceVariable = Any(row, "PriceModifiers") && !True(item,"IgnoreShopPriceModifiers")
                                        || Any(item, "PriceModifiers") || Field(item, "ApplyProfitMargins") is not false
                                });
                        }
                        break;
                    case "Crops":
                        if (this.Literal(Text(row, "HarvestItemId"), true) is string crop
                            && this.Literal(id, true) is string seed)
                        {
                            int[] phases = List(Field(row,"DaysInPhase")).Select(v => int.TryParse(v.ToString(), out int n) ? n : 0)
                                .Where(n => n > 0 && n < 99999).ToArray();
                            this.Add(new(AcquisitionKind.Crop, crop, id)
                            {
                                Related = seed, Seasons = Season(row), Days = phases.Length > 0 ? phases.Sum() : null,
                                Regrow = Number(row, "RegrowDays"),
                                Quantity = Range(Number(row,"HarvestMinStack"), Number(row,"HarvestMaxStack"))
                            });
                        }
                        break;
                    case "FruitTrees":
                        foreach (var fruit in List(Field(row,"Fruit")))
                            this.AddSpawn(AcquisitionKind.FruitTree, id, fruit, this.Literal(id,true), Season(row), days:28);
                        break;
                    case "WildTrees":
                        foreach (var item in List(Field(row,"TapItems")))
                            this.AddSpawn(AcquisitionKind.Tapper, id, item, this.Literal(Text(row,"SeedItemId"),true),
                                days:Number(item,"DaysUntilReady"),
                                additional: Join(List(Field(item,"PreviousItemId")).Select(v=>v.ToString())), displayName:Text(row,"DisplayName"));
                        break;
                    case "FarmAnimals":
                        foreach (string field in new[] {"ProduceItemIds","DeluxeProduceItemIds"})
                            foreach (var item in List(Field(row,field)))
                                this.AddSpawn(AcquisitionKind.Animal, id, item, days:Number(row,"DaysToProduce"),
                                    friendship:Number(item,"MinimumFriendship"), deluxe:field=="DeluxeProduceItemIds",
                                    harvest:Text(row,"HarvestTool") ?? Text(row,"HarvestType"), displayName:Text(row,"DisplayName"));
                        break;
                    case "Locations":
                        foreach (var (field, kind) in new[] {("Forage", AcquisitionKind.Forage), ("Fish", AcquisitionKind.Fish), ("ArtifactSpots", AcquisitionKind.Dig)})
                            foreach (var item in List(Field(row,field)))
                                this.AddSpawn(kind,id,item,additional:Text(item,"FishAreaId"));
                        break;
                    case "Objects":
                        foreach (var item in List(Field(row,"GeodeDrops")))
                            this.AddSpawn(AcquisitionKind.Geode,id,item,this.Literal(id,true));
                        if (this.Literal(id,true) is string artifact)
                            foreach (var (location, chanceValue) in Entries(Field(row,"ArtifactSpotChances")))
                            {
                                double chance = Convert.ToDouble(chanceValue,CultureInfo.InvariantCulture);
                                if (chance > 0)
                                    this.Add(new(AcquisitionKind.Dig,artifact,location){Candidate=true, Chance=chance});
                            }
                        break;
                }
            }
            catch (Exception) { this.Unavailable.Add(data); }
        }
    }

    internal void LoadPond(string fishId, object? data)
    {
        if (this.Literal(fishId,true) is not string fish || data == null) return;
        try
        {
            foreach (var item in List(Field(data,"ProducedItems")))
                this.AddSpawn(AcquisitionKind.Pond,fishId,item,fish);
        }
        catch (Exception) { this.Unavailable.Add("FishPonds"); }
    }

    internal void LoadMonster(string name, string itemId, int min, int max, double chance, string? condition)
    {
        if (chance > 0 && this.Literal(itemId,true) is string id)
            this.Add(new(AcquisitionKind.Monster,id,name){ Candidate=true, Chance=chance, Quantity=Range(min,max), Condition=condition });
    }

    private static string? Range(int? min, int? max) =>
        min is > 0 ? (max is int n && n > min ? $"{min}–{n}" : min.ToString()) : null;

    // Only understand isolated, unambiguous date clauses. Do not execute arbitrary
    // game-state queries: some draw random numbers or have context-sensitive effects.
    internal static (bool? SeasonPass, bool? DayPass, bool Unknown, int? Until) CheckCalendar(
        string? seasons, string? condition, string season, int day)
    {
        string[] names = ["spring","summer","fall","winter"];
        var current = Array.FindIndex(names,s=>s.Equals(season,StringComparison.OrdinalIgnoreCase));
        bool? seasonPass = null, dayPass = null;
        bool unknown = false;
        int? until = null;
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var days = new HashSet<int>();
        if (!string.IsNullOrWhiteSpace(seasons))
            allowed.UnionWith(seasons.Split(new[] { ' ', ',' },StringSplitOptions.RemoveEmptyEntries));
        foreach (var clause in (condition ?? "").Split(',',StringSplitOptions.RemoveEmptyEntries))
        {
            var words = clause.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) { if (words.Length>0) unknown=true; continue; }
            if (words[0]=="SEASON" && words.Skip(1).All(w=>names.Contains(w,StringComparer.OrdinalIgnoreCase)))
            {
                if (allowed.Count==0) allowed.UnionWith(words.Skip(1));
                else
                {
                    allowed.IntersectWith(words.Skip(1));
                    if (allowed.Count==0) unknown=true;
                }
            }
            else if (words[0]=="DAY_OF_MONTH" && words.Skip(1).All(w=>int.TryParse(w,out int n)&&n>=1&&n<=28))
            {
                if (days.Count==0) days.UnionWith(words.Skip(1).Select(int.Parse));
                else { days.IntersectWith(words.Skip(1).Select(int.Parse)); if (days.Count==0) unknown=true; }
            }
            else unknown=true;
        }
        if (allowed.Count>0 && current>=0 && allowed.All(w=>names.Contains(w,StringComparer.OrdinalIgnoreCase)))
            seasonPass=allowed.Contains(season);
        else if (allowed.Count>0) unknown=true;
        if (days.Count>0 && day is >= 1 and <= 28) dayPass=days.Contains(day);
        if (!unknown && allowed.Count==1 && days.Count==1 && current>=0 && day is >= 1 and <=28)
        {
            int target=Array.FindIndex(names,s=>allowed.Contains(s));
            if (target>=0) until=(target*28+days.First()-(current*28+day)+112)%112;
        }
        return (seasonPass,dayPass,unknown,until);
    }
}
