using System.Diagnostics.CodeAnalysis;
using System.Runtime.Serialization;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.Themes;
using StardewModdingAPI;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>The parsed mod configuration.</summary>
internal class ModConfig
{
    /*********
    ** Accessors
    *********/
    /****
    ** Appearance
    ****/
    /// <summary>The visual theme to apply to the menu.</summary>
    public string ThemeId { get; set; } = ThemeManager.DefaultThemeId;

    /// <summary>Whether the menu should always be full-screen, instead of centered in the window.</summary>
    public bool ForceFullScreen { get; set; } = false;

    /****
    ** Common settings
    ****/
    /// <summary>The key bindings.</summary>
    public ModConfigKeys Controls { get; set; } = new();

    /// <summary>Whether to toggle the lookup UI by double tapping on the screen (Android) or double-clicking (desktop).</summary>
    public bool ToggleLookupOnDoubleTap { get; set; } = StardewModdingAPI.Constants.TargetPlatform == GamePlatform.Android;

    /// <summary>Pause the in-game clock in Android single-player searches and lookups.</summary>
    public bool PauseTimeDuringLookup { get; set; } = true;

    public string AndroidMode { get; set; } = "Manual";
    public bool AndroidShowLens { get; set; } = true;
    public bool AndroidDragLens { get; set; } = true;
    public bool AndroidOneShot { get; set; } = true;
    public int AndroidLensSize { get; set; } = 64;
    public int AndroidLensX { get; set; } = 12;
    public int AndroidLensY { get; set; } = 15;
    public bool AndroidGuard { get; set; } = true;
    public bool AndroidBlockJoystick { get; set; } = true;
    public bool AndroidBlockButtons { get; set; } = true;
    public int AndroidLeftWidth { get; set; } = 25;
    public int AndroidRightWidth { get; set; } = 26;
    public int AndroidBottomHeight { get; set; } = 42;
    public bool AndroidIgnoreMulti { get; set; } = true;
    public bool AndroidIgnoreDrag { get; set; } = true;
    public bool AndroidIgnoreHold { get; set; } = true;
    public bool AndroidSameTarget { get; set; } = true;
    public bool AndroidBlockMoving { get; set; } = true;
    public bool AndroidBlockTool { get; set; } = true;
    public int AndroidDoubleTapMilliseconds { get; set; } = 280;
    public int AndroidTapRadius { get; set; } = 20;
    public int AndroidDragRadius { get; set; } = 16;
    public int AndroidHoldMs { get; set; } = 350;
    public int AndroidCooldown { get; set; } = 500;
    public bool AndroidMenuDoubleTap { get; set; } = true;
    public bool AndroidInventory { get; set; } = true;
    public bool AndroidChest { get; set; } = true;
    public bool AndroidChestBag { get; set; } = true;
    public bool AndroidShipping { get; set; } = false;
    public bool AndroidToolbar { get; set; } = true;
    public bool AndroidShop { get; set; } = true;
    public bool AndroidSell { get; set; } = true;
    public bool AndroidDetails { get; set; } = true;
    public bool AndroidCollapseGroups { get; set; } = true;
    public bool AndroidRememberGroups { get; set; } = true;
    public bool AndroidStickyHeader { get; set; } = true;
    public bool AndroidInertia { get; set; } = true;
    public bool AndroidScrollBar { get; set; } = true;
    public bool AndroidRowTap { get; set; } = true;
    public bool AndroidCloseOutside { get; set; } = false;
    public int AndroidRowHeight { get; set; } = 48;
    public bool AndroidWater { get; set; } = true;
    public bool AndroidFishFirst { get; set; } = true;
    public System.Collections.Generic.Dictionary<string, bool> AndroidGroupStates { get; set; } = new();

    public bool CompactDetails { get; set; }
    public string[] HiddenFields { get; set; } = [];
    public string[] PinnedFields { get; set; } = [];
    public bool AndroidExtraPages { get; set; } = true;
    public bool AndroidCollections { get; set; } = true;
    public bool AndroidCrafting { get; set; } = true;
    public bool AndroidBundles { get; set; } = true;
    public bool AndroidTailoring { get; set; } = true;
    public bool AndroidCharacters { get; set; } = true;
    public bool AndroidAnimals { get; set; } = true;
    public bool AndroidMonsters { get; set; } = true;
    public bool AndroidCrops { get; set; } = true;
    public bool AndroidFruitTrees { get; set; } = true;
    public bool AndroidTrees { get; set; } = true;
    public bool AndroidBuildings { get; set; } = true;
    public bool AndroidFurniture { get; set; } = true;
    public bool AndroidMachines { get; set; } = true;
    public bool AndroidObjects { get; set; } = true;

