// Test doubles for the game contracts. The gesture handlers and Harmony patches
// are compiled directly from the production project.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using StardewValley.Menus;

namespace Microsoft.Xna.Framework
{
    public class GameTime {}
    public record struct Color { public static Color Black => default; }
    public record struct Point(int X, int Y);
    public record struct Rectangle(int X, int Y, int Width, int Height)
    {
        public int Top => Y;
        public int Bottom => Y + Height;
        public void Offset(int x,int y) { X += x; Y += y; }
        public static Rectangle Intersect(Rectangle a, Rectangle b)
        {
            int x = Math.Max(a.X,b.X), y = Math.Max(a.Y,b.Y);
            return new Rectangle(x,y,Math.Max(0,Math.Min(a.X+a.Width,b.X+b.Width)-x), Math.Max(0,Math.Min(a.Bottom,b.Bottom)-y));
        }
        public static Rectangle Empty => default;
        public bool Contains(Point p) => p.X >= X && p.X < X+Width && p.Y >= Y && p.Y < Y+Height;
    }
    public record struct Vector2(float X, float Y)
    {
        public Point ToPoint() => new((int)X,(int)Y);
        public static float DistanceSquared(Vector2 a, Vector2 b) => (a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y);
    }
}
namespace Microsoft.Xna.Framework.Input.Touch
{
    public enum TouchLocationState { Invalid, Moved, Pressed, Released }
    public record struct TouchLocation(int Id, TouchLocationState State, Vector2 Position);
    public static class TouchPanel
    {
        public static List<TouchLocation> Touches = [];
        public static List<TouchLocation> GetState() => Touches;
    }
}
namespace StardewModdingAPI
{
    public enum GamePlatform { Android, Windows }
    public static class Constants { public static GamePlatform TargetPlatform = GamePlatform.Android; }
    public enum LogLevel { Warn }
    public class IMonitor { public void LogOnce(string message, LogLevel level) => throw new Exception(message); }
    public static class Context { public static bool IsWorldReady = true, IsPlayerFree = true, IsMultiplayer; }
    public record ICursorPosition(Vector2 ScreenPixels, Vector2 Tile);
}
namespace Pathoschild.Stardew.Common
{
    internal static class SuppressReasons { public const string UsedViaOnDeserialized = "test", MethodValidatesNullability = "test"; }
}
namespace Pathoschild.Stardew.LookupAnything.Framework
{
    internal class ModConfigKeys {}
    internal class ModGiftTasteConfig {}
    internal class ModCollapseLargeFieldsConfig {}
}
namespace Pathoschild.Stardew.LookupAnything.Framework.Themes
{
    internal static class ThemeManager { public const string DefaultThemeId = "test"; }
}
namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups
{
    internal record ITarget(SubjectType Type, object Identity);
}
namespace StardewValley.Objects { public class Furniture : Item {} }
namespace StardewValley
{
    public partial class GameLocation {}
    public partial class Item { public string DisplayName = ""; public int Stack = 1, Quality; }
    public partial class Object : Item { public class Flag { public bool Value; } public Flag bigCraftable = new(); }
    public class CraftingRecipe { public Item createItem() => new(); }
    public class Bundle { public List<(string id,int stack,int quality)> ingredients = []; }
    public static partial class ItemRegistry { public static Item Create(string id, int count=1) => new(); }
    public class Character {}
    public partial class Player
    {
        public Item? CursorSlotItem, hat;
        public List<int> professions = [];
        public List<Item> Items = [];
        public bool UsingTool, Moving;
        public bool isMoving() => Moving;
    }
    public static class Utility {
        public static void drawBoldText(Microsoft.Xna.Framework.Graphics.SpriteBatch b, string s, Microsoft.Xna.Framework.Graphics.SpriteFont f, Vector2 v, Color c, float zoom) {}
        public static Vector2 ModifyCoordinatesForUIScale(Vector2 p) => new(p.X/2,p.Y/2); }
    public static partial class Game1
    {
        // Separate the usual time gate and the counter. This also lets us
        // exercise direct clock calls that bypass the gate.
        public static bool NativePause;
        public static int ClockTicks;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool shouldTimePass(bool ignore_multiplayer = false) => !NativePause;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void UpdateGameClock(GameTime time) => ClockTicks++;
        public static GameLocation currentLocation = new();
        public static Rectangle uiViewport = new(0,0,1000,600);
        public class Options { public float uiScale = 2; }
        public static Options options = new();
        public static IClickableMenu? activeClickableMenu;
        public static List<IClickableMenu> onScreenMenus = [];
        public static Player player = new();
        public static bool uiMode, displayHUD = true;
        public static void PushUIMode() => uiMode = true;
        public static void PopUIMode() => uiMode = false;
    }
}
namespace StardewValley.Menus
{
    public class ClickableComponent
    {
        public int myID;
        public bool visible = true;
        public Rectangle bounds = new(0,0,64,64);
        public string name = "0";
        public Item? item;
    }
    public class ClickableTextureComponent : ClickableComponent {}
    public class IClickableMenu
    {
        public int presses, releases, holds, width, height;
        public virtual bool isWithinBounds(int x,int y) => false;
        public IClickableMenu? child;
        public IClickableMenu? GetChildMenu() => child;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public virtual void receiveLeftClick(int x,int y,bool sound=true) => presses++;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public virtual void releaseLeftClick(int x,int y) => releases++;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public virtual void leftClickHeld(int x,int y) => holds++;
    }
    public class InventoryMenu(int y=0) : IClickableMenu
    {
        public List<ClickableComponent> inventory = [new(){bounds=new(0,y,64,64)}];
        public List<Item> actualInventory = [new()];
        public int offset = -1;
        public int getInventoryPositionOfClick(int x,int y) => inventory[0].bounds.Contains(new(x,y)) ? offset : -1;
    }
    public class Toolbar : IClickableMenu { public List<ClickableComponent> buttons = [new(){bounds=new(64,0,64,64)}]; }
    public class GameMenu : IClickableMenu
    {
        public InventoryPage GetCurrentPage() => page;
        public InventoryPage page = new();
    }
    public class InventoryPage : IClickableMenu { public InventoryMenu inventory = new(); public ClickableComponent hat = new() {bounds=new(0,100,64,64)}; }
    public class Billboard : IClickableMenu { public List<ClickableComponent> calendarDays = [new()]; }
    public class SocialPage : IClickableMenu
    {
        public class Entry { public Character Character = new(); }
        public List<Entry> SocialEntries = [new()];
        public List<ClickableComponent> characterSlots = [new()];
    }
    public class ProfileMenu : IClickableMenu
    {
        public SocialPage.Entry Current = new();
        public override bool isWithinBounds(int x,int y) => y < 50;
    }
    public class SkillsPage : IClickableMenu { public override bool isWithinBounds(int x,int y) => y < 50; }
    public class MenuWithInventory : IClickableMenu
    {
        public InventoryMenu inventory = new(80);
        public Item? heldItem;
    }
    public class ItemGrabMenu : MenuWithInventory
    {
        public InventoryMenu ItemsToGrabMenu = new();
        public bool shippingBin;
    }
    public class MobileChest : MenuWithInventory
    {
        public InventoryMenu chestInventory { get; } = new();
        [MethodImpl(MethodImplOptions.NoInlining)]
        public override void receiveLeftClick(int x,int y,bool sound=true) => base.receiveLeftClick(x,y,sound);
    }
    public class FieldOfficeMenu : MenuWithInventory {}
    public class TailoringMenu : MenuWithInventory
    {
        public ClickableComponent leftIngredientSpot = new(), rightIngredientSpot = new(), craftResultDisplay = new();
    }
    public class ShopMenu : MenuWithInventory
    {
        public List<ClickableComponent> forSaleButtons = [new()];
        public int currentItemIndex = 1;
        public List<Item> forSale = [new(),new()];
        [MethodImpl(MethodImplOptions.NoInlining)]
        public override void receiveLeftClick(int x,int y,bool sound=true) => base.receiveLeftClick(x,y,sound);
    }
    public class CraftingPage : IClickableMenu
    {
        // No inventory member on Android 1.6.15.3.
        public int currentCraftingPage;
        public List<Dictionary<ClickableTextureComponent,CraftingRecipe?>> pagesOfCraftingRecipes = [];
    }
    public class CollectionsPage : IClickableMenu
    {
        public const int achievementsTab=4, secretNotesTab=5, lettersTab=6;
        public int currentTab,currentPage;
        public List<List<List<ClickableComponent>>> collections = [];
    }
    public class JunimoNoteMenu : IClickableMenu
    {
        public InventoryMenu inventory = new(80);
        public Bundle? currentPageBundle;
        public List<ClickableComponent> ingredientList = [], ingredientSlots = [];
    }
}

