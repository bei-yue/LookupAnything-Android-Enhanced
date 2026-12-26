// Feed a known location and fish data to the real water page without running game code.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups.Tiles;
using Pathoschild.Stardew.LookupAnything.Framework.Models.FishData;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.ItemTypeDefinitions;

namespace Pathoschild.Stardew.Common { static class CommonHelper { public static string FormatTime(int time) => time.ToString(); } }
namespace StardewValley.Locations { static class MineShaft { public static bool IsGeneratedLevel(string id) => id.StartsWith("UndergroundMine"); } }
namespace StardewValley.ItemTypeDefinitions
{
    internal record ParsedItemData(string QualifiedItemId)
    {
        public string ObjectType => QualifiedItemId == "stone" ? "Stone" : "Fish";
        public string DisplayName => QualifiedItemId;
    }
}
namespace StardewValley.GameData.Locations
{
    public class SpawnFishData(string id)
    {
        public string ItemId = id;
        public string? FishAreaId, Condition, PerItemCondition;
        public Season? Season;
        public Zone? BobberPosition, PlayerPosition;
        public int MinFishingLevel, CatchLimit = -1, MinDistanceFromShore, MaxDistanceFromShore = -1;
        public bool IgnoreFishDataRequirements, RequireMagicBait;
    }
    public record Zone(bool Match) { public bool Contains(Vector2 position) => Match; }
}
namespace StardewValley
{
    public partial class GameLocation
    {
        public string Name = "Lake";
        public List<SpawnFishData> Fish = [];
        public GameLocation GetData() => this;
        public bool TryGetFishAreaForTile(Vector2 tile, out string area, out int unused) { area="North"; unused=0; return true; }
    }
    public partial class Player
    {
        public Vector2 TilePoint;
        public int FishingLevel = 5;
        public Player team => this;
        public bool SpecialOrderRuleActive(string key) => false;
    }
    public static partial class Game1
    {
        public static Season season = Season.Spring;
        public static string currentSeason = "spring";
        public static bool Rain;
        public static bool IsRainingHere() => Rain;
        public static int timeOfDay = 800;
    }
    public static partial class ItemRegistry
    {
        internal static ParsedItemData GetData(string id) => new(id);
        public static Item Create(string id, bool allowNull) => new() { DisplayName=id };
    }
    internal static class GameStateQuery
    {
        internal static string[] SeasonQueryKeys = ["SEASON"];
        internal static IEnumerable<(string[] Query, bool Negated)> Parse(string rule)
        {
            yield return (rule.TrimStart('!').Split(' '), rule.StartsWith("!"));
        }
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework
{
    internal partial class GameHelper
    {
        public GameHelper Metadata => this;
        public GameHelper DataParser => this;
        public Dictionary<string,FishSpawnData> CustomFishSpawnRules = new();
        public IEnumerable<string> GetItemIds(SpawnFishData data) => [data.ItemId];
        public string GetLocationDisplayName(GameLocation location, string area) => location.Name + " " + area;
        public string TranslateSeason(string season) => season;
        public Func<ParsedItemData,FishSpawnData> CreateFishLookup() => data =>
            CustomFishSpawnRules.GetValueOrDefault(data.QualifiedItemId) ??
            new(data,[],[new(600,900)],data.QualifiedItemId=="rain" ? FishSpawnWeather.Rainy : FishSpawnWeather.Both,0,false,false);
    }
    internal static partial class I18n
    {
        public static string Stringify(StardewModdingAPI.Utilities.SDate input) => input.ToString();
        public static string Item_UncaughtFish(int count) => count.ToString();
        public static string Item_FishSpawnRules_MinFishingLevel(int level) => "level " + level;
        public static string Item_FishSpawnRules_ExtendedFamilyQuestActive() => "quest";
        public static string Item_FishSpawnRules_WeatherSunny() => "dry";
        public static string Item_FishSpawnRules_WeatherRainy() => "rainy";
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups { internal partial class ISubjectRegistry {} }
namespace Pathoschild.Stardew.LookupAnything.Framework.Fields
{
    internal class ItemIconField : GenericField
    {
        public readonly string Id;
        public readonly Item Target;
        public ItemIconField(GameHelper helper,string label, Item sample, ISubjectRegistry registry,string description)
            :base(label,description) { Id=sample.DisplayName; Target=sample; }
    }
    internal static class FishSpawnRulesField
    {
        public static bool HasPlayerCaughtFish(ParsedItemData item) => item.QualifiedItemId=="caught";
        public static ICustomField In(this ICustomField field,DetailGroup group) { ((GenericField)field).Section=group; return field; }
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Tiles
{
    internal class TileSubject(GameHelper helper,ModConfig config,GameLocation location,Vector2 tile,bool raw)
    {
        protected readonly GameHelper GameHelper=helper;
        protected readonly GameLocation Location=location;
        protected readonly ModConfig Config=config;
        protected readonly Vector2 Position=tile;
        protected readonly bool ShowRawTileInfo=raw;
        public string? Name, Description, Type;
        public virtual IEnumerable<ICustomField> GetData() => [new GenericField("raw","map")];
    }
}
internal static class WaterTests
{
    public static void Run(Action<bool,string> check)
    {
        var helper = new GameHelper();
        var config = new ModConfig();
        var lake = new GameLocation { Fish = [
            new("stone"), new("wrong"){FishAreaId="South"}, new("far"){BobberPosition=new(false)}, new("bank"){PlayerPosition=new(false)},
            new("caught"){CatchLimit=1}, new("rain"), new("easy"){FishAreaId="North"},
            new("hard"){MinFishingLevel=8}, new("hard"){Season=Season.Winter}, new("pair"){Season=Season.Fall}, new("pair"),
            new("unknown"){Condition="OTHER FLAG"}, new("depth"){MinDistanceFromShore=3},
            new("special"){RequireMagicBait=true}, new("season"){Condition="!SEASON spring"},
            new("quest"){Condition="PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current LEGENDARY_FAMILY"},
            new("unlimited"){IgnoreFishDataRequirements=true}
        ] };
        WaterSubject Page(bool raw=false) => new(helper,config,lake,new(3,4),raw,new());
        Dictionary<string,DetailGroup> ListFish() => Page().GetData().OfType<ItemIconField>().ToDictionary(f=>f.Id,f=>f.Section);
        var page = Page();
        var rows = page.GetData().Cast<GenericField>().ToArray();
        var fish = ListFish();
        check(page.Name=="Lake North" && rows.All(r=>r.Section!=DetailGroup.Raw),"water snapshot uses tapped area without raw inspector");
        check(Page(true).GetData().Cast<GenericField>().Count(f=>f.Section==DetailGroup.Raw)==1,"optional raw rows appended once");
        check(!fish.Keys.Intersect(["stone","wrong","far","bank"]).Any(),"water page excludes non-fish, incorrect area, bobber or standing position");
        check(fish["hard"]==DetailGroup.Unmet && fish["pair"]==DetailGroup.Available,"alternate seasons do not bypass current level requirement; deduplicated valid alternative");
        check(fish["unknown"]==DetailGroup.Uncertain && fish["depth"]==DetailGroup.Uncertain && fish["special"]==DetailGroup.Uncertain,"special script, depth and bait not promised");
        check(fish["season"]==DetailGroup.Seasonal && fish["quest"]==DetailGroup.Unmet && fish["caught"]==DetailGroup.Unmet,"negated season, inactive quest and previously caught unique fish");
        check(fish["rain"]==DetailGroup.Unmet && fish["easy"]==DetailGroup.Available && rows.OfType<ItemIconField>().First().Section==DetailGroup.Available,"dry weather and eligible fish first");
        Game1.Rain = true;
        check(ListFish()["rain"]==DetailGroup.Available,"reopening after rain updates status");
        Game1.timeOfDay = 900;
        fish = ListFish();
        check(fish["easy"]==DetailGroup.Unmet && fish["unlimited"]==DetailGroup.Available,"end time exclusive with per-rule ignore flag");
        config.ShowUncaughtFishSpawnRules=false;
        rows=Page().GetData().Cast<GenericField>().ToArray();
        check(rows.OfType<ItemIconField>().Single().Id=="caught" && rows.Any(r=>r.Text==(fish.Count-1).ToString()),"hidden uncaught fish show only deduplicated count");
        config.ShowUncaughtFishSpawnRules=true;
        lake.Fish.Clear();
        check(Page().GetData().OfType<GenericField>().Any(f=>f.Label=="提示"),"water page explains empty records");
        lake.Name="UndergroundMine60";
        helper.CustomFishSpawnRules["mine"] = new(new("mine"),[new("UndergroundMine","60",new[]{"spring"})],[],FishSpawnWeather.Both,0,false,false);
        check(ListFish().ContainsKey("mine"),"mine metadata matches floor");
        lake.Name="UndergroundMine20";
        check(!ListFish().ContainsKey("mine"),"other mine floors excluded");
    }
}
