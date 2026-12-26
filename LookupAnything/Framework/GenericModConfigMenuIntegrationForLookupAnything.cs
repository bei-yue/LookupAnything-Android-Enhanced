using System.Linq;
using Pathoschild.Stardew.Common.Integrations.GenericModConfigMenu;
using Pathoschild.Stardew.LookupAnything.Framework.Themes;
using StardewModdingAPI;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Registers the mod configuration with Generic Mod Config Menu.</summary>
internal class GenericModConfigMenuIntegrationForLookupAnything : IGenericModConfigMenuIntegrationFor<ModConfig>
{
    /*********
    ** Fields
    *********/
    /// <summary>Manages the theme for the menu appearance.</summary>
    private readonly ThemeManager Theme;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="theme">Manages the theme for the menu appearance.</param>
    public GenericModConfigMenuIntegrationForLookupAnything(ThemeManager theme)
    {
        this.Theme = theme;
    }

    /// <inheritdoc />
    public void Register(GenericModConfigMenuIntegration<ModConfig> menu, IMonitor monitor)
    {
        bool isAndroid = StardewModdingAPI.Constants.TargetPlatform == GamePlatform.Android;

        menu.Register();
        if (isAndroid)
        {
            menu.AddCheckbox(I18n.Touch_Master, I18n.Touch_Hint, c => c.ToggleLookupOnDoubleTap, (c, v) => c.ToggleLookupOnDoubleTap = v);
            menu.AddCheckbox(I18n.Touch_PauseTime, I18n.Touch_PauseTimeHint, c => c.PauseTimeDuringLookup, (c, v) => c.PauseTimeDuringLookup = v);
            menu.AddDropdown(I18n.Touch_Mode, I18n.Touch_Hint, c => c.AndroidMode, (c, v) => c.AndroidMode = v,
                ["Manual", "All", "Menus", "World", "Off"], mode => mode switch
                {
                    "All" => I18n.Touch_All(),
                    "Menus" => I18n.Touch_Menus(),
                    "World" => I18n.Touch_WorldOnly(),
                    "Off" => I18n.Touch_Off(),
                    _ => I18n.Touch_Manual()
                });
            menu.PageLink("touch-Lens", I18n.Touch_Lens);
            menu.PageLink("touch-Guard", I18n.Touch_Guard);
            menu.PageLink("touch-Slots", I18n.Touch_Slots);
            menu.PageLink("touch-World", I18n.Touch_World);
            menu.PageLink("touch-Details", I18n.Touch_Details);
        }

        menu

            // appearance
            .AddSectionTitle(I18n.Config_Title_Appearance)
            .AddDropdown(
                name: I18n.Config_Theme_Name,
                tooltip: I18n.Config_Theme_Desc,
                get: config => config.ThemeId,
                set: (config, value) =>
                {
                    config.ThemeId = value;
                    this.Theme.SetCurrentTheme(value);
                },
                allowedValues: this.Theme.GetAvailableThemeIds().ToArray(),
                formatAllowedValue: this.Theme.GetDisplayName
            )
            .AddCheckbox(
                name: I18n.Config_ForceFullScreen_Name,
                tooltip: I18n.Config_ForceFullScreen_Desc,
                get: config => config.ForceFullScreen,
                set: (config, value) => config.ForceFullScreen = value
            )

            // progression mode
            .AddSectionTitle(I18n.Config_Title_Progression)
            .AddCheckbox(
                name: I18n.Config_Progression_ShowUncaughtFishSpawnRules_Name,
                tooltip: I18n.Config_Progression_ShowUncaughtFishSpawnRules_Desc,
                get: config => config.ShowUncaughtFishSpawnRules,
                set: (config, value) => config.ShowUncaughtFishSpawnRules = value
            )
            .AddCheckbox(
                name: I18n.Config_Progression_ShowUnknownGiftTastes_Name,
                tooltip: I18n.Config_Progression_ShowUnknownGiftTastes_Desc,
                get: config => config.ShowUnknownGiftTastes,
                set: (config, value) => config.ShowUnknownGiftTastes = value
            )
            .AddCheckbox(
                name: I18n.Config_Progression_ShowUnknownRecipes_Name,
                tooltip: I18n.Config_Progression_ShowUnknownRecipes_Desc,
                get: config => config.ShowUnknownRecipes,
                set: (config, value) => config.ShowUnknownRecipes = value
            )
            .AddCheckbox(
                name: I18n.Config_Progression_ShowPuzzleSolutions_Name,
                tooltip: I18n.Config_Progression_ShowPuzzleSolutions_Desc,
                get: config => config.ShowPuzzleSolutions,
                set: (config, value) => config.ShowPuzzleSolutions = value
            )

            // gift tastes
            .AddSectionTitle(I18n.Config_Title_GiftTastes)
            .AddCheckbox(
                name: I18n.Config_ShowGiftTastes_Loved_Name,
                tooltip: I18n.Config_ShowGiftTastes_Loved_Desc,
                get: config => config.ShowGiftTastes.Loved,
                set: (config, value) => config.ShowGiftTastes.Loved = value
            )
            .AddCheckbox(
                name: I18n.Config_ShowGiftTastes_Liked_Name,
                tooltip: I18n.Config_ShowGiftTastes_Liked_Desc,
                get: config => config.ShowGiftTastes.Liked,
                set: (config, value) => config.ShowGiftTastes.Liked = value
            )
            .AddCheckbox(
                name: I18n.Config_ShowGiftTastes_Neutral_Name,
                tooltip: I18n.Config_ShowGiftTastes_Neutral_Desc,
                get: config => config.ShowGiftTastes.Neutral,
                set: (config, value) => config.ShowGiftTastes.Neutral = value
            )
            .AddCheckbox(
                name: I18n.Config_ShowGiftTastes_Disliked_Name,
                tooltip: I18n.Config_ShowGiftTastes_Disliked_Desc,
                get: config => config.ShowGiftTastes.Disliked,
                set: (config, value) => config.ShowGiftTastes.Disliked = value
            )
            .AddCheckbox(
                name: I18n.Config_ShowGiftTastes_Hated_Name,
                tooltip: I18n.Config_ShowGiftTastes_Hated_Desc,
                get: config => config.ShowGiftTastes.Hated,
                set: (config, value) => config.ShowGiftTastes.Hated = value
            )
            .AddCheckbox(
                name: I18n.Config_ShowUnownedGifts_Name,
                tooltip: I18n.Config_ShowUnownedGifts_Desc,
                get: config => config.ShowUnownedGifts,
                set: (config, value) => config.ShowUnownedGifts = value
            )
            .AddCheckbox(
                name: I18n.Config_HighlightUnrevealedGiftTastes_Name,
                tooltip: I18n.Config_HighlightUnrevealedGiftTastes_Desc,
                get: config => config.HighlightUnrevealedGiftTastes,
                set: (config, value) => config.HighlightUnrevealedGiftTastes = value
            )

            // collapse fields
            .AddSectionTitle(I18n.Config_Title_CollapseFields)
            .AddCheckbox(
                name: I18n.Config_CollapseFields_Enabled_Name,
                tooltip: I18n.Config_CollapseFields_Enabled_Desc,
                get: config => config.CollapseLargeFields.Enabled,
                set: (config, value) => config.CollapseLargeFields.Enabled = value
            )
            .AddNumberField(
                name: I18n.Config_CollapseFields_BuildingRecipes_Name,
                tooltip: I18n.Config_CollapseFields_Any_Desc,
                get: config => config.CollapseLargeFields.BuildingRecipes,
                set: (config, value) => config.CollapseLargeFields.BuildingRecipes = value,
                min: 1,
                max: 1000
            )
            .AddNumberField(
                name: I18n.Config_CollapseFields_ItemRecipes_Name,
                tooltip: I18n.Config_CollapseFields_Any_Desc,
                get: config => config.CollapseLargeFields.ItemRecipes,
                set: (config, value) => config.CollapseLargeFields.ItemRecipes = value,
                min: 1,
                max: 1000
            )
            .AddNumberField(
                name: I18n.Config_CollapseFields_NpcGiftTastes_Name,
                tooltip: I18n.Config_CollapseFields_Any_Desc,
                get: config => config.CollapseLargeFields.NpcGiftTastes,
                set: (config, value) => config.CollapseLargeFields.NpcGiftTastes = value,
                min: 1,
                max: 1000
            )

            // advanced options
            .AddSectionTitle(I18n.Config_Title_AdvancedOptions)
            .AddCheckbox(
                name: I18n.Config_TileLookups_Name,
                tooltip: I18n.Config_TileLookups_Desc,
                get: config => config.EnableTileLookups,
                set: (config, value) => config.EnableTileLookups = value
            )
            .AddCheckbox(
                name: I18n.Config_DataMiningFields_Name,
                tooltip: I18n.Config_DataMiningFields_Desc,
                get: config => config.ShowDataMiningFields,
                set: (config, value) => config.ShowDataMiningFields = value
            )
            .AddCheckbox(
                name: I18n.Config_ShowInvalidRecipes_Name,
                tooltip: I18n.Config_ShowInvalidRecipes_Desc,
                get: config => config.ShowInvalidRecipes,
                set: (config, value) => config.ShowInvalidRecipes = value
            )
            .AddCheckbox(
                name: I18n.Config_TargetRedirection_Name,
                tooltip: I18n.Config_TargetRedirection_Desc,
                get: config => config.EnableTargetRedirection,
                set: (config, value) => config.EnableTargetRedirection = value
            )
            .AddNumberField(
                name: I18n.Config_ScrollAmount_Name,
                tooltip: I18n.Config_ScrollAmount_Desc,
                get: config => config.ScrollAmount,
                set: (config, value) => config.ScrollAmount = value,
                min: 1,
                max: 500
            )

            // controls
            .AddSectionTitle(I18n.Config_Title_Controls)
            .AddCheckbox(
                name: isAndroid ? I18n.Config_ToggleLookupOnDoubleTap_Name : I18n.Config_ToggleLookupOnDoubleClick_Name,
                tooltip: isAndroid ? I18n.Config_ToggleLookupOnDoubleTap_Description : I18n.Config_ToggleLookupOnDoubleClick_Description,
                get: config => config.ToggleLookupOnDoubleTap,
                set: (config, value) => config.ToggleLookupOnDoubleTap = value,
                enable: !isAndroid
            )
            .AddCheckbox(
                name: I18n.Config_HideOnKeyUp_Name,
                tooltip: I18n.Config_HideOnKeyUp_Desc,
                get: config => config.HideOnKeyUp,
                set: (config, value) => config.HideOnKeyUp = value
            )
            .AddKeyBinding(
                name: I18n.Config_ToggleLookup_Name,
                tooltip: I18n.Config_ToggleLookup_Desc,
                get: config => config.Controls.ToggleLookup,
                set: (config, value) => config.Controls.ToggleLookup = value
            )
            .AddKeyBinding(
                name: I18n.Config_ToggleSearch_Name,
                tooltip: I18n.Config_ToggleSearch_Desc,
                get: config => config.Controls.ToggleSearch,
                set: (config, value) => config.Controls.ToggleSearch = value
            )
            .AddKeyBinding(
                name: I18n.Config_ScrollUp_Name,
                tooltip: I18n.Config_ScrollUp_Desc,
                get: config => config.Controls.ScrollUp,
                set: (config, value) => config.Controls.ScrollUp = value
            )
            .AddKeyBinding(
                name: I18n.Config_ScrollDown_Name,
                tooltip: I18n.Config_ScrollDown_Desc,
                get: config => config.Controls.ScrollDown,
                set: (config, value) => config.Controls.ScrollDown = value
            )
            .AddKeyBinding(
                name: I18n.Config_PageUp_Name,
                tooltip: I18n.Config_PageUp_Desc,
                get: config => config.Controls.PageUp,
                set: (config, value) => config.Controls.PageUp = value
            )
            .AddKeyBinding(
                name: I18n.Config_PageDown_Name,
                tooltip: I18n.Config_PageDown_Desc,
                get: config => config.Controls.PageDown,
                set: (config, value) => config.Controls.PageDown = value
            )
            .AddKeyBinding(
                name: I18n.Config_ToggleDebug_Name,
                tooltip: I18n.Config_ToggleDebug_Desc,
                get: config => config.Controls.ToggleDebug,
                set: (config, value) => config.Controls.ToggleDebug = value
            );

        if (isAndroid)
        {
            menu.Page("touch-Lens", I18n.Touch_Lens);
            menu.AddCheckbox(I18n.Touch_ShowLens, () => "", c => c.AndroidShowLens, (c, v) => c.AndroidShowLens = v);
            menu.AddCheckbox(I18n.Touch_DragLens, I18n.Touch_DragLensHint, c => c.AndroidDragLens, (c, v) => c.AndroidDragLens = v);
            menu.AddCheckbox(I18n.Touch_OneShot, () => "", c => c.AndroidOneShot, (c, v) => c.AndroidOneShot = v);
            menu.AddNumberField(I18n.Touch_LensSize, () => "", c => c.AndroidLensSize, (c, v) => c.AndroidLensSize = v, 40, 120);
            menu.AddNumberField(I18n.Touch_LensX, () => "", c => c.AndroidLensX, (c, v) => c.AndroidLensX = v, 0, 100);
            menu.AddNumberField(I18n.Touch_LensY, () => "", c => c.AndroidLensY, (c, v) => c.AndroidLensY = v, 0, 100);

            menu.Page("touch-Guard", I18n.Touch_Guard);
            menu.AddCheckbox(I18n.Touch_Guard, () => "", c => c.AndroidGuard, (c, v) => c.AndroidGuard = v);
            menu.AddCheckbox(I18n.Touch_BlockJoystick, () => "", c => c.AndroidBlockJoystick, (c, v) => c.AndroidBlockJoystick = v);
            menu.AddCheckbox(I18n.Touch_BlockButtons, () => "", c => c.AndroidBlockButtons, (c, v) => c.AndroidBlockButtons = v);
            menu.AddNumberField(I18n.Touch_LeftWidth, () => "", c => c.AndroidLeftWidth, (c, v) => c.AndroidLeftWidth = v, 0, 50);
            menu.AddNumberField(I18n.Touch_RightWidth, () => "", c => c.AndroidRightWidth, (c, v) => c.AndroidRightWidth = v, 0, 50);
            menu.AddNumberField(I18n.Touch_BottomHeight, () => "", c => c.AndroidBottomHeight, (c, v) => c.AndroidBottomHeight = v, 0, 85);
            menu.AddCheckbox(I18n.Touch_IgnoreMulti, () => "", c => c.AndroidIgnoreMulti, (c, v) => c.AndroidIgnoreMulti = v);
            menu.AddCheckbox(I18n.Touch_IgnoreDrag, () => "", c => c.AndroidIgnoreDrag, (c, v) => c.AndroidIgnoreDrag = v);
            menu.AddCheckbox(I18n.Touch_IgnoreHold, () => "", c => c.AndroidIgnoreHold, (c, v) => c.AndroidIgnoreHold = v);
            menu.AddCheckbox(I18n.Touch_SameTarget, () => "", c => c.AndroidSameTarget, (c, v) => c.AndroidSameTarget = v);
            menu.AddCheckbox(I18n.Touch_BlockMoving, () => "", c => c.AndroidBlockMoving, (c, v) => c.AndroidBlockMoving = v);
            menu.AddCheckbox(I18n.Touch_BlockTool, () => "", c => c.AndroidBlockTool, (c, v) => c.AndroidBlockTool = v);
            menu.AddNumberField(I18n.Touch_DoubleTapMilliseconds, () => "", c => c.AndroidDoubleTapMilliseconds, (c, v) => c.AndroidDoubleTapMilliseconds = v, 120, 600);
            menu.AddNumberField(I18n.Touch_TapRadius, () => "", c => c.AndroidTapRadius, (c, v) => c.AndroidTapRadius = v, 4, 96);
            menu.AddNumberField(I18n.Touch_DragRadius, () => "", c => c.AndroidDragRadius, (c, v) => c.AndroidDragRadius = v, 4, 64);
            menu.AddNumberField(I18n.Touch_HoldMs, () => "", c => c.AndroidHoldMs, (c, v) => c.AndroidHoldMs = v, 180, 800);
            menu.AddNumberField(I18n.Touch_Cooldown, () => "", c => c.AndroidCooldown, (c, v) => c.AndroidCooldown = v, 0, 2000);

            menu.Page("touch-Slots", I18n.Touch_Slots);
            menu.AddCheckbox(I18n.Touch_MenuDoubleTap, () => "", c => c.AndroidMenuDoubleTap, (c, v) => c.AndroidMenuDoubleTap = v);
            menu.AddCheckbox(I18n.Touch_Inventory, () => "", c => c.AndroidInventory, (c, v) => c.AndroidInventory = v);
            menu.AddCheckbox(I18n.Touch_Chest, () => "", c => c.AndroidChest, (c, v) => c.AndroidChest = v);
            menu.AddCheckbox(I18n.Touch_ChestBag, () => "", c => c.AndroidChestBag, (c, v) => c.AndroidChestBag = v);
            menu.AddCheckbox(I18n.Touch_Shipping, () => "", c => c.AndroidShipping, (c, v) => c.AndroidShipping = v);
            menu.AddCheckbox(I18n.Touch_Toolbar, () => "", c => c.AndroidToolbar, (c, v) => c.AndroidToolbar = v);
            menu.AddCheckbox(I18n.Touch_Shop, () => "", c => c.AndroidShop, (c, v) => c.AndroidShop = v);
            menu.AddCheckbox(I18n.Touch_Sell, () => "", c => c.AndroidSell, (c, v) => c.AndroidSell = v);
            menu.AddCheckbox(I18n.Touch_Collections, () => "", c => c.AndroidCollections, (c, v) => c.AndroidCollections = v);
            menu.AddCheckbox(I18n.Touch_Crafting, () => "", c => c.AndroidCrafting, (c, v) => c.AndroidCrafting = v);
            menu.AddCheckbox(I18n.Touch_Bundles, () => "", c => c.AndroidBundles, (c, v) => c.AndroidBundles = v);
            menu.AddCheckbox(I18n.Touch_Tailoring, () => "", c => c.AndroidTailoring, (c, v) => c.AndroidTailoring = v);
            menu.AddCheckbox(I18n.Touch_ExtraPages, () => "", c => c.AndroidExtraPages, (c, v) => c.AndroidExtraPages = v);

            menu.Page("touch-Details", I18n.Touch_Details);
            menu.AddCheckbox(I18n.Touch_AndroidDetails, () => "", c => c.AndroidDetails, (c, v) => c.AndroidDetails = v);
            menu.AddCheckbox(I18n.Touch_AndroidCollapseGroups, () => "", c => c.AndroidCollapseGroups, (c, v) => c.AndroidCollapseGroups = v);
            menu.AddCheckbox(I18n.Touch_AndroidRememberGroups, () => "", c => c.AndroidRememberGroups, (c, v) => c.AndroidRememberGroups = v);
            menu.AddCheckbox(I18n.Touch_AndroidStickyHeader, () => "", c => c.AndroidStickyHeader, (c, v) => c.AndroidStickyHeader = v);
            menu.AddCheckbox(I18n.Touch_AndroidInertia, () => "", c => c.AndroidInertia, (c, v) => c.AndroidInertia = v);
            menu.AddCheckbox(I18n.Touch_AndroidScrollBar, () => "", c => c.AndroidScrollBar, (c, v) => c.AndroidScrollBar = v);
            menu.AddCheckbox(I18n.Touch_AndroidRowTap, () => "", c => c.AndroidRowTap, (c, v) => c.AndroidRowTap = v);
            menu.AddCheckbox(I18n.Touch_AndroidCloseOutside, () => "", c => c.AndroidCloseOutside, (c, v) => c.AndroidCloseOutside = v);
            menu.AddNumberField(I18n.Touch_AndroidRowHeight, () => "", c => c.AndroidRowHeight, (c, v) => c.AndroidRowHeight = v, 48, 96);
            menu.AddCheckbox(I18n.Touch_AndroidWater, () => "", c => c.AndroidWater, (c, v) => c.AndroidWater = v);
            menu.AddCheckbox(I18n.Touch_AndroidFishFirst, () => "", c => c.AndroidFishFirst, (c, v) => c.AndroidFishFirst = v);
            menu.AddCheckbox(I18n.Touch_Compact, () => "", c => c.CompactDetails, (c, v) => c.CompactDetails = v);

            menu.Page("touch-World", I18n.Touch_World);
            menu.AddCheckbox(I18n.Touch_Characters, () => "", c => c.AndroidCharacters, (c, v) => c.AndroidCharacters = v);
            menu.AddCheckbox(I18n.Touch_Animals, () => "", c => c.AndroidAnimals, (c, v) => c.AndroidAnimals = v);
            menu.AddCheckbox(I18n.Touch_Monsters, () => "", c => c.AndroidMonsters, (c, v) => c.AndroidMonsters = v);
            menu.AddCheckbox(I18n.Touch_Crops, () => "", c => c.AndroidCrops, (c, v) => c.AndroidCrops = v);
            menu.AddCheckbox(I18n.Touch_FruitTrees, () => "", c => c.AndroidFruitTrees, (c, v) => c.AndroidFruitTrees = v);
            menu.AddCheckbox(I18n.Touch_Trees, () => "", c => c.AndroidTrees, (c, v) => c.AndroidTrees = v);
            menu.AddCheckbox(I18n.Touch_Buildings, () => "", c => c.AndroidBuildings, (c, v) => c.AndroidBuildings = v);
            menu.AddCheckbox(I18n.Touch_Furniture, () => "", c => c.AndroidFurniture, (c, v) => c.AndroidFurniture = v);
            menu.AddCheckbox(I18n.Touch_Machines, () => "", c => c.AndroidMachines, (c, v) => c.AndroidMachines = v);
            menu.AddCheckbox(I18n.Touch_Objects, () => "", c => c.AndroidObjects, (c, v) => c.AndroidObjects = v);
        }
    }
}
