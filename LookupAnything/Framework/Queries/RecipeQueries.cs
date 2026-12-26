using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using StardewValley.Objects;
using Pathoschild.Stardew.LookupAnything.Framework.Constants;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;

internal partial class ItemSubject
{
    private bool VisibleRecipe(RecipeModel r) => (this.ShowUnknownRecipes || r.IsKnown())
        && (this.ShowInvalidRecipes || r.OutputQualifiedItemId == null || ItemRegistry.Exists(r.OutputQualifiedItemId)
            || r.OutputQualifiedItemId == DataParser.ComplexRecipeId);

    private IEnumerable<ICustomField> RecipeLinks(IEnumerable<RecipeModel> recipes)
    {
        foreach (var r in recipes.Distinct().Where(this.VisibleRecipe))
        {
            string name = (r.OutputQualifiedItemId == null ? null : ItemRegistry.GetData(r.OutputQualifiedItemId)?.DisplayName)
                ?? r.SpecialOutput?.DisplayText ?? r.Key ?? I18n.Item_RecipesForMachine_TooComplex();
            string title = r.DisplayType + " · " + name;
            yield return new LinkField(r.IsKnown() ? "›" : "?", title + " × " + r.MinOutput,
                () => new QueryPage(title, _ => this.RecipeRows(r, r.Ingredients.FirstOrDefault()?.Matches(this.Target) == true ? this.Target : null)));
        }
    }

    private IEnumerable<ICustomField> RecipeRows(RecipeModel r, Item? input)
    {
        if (r.MachineId != null && ItemRegistry.Create(r.MachineId, allowNull: true) is Item machine)
            yield return new LinkField(L("设备", "Machine"), machine.DisplayName, () => this.Codex.GetByEntity(machine, null));
        foreach (var slot in r.Ingredients)
        {
            string label = L("材料", "Input");
            if (slot.InputId == null || slot.InputId.StartsWith('-') || slot.InputContextTags.Length > 0)
                yield return new LinkField(label, Requirement(slot), () => this.Materials(r, slot));
            else if (ItemRegistry.Create(slot.InputId, allowNull: true) is Item material)
                yield return new LinkField(label, Requirement(slot), () => this.Codex.GetByEntity(material, null));
            else
                yield return new GenericField(label, Requirement(slot));
        }
        if (r.GoldPrice > 0)
            yield return new GenericField(L("费用", "Cost"), $"{r.GoldPrice}g");
        if (r.Conditions.Length > 0)
            yield return new GenericField(L("未核验条件", "Unchecked"), string.Join(" · ", r.Conditions));
        Item? product = r.TryCreateItem(input?.getOne());
        if (product == null || r.OutputQualifiedItemId == DataParser.ComplexRecipeId)
        {
            yield return new GenericField(L("产物", "Output"), I18n.Item_RecipesForMachine_TooComplex());
            yield break;
        }
        string quantity = r.MinOutput == r.MaxOutput ? r.MinOutput.ToString() : $"{r.MinOutput}–{r.MaxOutput}";
        yield return new LinkField(L("可能产物", "Possible"), product.DisplayName + " × " + quantity, () => this.Codex.GetByEntity(product, null));
        if (r.ShareGroups is int groups)
            yield return new GenericField(L("等权估算", "Est. share"), $"100% ÷ {groups} ÷ {r.ShareResults} ≈ {QueryMath.Percent(r.OutputChance)}"
                + L("。按候选组数及组内结果数均分，不代表实际触发率。", ". Equal shares across groups and results, not trigger odds."));
        else if (r.OutputChance < 100)
            yield return new GenericField(L("配方标注", "Listed odds"), QueryMath.Percent(r.OutputChance));
        else if (r.Type == RecipeType.MachineInput)
            yield return new GenericField(L("触发概率", "Trigger odds"), L("规则未提供，未知", "Unknown"));
        if (input != null && r.Type == RecipeType.MachineInput && r.Ingredients.Length > 0)
        {
            var sample = product.getOne();
            if (r.Quality is >= 0 && !ReferenceEquals(sample, input) && !ReferenceEquals(sample, product))
                sample.Quality = r.Quality.Value;
            int price = this.GetRawSalePrice(sample), cost = this.GetRawSalePrice(input), need = Math.Max(1, r.Ingredients[0].Count);
            long delta = QueryMath.Total(price, r.MinOutput) - QueryMath.Total(cost, need);
            yield return new GenericField(L("样品价差", "Sample Δ"), $"{price}g × {r.MinOutput} − {cost}g × {need} = {delta}g"
                + L("。按最少产量和主料售价，未扣辅料、时间或失败成本。动态产物实际价格未知。", ". Minimum yield vs main input only. Excludes fuel, time and failure. Dynamic prices unknown."));
        }
    }

    private QueryPage MachineInputs(RecipeModel[] recipes)
    {
        bool bagOnly = true;
        var inputs = this.GameHelper.GetAllOwnedItems().Where(f => f.Parent is Chest || Game1.player.Items.Any(i => ReferenceEquals(i, f.Item)))
            .GroupBy(f => (f.Item.QualifiedItemId, f.Item.Quality, f.Item.Name))
            .Select(g => (Item: g.First().Item, Bag: g.Where(f => f.Parent is Farmer).Sum(f => f.GetCount()), Total: g.Sum(f => f.GetCount())))
            .ToArray();
        IEnumerable<ICustomField> Results()
        {
            foreach (var entry in inputs)
            {
                int count = bagOnly ? entry.Bag : entry.Total;
                if (count < 1)
                    continue;
                foreach (var r in recipes)
                {
                    if (r.Ingredients.FirstOrDefault() is not { } slot || !slot.Matches(entry.Item)
                        || r.ExceptIngredients.Any(e => e.Matches(entry.Item)))
                        continue;
                    string output = r.OutputQualifiedItemId == null ? "?" : ItemRegistry.GetData(r.OutputQualifiedItemId)?.DisplayName ?? "?";
                    yield return new LinkField($"{count}/{Math.Max(1, slot.Count)}", entry.Item.DisplayName + " · " + I18n.For((ItemQuality)entry.Item.Quality) + " → " + output,
                        () => new QueryPage(entry.Item.DisplayName, _ => this.RecipeRows(r, entry.Item)));
                }
            }
        }
        IEnumerable<ICustomField> Render(QueryPage page)
        {
            yield return page.Toggle(L("范围", "Scope"), bagOnly ? L("背包", "Bag") : L("背包和箱子", "Bag and chests"), () => bagOnly = !bagOnly);
            foreach (var row in page.List(Results()))
                yield return row;
        }
        return new QueryPage(this.Name, Render, L("持有量 / 主料需要量。仅核对主料，点开核对辅料、条件和样品价差。", "Stock / main input needed. Open to inspect extra requirements and sample prices."));
    }
}