namespace StardewModdingAPI.Utilities
{
    public record SDate(int DaysSinceStart)
    {
        public static SDate Now() => new(25);
        public SDate AddDays(int days) => new(DaysSinceStart + days);
    }
}
namespace StardewValley.GameData.Crops
{
    public class CropData
    {
        public List<Season> Seasons = [Season.Spring];
        public int RegrowDays;
    }
}
namespace StardewValley
{
    public enum Season { Spring, Summer, Fall, Winter }
    public class Farmer { public const int agriculturist = 5; }
    public class Crop
    {
        public class Net<T>(T value) { public T Value = value; }
        public List<int> phaseDays = [1,2,2,1,99999];
        public Net<int> currentPhase = new(2), dayOfCurrentPhase = new(1);
        public Net<bool> fullyGrown = new(false);
        public Net<string> indexOfHarvest = new("24");
        private GameData.Crops.CropData data = new() { RegrowDays = 3 };
        public GameData.Crops.CropData GetData() => data;
        public bool RegrowsAfterHarvest() => data.RegrowDays > 0;
    }
}

namespace Microsoft.Xna.Framework.Graphics { public class SpriteFont { public Vector2 MeasureString(string text) => new(text.Length * 10,20); }
    public class SpriteBatch { public void DrawString(SpriteFont f, string s, Vector2 v, Color c) {} } }
namespace StardewValley
{
    internal static class LocalizedContentManager
    {
        public enum LanguageCode { zh, en }
        public static LanguageCode CurrentLanguageCode = LanguageCode.zh;
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework.DataMinedValues { internal interface IDataMinedValue {} }
namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups { internal interface ISubject {} }
namespace Pathoschild.Stardew.LookupAnything.Framework.Fields
{
    internal interface ICustomField {}
    internal class GenericField(string label, string text) : ICustomField
    {
        public string Label = label, Text = text;
        public DetailGroup Section { get; set; }
    }
    internal class LinkField(string label, string text, Func<Lookups.ISubject?> open) : GenericField(label, text)
    {
        public void Tap() => open();
        public Lookups.ISubject? Open() => open();
    }
}

namespace Pathoschild.Stardew.LookupAnything.Components
{
    internal sealed class SearchMenu : IClickableMenu, IDisposable { public bool Disposed; public void Dispose() => Disposed = true; }
    internal sealed class LookupMenu : IClickableMenu, IDisposable { public bool Disposed; public void Dispose() => Disposed = true; }
}