    internal bool TouchMenus => ToggleLookupOnDoubleTap && AndroidMode is "All" or "Manual" or "Menus";
    internal bool TouchWorld => ToggleLookupOnDoubleTap && AndroidMode is "All" or "Manual" or "World";
    internal int TapDistance => System.Math.Clamp(AndroidTapRadius, 4, 96);
    internal int TapWindow => System.Math.Clamp(AndroidDoubleTapMilliseconds, 120, 600);
    internal int DragDistance => System.Math.Clamp(AndroidDragRadius, 4, 64);
    internal int HoldTime => System.Math.Clamp(AndroidHoldMs, 180, 800);

    /// <summary>Whether to show gift tastes which the player hasn't learned about in-game yet (e.g. from dialogue text or experimenting).</summary>
    public bool ShowUnknownGiftTastes { get; set; } = true;

    /// <summary>Whether to show spawn conditions for uncaught fish.</summary>
    public bool ShowUncaughtFishSpawnRules { get; set; } = true;

    /// <summary>Whether to show recipes the player hasn't learned in-game yet.</summary>
    public bool ShowUnknownRecipes { get; set; } = true;

    /// <summary>Whether to show puzzle solutions.</summary>
    public bool ShowPuzzleSolutions { get; set; } = true;

    /// <summary>Whether to highlight item gift tastes which haven't been revealed in the NPC profile.</summary>
    public bool HighlightUnrevealedGiftTastes { get; set; }

    /// <summary>Which gift taste levels to show in NPC and item lookups.</summary>
    public ModGiftTasteConfig ShowGiftTastes { get; set; } = new();

    /// <summary>The minimum field values needed before they're auto-collapsed.</summary>
    public ModCollapseLargeFieldsConfig CollapseLargeFields { get; set; } = new();

    /// <summary>Whether to show gift tastes that the player doesn't own somewhere in the world.</summary>
    public bool ShowUnownedGifts { get; set; } = true;

    /// <summary>Whether to close the lookup UI when the lookup key is released.</summary>
    public bool HideOnKeyUp { get; set; }

    /****
    ** Advanced settings
    ****/
    /// <summary>Whether to look up the original entity when the game spawns a temporary copy.</summary>
    /// <remarks>In some cases the game spawns a temporary entity to represent another one. For example, Abigail in the mines is actually a temporary NPC with the name 'AbigailMine', so looking her up there won't show Abigail's real info. With this option enabled, Lookup Anything will look up the original Abigail instead.</remarks>
    public bool EnableTargetRedirection { get; set; } = true;

    /// <summary>Whether to include map tiles as lookup targets.</summary>
    public bool EnableTileLookups { get; set; }

    /// <summary>The number of pixels to shift content on each up/down scroll.</summary>
    public int ScrollAmount { get; set; } = 160;

    /// <summary>Whether to show raw data mined values.</summary>
    public bool ShowDataMiningFields { get; set; }

    /// <summary>Whether to show recipes involving error items.</summary>
    public bool ShowInvalidRecipes { get; set; } = false;


    /*********
    ** Public methods
    *********/
    /// <summary>Normalize the model after it's deserialized.</summary>
    /// <param name="context">The deserialization context.</param>
    [OnDeserialized]
    [SuppressMessage("ReSharper", "NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract", Justification = SuppressReasons.MethodValidatesNullability)]
    [SuppressMessage("ReSharper", "UnusedMember.Global", Justification = SuppressReasons.UsedViaOnDeserialized)]
    public void OnDeserialized(StreamingContext context)
    {
        this.Controls ??= new ModConfigKeys();
        this.ShowGiftTastes ??= new ModGiftTasteConfig();
        this.CollapseLargeFields ??= new ModCollapseLargeFieldsConfig();
        this.ThemeId ??= ThemeManager.DefaultThemeId;
    }
}
