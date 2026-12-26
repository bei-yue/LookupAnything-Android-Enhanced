using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.Constants;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.ItemScanning;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Extensions;
using StardewValley.Locations;
using StardewValley.Objects;
using SObject = StardewValley.Object;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;

internal partial class ItemSubject
{
    private ICustomField OwnedLink(Item item)
    {
        // Count and describe the exact same stacks, including the original scanner's exceptions.
        var all = this.GameHelper.GetAllOwnedItems();
        var matches = all.Where(f => this.GameHelper.AreEquivalent(f.Item, item, false)).ToArray();
        int Count(FoundItem f) => f.Item.canStackWith(f.Item) ? f.GetCount() : 1;
        string text = this.GetNumberOwnedText(item, matches.Sum(Count),
            matches.Where(f => this.GameHelper.AreEquivalent(f.Item, item, true)).Sum(Count));

        IEnumerable<ICustomField> Breakdown(QueryPage page)
        {
            var parents = all.ToDictionary(f => f.Item, (IEqualityComparer<Item>)ReferenceEqualityComparer.Instance);
            string Source(FoundItem f)
            {
                string kind = f.Parent switch
                {
                    Farmer => Game1.player.Items.Any(i => ReferenceEquals(i, f.Item)) ? L("背包", "Bag") : L("装备", "Equipped"),
                    Chest c when parents.TryGetValue(c, out var owner) && owner.Parent is Building => L("建筑容器", "Building"),
                    Chest c => c.fridge.Value ? L("冰箱", "Fridge") : L("箱子", "Chest"),
                    SObject obj when ReferenceEquals(obj.heldObject.Value, f.Item) => L("设备内", "Machine"),
                    GameLocation when f.Item.QualifiedItemId == "(O)178" => L("筒仓", "Silo"),
                    GameLocation => L("已放置", "Placed"),
                    _ => L("其他", "Other")
                };
                var path = new List<string>();
                while (f.Parent is Item parent)
                {
                    string name = parent.DisplayName;
                    if (parent is Chest chest)
                    {
                        if (MobileMembers.Read(chest, "playerChoiceColor") is object netColor
                            && MobileMembers.Read(netColor, "Value") is Microsoft.Xna.Framework.Color color && color != Microsoft.Xna.Framework.Color.Black)
                            name += $" #{color.R:X2}{color.G:X2}{color.B:X2}";
                    }
                    path.Add(name);
                    if (!parents.TryGetValue(parent, out var next))
                        break;
                    f = next;
                }
                if (f.Parent is GameLocation location)
                {
                    string where = location.NameOrUniqueName;
                    if (f.Item is SObject o && location.objects.TryGetValue(o.TileLocation, out var placed) && ReferenceEquals(placed, o))
                        where += $" ({o.TileLocation.X},{o.TileLocation.Y})";
                    path.Add(where);
                }
                else if (f.Parent is Building b)
                    path.Add($"{b.buildingType.Value} ({b.tileX.Value},{b.tileY.Value})");
                else if (f.Parent is NPC npc)
                    path.Add(npc.displayName);
                else if (f.Parent is not Farmer)
                    path.Add(L("位置未知", "Unknown location"));
                path.Reverse();
                return string.Join(" › ", path.Prepend(kind));
            }
            var groups = matches.GroupBy(f => (Place: Source(f), f.Item.Quality, Flavor: (f.Item as SObject)?.GetPreservedItemId()));
            return page.List(groups.OrderBy(g => g.Key.Place).ThenBy(g => g.Key.Quality).Select(g =>
            {
                string flavor = g.Key.Flavor == null ? "" : " · " + (ItemRegistry.GetData(g.Key.Flavor)?.DisplayName ?? g.Key.Flavor);
                return new GenericField($"× {g.Sum(Count)}", g.Key.Place + " · " + I18n.For((ItemQuality)g.Key.Quality) + flavor);
            }));
        }
        return new LinkField(I18n.Item_NumberOwned(), text, () => new QueryPage(item.DisplayName, Breakdown, text));
    }

    private IEnumerable<ICustomField> BundleRows(BundleModel bundle)
    {
        var center = Game1.locations.OfType<CommunityCenter>().FirstOrDefault();
        foreach (var slot in bundle.Ingredients)
        {
            string label = center == null || !center.bundles.TryGetValue(bundle.ID, out var progress) || (uint)slot.Index >= progress.Length
                ? "?" : progress[slot.Index] ? L("已交", "Done") : L("未交", "Missing");
            if (slot.ItemId == "-1")
            {
                yield return new GenericField(label, $"{slot.Stack}g");
                continue;
            }
            string amount = $" × {slot.Stack} · ≥ {I18n.For(slot.Quality)}";
            if (int.TryParse(slot.ItemId, out int category) && category < 0)
                yield return new GenericField(label, (this.GameHelper.GetObjectsByCategory(category).FirstOrDefault()?.getCategoryName() ?? slot.ItemId) + amount);
            else if (ItemRegistry.Create(slot.ItemId, allowNull: true) is Item ingredient)
                yield return new LinkField(label, ingredient.DisplayName + amount, () => this.Codex.GetByEntity(ingredient, null));
            else
                yield return new GenericField(label, slot.ItemId + amount);
        }
    }
}
