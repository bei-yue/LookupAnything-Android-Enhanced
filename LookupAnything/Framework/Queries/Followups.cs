using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Constants;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items
{
    internal partial class ItemSubject
    {
        private QueryPage TodayGifts(IDictionary<GiftTaste, GiftTasteModel[]> tastes)
        {
            IEnumerable<ICustomField> Links()
            {
                foreach (var entry in tastes.Values.SelectMany(t => t))
                {
                    if (!this.ShowGiftTastes.Includes(entry.Taste) || (!this.ShowUnknownGiftTastes && !entry.IsRevealed))
                        continue;
                    var npc = entry.Villager;
                    if (!Game1.player.friendshipData.TryGetValue(npc.Name, out var data))
                        continue;
                    var f = this.GameHelper.GetFriendshipForVillager(Game1.player, npc, data);
                    bool birthday = npc.Birthday_Day == Game1.dayOfMonth && npc.Birthday_Season == Game1.currentSeason;
                    if (f.GiftsToday > 0 || (!birthday && !f.IsSpouse && !f.IsHousemate && f.GiftsThisWeek >= NPC.maxGiftsPerWeek))
                        continue;
                    yield return new LinkField(ModGiftTasteConfig.Title(entry.Taste),
                        $"{npc.displayName} ({npc.Name}) · " + (birthday ? I18n.Npc_Birthday() : $"{f.GiftsThisWeek}/{NPC.maxGiftsPerWeek}"),
                        () => this.Codex.GetByEntity(npc, npc.currentLocation));
                }
            }
            return new QueryPage(this.Name, p => p.List(Links()), L("只核对今日、每周次数和生日例外，特殊剧情和人物状态仍可能阻止送礼。", "Checks daily and weekly quotas and birthdays only. Special events may prevent gifts."));
        }

        private QueryPage OtherFish(ParsedItemData fish)
        {
            bool now = false;
            var lookup = this.GameHelper.CreateFishLookup();
            var locations = lookup(fish).Locations;
            var results = new Lazy<List<(Item Fish, string Places, bool Now)>>(() =>
            {
                var list = new List<(Item, string, bool)>();
                if (locations == null)
                    return list;
                foreach (var candidate in this.GameHelper.ObjectSamples().Where(i => i.Category == SObject.FishCategory && i.QualifiedItemId != fish.QualifiedItemId).DistinctBy(i => i.QualifiedItemId))
                {
                    var data = ItemRegistry.GetData(candidate.QualifiedItemId);
                    if (data == null || (!this.ShowUncaughtFishSpawnRules && !FishSpawnRulesField.HasPlayerCaughtFish(data)))
                        continue;
                    var rules = lookup(data);
                    var common = rules.Locations?.Where(a => locations.Any(b => b.LocationId == a.LocationId && b.Area == a.Area)).ToArray();
                    if (common is not { Length: > 0 })
                        continue;
                    bool here = common.Any(l => l.MatchesLocation(Game1.currentLocation.Name) && l.Seasons.Contains(Game1.currentSeason));
                    list.Add((candidate, string.Join(" / ", common.Select(this.GameHelper.GetLocationDisplayName).Distinct()),
                        here && FishSpawnRulesField.GetConditions(this.GameHelper, data, rules).All(c => c.IsChecked)));
                }
                return list;
            });
            IEnumerable<ICustomField> Render(QueryPage p)
            {
                yield return p.Toggle(L("范围", "Scope"), now ? L("此地图 · 已知条件符合", "Here · known checks pass") : L("所有同水域", "All shared waters"), () => now = !now);
                foreach (var row in p.List(results.Value.Where(r => !now || r.Now).Select(r =>
                    new LinkField("›", r.Fish.DisplayName + " · " + r.Places, () => this.Codex.GetByEntity(r.Fish, null)))))
                    yield return row;
            }
            return new QueryPage(fish.DisplayName, Render, L("按相同地图和水域编号匹配。点鱼查看原条件。未确认抛竿位置、鱼饵或脚本限制。", "Matches map and area ID. Open a fish for its conditions. Cast tile, bait and scripts unchecked."));
        }
    }
}

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Characters
{
    internal partial class CharacterSubject
    {
        private QueryPage GiftIdeas(NPC npc, IDictionary<GiftTaste, GiftTasteModel[]> tastes, IDictionary<string, bool> owned)
        {
            string[] modes = [L("背包最爱", "Bag favorites"), L("低售价优先", "Cheapest first"), L("已学会且背包材料足够", "Learned with bag materials"), L("共同喜好", "Shared favorites"), L("当季可种植", "Seasonal crops")];
            int mode = 0;
            bool Visible(GiftTasteModel e) => (this.ShowUnknownGiftTastes || e.IsRevealed)
                && e.Taste is GiftTaste.Like or GiftTaste.Love && this.ShowGiftTastes.Includes(e.Taste);
            var gifts = tastes.Values.SelectMany(v => v).Where(e => Visible(e) && (this.ShowUnownedGifts || owned.ContainsKey(e.Item.QualifiedItemId))).ToArray();
            var known = new Lazy<ILookup<string?, RecipeModel>>(() => this.GameHelper.GetRecipes()
                .Where(r => r.Type is RecipeType.Cooking or RecipeType.Crafting && r.IsKnown()).ToLookup(r => r.OutputQualifiedItemId));
            IEnumerable<ICustomField> Links()
            {
                var candidates = mode == 1 ? gifts.OrderBy(e => (e.Item as SObject)?.sellToStorePrice() ?? int.MaxValue).AsEnumerable() : gifts;
                foreach (var gift in candidates)
                {
                    var item = gift.Item;
                    string? reason = null;
                    switch (mode)
                    {
                        case 0:
                            if (gift.Taste == GiftTaste.Love && Game1.player.Items.Any(i => i?.QualifiedItemId == item.QualifiedItemId))
                                reason = L("背包", "Bag");
                            break;
                        case 1:
                            if (item is SObject o && o.sellToStorePrice() > 0)
                                reason = $"{o.sellToStorePrice()}g";
                            break;
                        case 2:
                            var recipe = known.Value[item.QualifiedItemId].FirstOrDefault(r => ItemSubject.BagCovers(r) == true);
                            reason = recipe?.DisplayType;
                            break;
                        case 3:
                            var names = this.GameHelper.GetGiftTastes(item).Where(e => e.Villager.Name != npc.Name && Visible(e)).Select(e => e.Villager.displayName).ToArray();
                            if (names.Length > 0)
                                reason = string.Join("、", names);
                            break;
                        case 4:
                            var seed = Game1.cropData.FirstOrDefault(p => p.Value.HarvestItemId == item.ItemId && p.Value.Seasons.Contains(Game1.season));
                            if (seed.Key != null)
                                reason = ItemRegistry.GetData(seed.Key)?.DisplayName;
                            break;
                    }
                    if (reason != null)
                        yield return new LinkField(ModGiftTasteConfig.Title(gift.Taste), item.DisplayName + " · " + reason, () => this.Codex.GetByEntity(item, null));
                }
            }
            IEnumerable<ICustomField> Render(QueryPage page)
            {
                yield return page.Toggle(L("切换", "Mode"), modes[mode], () => mode = (mode + 1) % modes.Length);
                foreach (var row in page.List(Links()))
                    yield return row;
            }
            return new QueryPage(npc.displayName, Render, L("按已允许显示的喜好筛选。售价为样品卖价。未核验厨房、种子供应和季末余量。", "Uses visible tastes and sample sell prices. Kitchen access, seed supply and crop deadlines unchecked."));
        }
    }
}
