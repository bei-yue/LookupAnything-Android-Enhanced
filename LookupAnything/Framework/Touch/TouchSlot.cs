using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Android and desktop can expose a grid as a field, property or not at all.
/// Avoid emitting IL references to desktop-only members, even in unreachable branches.</summary>
internal static class MobileMembers
{
    private static readonly Dictionary<(Type, string), MemberInfo?> Members = new();
    public static object? Read(object instance, string name)
    {
        var key = (instance.GetType(), name);
        if (!Members.TryGetValue(key, out var member))
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.IgnoreCase;
            for (Type? t = key.Item1; t != null && member == null; t = t.BaseType)
                member = (MemberInfo?)t.GetField(name, flags) ?? t.GetProperty(name, flags);
            Members[key] = member;
        }
        return member switch
        {
            FieldInfo field => field.GetValue(instance),
            PropertyInfo prop => prop.GetValue(instance),
            _ => null
        };
    }
}

/// <summary>Keep the original grid, item, slot and count to invalidate stale clicks.</summary>
internal readonly record struct TouchSlot(object Grid, object Value, int Index, int Stack = 0, Point? QueryPoint = null)
{
    public bool Same(TouchSlot other) =>
        ReferenceEquals(Grid, other.Grid) && Index == other.Index && Stack == other.Stack
        && (ReferenceEquals(Value, other.Value) || Value is string name && name == other.Value as string);

    // Prefer the game's index for scrollable grids; names on mobile may be
    // blank or refer to the displayed row instead of the backing inventory.
    private static readonly Func<InventoryMenu, int, int, int>? IndexAt = ResolveIndex();

    private static Func<InventoryMenu, int, int, int>? ResolveIndex()
    {
        try
        {
            var method = typeof(InventoryMenu).GetMethod("getInventoryPositionOfClick", new[] { typeof(int), typeof(int) });
            return method?.ReturnType == typeof(int) ? method.CreateDelegate<Func<InventoryMenu, int, int, int>>() : null;
        }
        catch (Exception) { return null; }
    }

    private static TouchSlot? Inventory(InventoryMenu? grid, Point p)
    {
        if (grid?.inventory == null || grid.actualInventory == null)
            return null;
        if (IndexAt != null)
        {
            int position = IndexAt(grid, p.X, p.Y);
            if (position >= 0 && position < grid.actualInventory.Count)
                return grid.actualInventory[position] is Item found ? new(grid, found, position, found.Stack) : null;
        }
        for (int i = 0; i < grid.inventory.Count; i++)
        {
            var button = grid.inventory[i];
            if (button == null || !button.bounds.Contains(p))
                continue;
            // Android inventories can use unnamed buttons. Only infer an index
            // when the entire backing list fits on this grid.
            if (!int.TryParse(button.name, out int index))
            {
                if (grid.actualInventory.Count > grid.inventory.Count)
                    return null;
                index = i;
            }
            if (index >= 0 && index < grid.actualInventory.Count && grid.actualInventory[index] is Item item)
                return new(grid, item, index, item.Stack);
            return null;
        }
        return null;
    }

    private static InventoryMenu? Bag(object page) => MobileMembers.Read(page, "inventory") as InventoryMenu;

    public static TouchSlot? Find(IClickableMenu root, Point p, ModConfig c)
    {
        if (!c.TouchMenus || !c.AndroidMenuDoubleTap)
            return null;
        var page = root is GameMenu game ? game.GetCurrentPage() : root;
        if (page == null)
            return null;
        var child = root.GetChildMenu();
        if (child != null && (child is not InventoryMenu || page is not MenuWithInventory))
            return null;
        var carried = Game1.player.CursorSlotItem;
        switch (page)
        {
            case InventoryPage bag when c.AndroidInventory && carried == null:
                return Inventory(Bag(bag), p) ?? (c.AndroidExtraPages ? Equipment(bag, p) : null);

            case ShopMenu shop when carried == null && MobileMembers.Read(shop, "heldItem") == null:
                if (c.AndroidShop && MobileMembers.Read(shop, "forSaleButtons") is IList buttons
                    && MobileMembers.Read(shop, "forSale") is IList stock
                    && MobileMembers.Read(shop, "currentItemIndex") is int offset)
                {
                    for (int i = 0; i < buttons.Count; i++)
                    {
                        int index = offset + i;
                        if (buttons[i] is ClickableComponent b && b.visible && b.bounds.Contains(p)
                            && index >= 0 && index < stock.Count && stock[index] is Item item)
                            return new(shop, item, index, item.Stack);
                    }
                }
                return c.AndroidSell ? Inventory(Bag(shop), p) : null;

            case TailoringMenu sewing when c.AndroidTailoring && carried == null:
                return Component(sewing.leftIngredientSpot, p) ?? Component(sewing.rightIngredientSpot, p)
                    ?? Component(sewing.craftResultDisplay, p) ?? Inventory(Bag(sewing), p);

            case JunimoNoteMenu note when c.AndroidBundles && carried == null && note.currentPageBundle != null:
                for (int i = 0; i < note.ingredientList.Count && i < note.currentPageBundle.ingredients.Count; i++)
                    if (note.ingredientList[i].bounds.Contains(p))
                        return new(note, note.currentPageBundle, i);
                foreach (var b in note.ingredientSlots)
                    if (Component(b, p) is TouchSlot hit)
                        return hit;
                return Inventory(Bag(note), p);

            case CraftingPage crafting when c.AndroidCrafting && carried == null:
                int current = crafting.currentCraftingPage;
                if (current >= 0 && current < crafting.pagesOfCraftingRecipes.Count)
                    foreach (var entry in crafting.pagesOfCraftingRecipes[current])
                        if (entry.Value != null && entry.Key.bounds.Contains(p))
                            return new(crafting, entry.Value, current);
                return Inventory(Bag(crafting), p);

            case CollectionsPage collection when c.AndroidCollections && carried == null:
                int tab = collection.currentTab;
                if (tab is CollectionsPage.secretNotesTab or CollectionsPage.lettersTab || (tab == CollectionsPage.achievementsTab && !c.AndroidExtraPages))
                    return null;
                foreach (var b in collection.collections[tab][collection.currentPage])
                    if (b.bounds.Contains(p))
                        return tab == CollectionsPage.achievementsTab ? new(b, collection, tab, QueryPoint: p) : new(b, b.name, tab);
                return null;

            case MenuWithInventory container when page is not (TailoringMenu or FieldOfficeMenu):
                // Support derived grab menus and two-grid mobile containers.
                var top = MobileMembers.Read(container, "ItemsToGrabMenu") as InventoryMenu
                    ?? MobileMembers.Read(container, "chestInventory") as InventoryMenu;
                if (top == null && page is not ItemGrabMenu)
                    return null;
                if (!c.AndroidShipping && MobileMembers.Read(container, "shippingBin") is true)
                    return null;
                var bottom = Bag(container);
                if (child != null && child != top && child != bottom)
                    return null;
                TouchSlot? slot = c.AndroidChest ? Inventory(top, p) : null;
                if (slot == null && c.AndroidChestBag)
                    slot = Inventory(bottom, p);
                // A selected item is still in its slot. A detached stack must be
                // left alone so the player's next tap can put it down.
                if (slot is not TouchSlot candidate || (carried != null && !ReferenceEquals(carried, candidate.Value))
                    || (MobileMembers.Read(container, "heldItem") is Item held && !ReferenceEquals(held, candidate.Value)))
                    return null;
                return candidate;
        }
        if (c.AndroidExtraPages && carried == null)
        {
            switch (page)
            {
                case SocialPage social:
                    if (MobileMembers.Read(social, "characterSlots") is IList slots && MobileMembers.Read(social, "SocialEntries") is IList entries)
                        foreach (var component in slots)
                            if (component is ClickableComponent b && b.visible && b.bounds.Contains(p)
                                && (uint)b.myID < entries.Count && entries[b.myID] is object entry && MobileMembers.Read(entry, "Character") is Character person)
                                return new(social, person, b.myID);
                    break;
                case Billboard calendar:
                    if (MobileMembers.Read(calendar, "calendarDays") is IList days)
                        for (int i = 0; i < days.Count; i++)
                            if (days[i] is ClickableComponent day && day.visible && day.bounds.Contains(p))
                                return new(day, calendar, i, QueryPoint: p);
                    break;
                case ProfileMenu profile when profile.isWithinBounds(p.X, p.Y):
                    if (MobileMembers.Read(profile, "Current") is object current && MobileMembers.Read(current, "Character") is Character target)
                        return new(profile, target, 0);
                    break;
                case SkillsPage skills when skills.isWithinBounds(p.X, p.Y):
                    return new(skills, skills, 0, QueryPoint: p);
            }
        }
        return null;
    }

    private static readonly (string Slot, string Worn)[] Wearables =
    [
        ("hat", "hat"), ("shirt", "shirtItem"), ("pants", "pantsItem"),
        ("boots", "boots"), ("leftRing", "leftRing"), ("rightRing", "rightRing")
    ];

    private static TouchSlot? Equipment(InventoryPage page, Point p)
    {
        foreach (var (slot, worn) in Wearables)
        {
            if (MobileMembers.Read(page, slot) is not ClickableComponent button || !button.visible || !button.bounds.Contains(p))
                continue;
            var value = MobileMembers.Read(Game1.player, worn);
            var item = value as Item ?? (value == null ? null : MobileMembers.Read(value, "Value") as Item);
            if (item != null)
                return new(button, item, 0, item.Stack);
        }
        return null;
    }

    private static TouchSlot? Component(ClickableComponent? button, Point p) =>
        button?.item is Item item && button.bounds.Contains(p) ? new(button, item, 0, item.Stack) : null;

    public Item? Resolve()
    {
        switch (Value)
        {
            case Item item: return item;
            case string name: return ItemRegistry.Create(name.Split(' ')[0]);
            case CraftingRecipe recipe: return recipe.createItem();
            case Bundle bundle:
                var ingredient = bundle.ingredients[Index];
                var sample = ItemRegistry.Create(ingredient.id, ingredient.stack);
                sample.Quality = ingredient.quality;
                return sample;
            default: return null;
        }
    }
}
