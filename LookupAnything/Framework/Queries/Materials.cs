using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.Constants;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Locations;
using StardewValley.Objects;
using SObject = StardewValley.Object;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;

internal partial class ItemSubject
{
    internal static bool? BagCovers(RecipeModel recipe)
    {
        if (!QueryMath.CanCheckBag(recipe.Type is RecipeType.Cooking or RecipeType.Crafting, recipe.Conditions.Length,
                recipe.Ingredients.Length, recipe.Ingredients.Any(i => i.Count <= 0 || i.InputId == null)))
            return null;
        var items = Game1.player.Items.Where(i => i is SObject && !recipe.ExceptIngredients.Any(e => e.Matches(i))).ToArray();
        if (items.Length > 256)
            return null;
        return QueryMath.Covers(items.Select(i => i.Stack).ToArray(), recipe.Ingredients.Select(i => i.Count).ToArray(),
            (i, j) => recipe.Ingredients[j].Matches(items[i]));
    }

    private static string Requirement(RecipeIngredientModel slot)
    {
        var sample = slot.InputId == null || slot.InputId.StartsWith('-') ? null : ItemRegistry.GetData(slot.InputId);
        return (sample?.DisplayName ?? slot.InputId ?? "") + " " + string.Join(" + ", slot.InputContextTags) + $" × {slot.Count}";
    }

    private QueryPage Materials(RecipeModel recipe, RecipeIngredientModel slot)
    {
        // Deferred until the first tap, never during the recipe table draw.
        int scope = 0, excluded = 0;
        bool protectBundles = false, protectShipping = false, sort = false;
        string[] scopes = [L("全部候选", "Catalog"), L("背包", "Bag"), L("已拥有", "Owned")];
        int[] qualities = [-1, 0, 1, 2, 4];
        bool Matches(Item i) => slot.Matches(i) && !recipe.ExceptIngredients.Any(e => e.Matches(i));
        var owned = this.GameHelper.GetAllOwnedItems().Where(f => Matches(f.Item)).ToArray();
        var rows = owned.GroupBy(f => (f.Item.QualifiedItemId, f.Item.Quality, (f.Item as SObject)?.GetPreservedItemId(), Price: this.GetRawSalePrice(f.Item)))
            .Select(g => (Item: g.First().Item, Bag: g.Where(f => Game1.player.Items.Any(i => ReferenceEquals(i, f.Item))).Sum(f => f.GetCount()),
                Total: g.Sum(f => f.GetCount()), g.Key.Price)).ToList();
        var seen = rows.Select(r => r.Item.QualifiedItemId).ToHashSet();
        foreach (var item in this.GameHelper.ObjectSamples().Where(i => !seen.Contains(i.QualifiedItemId) && Matches(i)))
            if (seen.Add(item.QualifiedItemId))
                rows.Add((item, 0, 0, this.GetRawSalePrice(item)));

        var shipping = new Lazy<HashSet<string>>(() => this.GameHelper.GetFullShipmentAchievementItems().Where(p => !p.Value).Select(p => p.Key).ToHashSet());
        var missing = new Lazy<BundleIngredientModel[]>(() => this.RemainingBundleSlots().ToArray());
        var availability = BagCovers(recipe);
        string reason = Requirement(slot);
        if (int.TryParse(slot.InputId, out int category) && category < 0 && rows.Count > 0)
            reason = rows[0].Item.getCategoryName() + " " + reason;
        string On(bool value) => value ? L("已开启", "On") : L("已关闭", "Off");
        IEnumerable<ICustomField> Render(QueryPage page)
        {
            yield return page.Toggle(L("范围", "Scope"), scopes[scope], () => scope = (scope + 1) % scopes.Length);
            yield return page.Toggle(L("排序", "Order"), sort ? L("单价从低到高", "Price ↑") : L("名称", "Name"), () => sort = !sort);
            yield return page.Toggle(L("排除品质", "Exclude"), excluded == 0 ? L("无", "None") : I18n.For((ItemQuality)qualities[excluded]), () => excluded = (excluded + 1) % qualities.Length);
            yield return page.Toggle(L("保留献祭", "Save bundles"), On(protectBundles), () => protectBundles = !protectBundles);
            yield return page.Toggle(L("保留出货", "Save shipping"), On(protectShipping), () => protectShipping = !protectShipping);
            yield return new GenericField(L("整份材料", "All inputs"), availability switch
            {
                true => L("未筛选的背包材料足够", "Enough in unfiltered bag"),
                false => L("未筛选的背包材料不足", "Not enough in unfiltered bag"),
                _ => L("有额外规则，无法判断", "Special rules, unknown")
            });
            var filtered = rows.Where(r => (scope == 0 || (scope == 1 ? r.Bag : r.Total) > 0)
                && r.Item.Quality != qualities[excluded]
                && !(protectShipping && shipping.Value.Contains(r.Item.QualifiedItemId))
                && !(protectBundles && missing.Value.Any(i => (int)i.Quality <= r.Item.Quality
                    && (ItemRegistry.HasItemId(r.Item, i.ItemId) || i.ItemId == r.Item.Category.ToString()))));
            foreach (var field in page.List(filtered.OrderBy(r => sort ? r.Price : 0).ThenBy(r => r.Item.DisplayName)
                .Select(r => new LinkField($"{r.Price}g", r.Item.DisplayName + " · " + I18n.For((ItemQuality)r.Item.Quality)
                    + L($" · 背包 {r.Bag} / 持有 {r.Total}", $" · bag {r.Bag} / owned {r.Total}"),
                    () => r.Total > 0 && this.Codex is TargetFactory f ? f.Items.FromSlot(r.Item, true) : this.Codex.GetByEntity(r.Item, null)))))
                yield return field;
        }
        return new QueryPage(recipe.DisplayType + " · " + (recipe.Key ?? this.Name), Render,
            L("匹配要求 ", "Matches ") + reason + L("。持有包括非随身物品，零库存显示样品价。筛选只影响本页。", ". Owned includes remote stock. Sample prices for unowned items. Filters only affect this page."));
    }

    private IEnumerable<BundleIngredientModel> RemainingBundleSlots()
    {
        var center = Game1.locations.OfType<CommunityCenter>().FirstOrDefault();
        if (center == null || Game1.player.hasOrWillReceiveMail(Constant.MailLetters.JojaMember))
            yield break;
        foreach (var bundle in this.GameHelper.GetBundleData())
        {
            if (!center.bundles.ContainsKey(bundle.ID))
                continue;
            try { if (center.isBundleComplete(bundle.ID)) continue; }
            catch { continue; }
            foreach (var slot in bundle.Ingredients)
                if (slot.ItemId != "-1" && this.IsIngredientNeeded(bundle, slot))
                    yield return slot;
        }
    }
}
