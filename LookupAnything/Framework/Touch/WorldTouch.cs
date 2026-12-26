using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input.Touch;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Android HUD gestures are independent of desktop double clicks and menu callbacks.</summary>
internal sealed class WorldTouch(Func<ModConfig> config, Func<Vector2, Vector2, ITarget?> resolve,
    Func<ITarget, bool> showWorld, Action<TouchSlot> showItem, Action savePosition)
{
    private enum Kind { None, Lens, Toolbar, Manual, World }
    private Kind Down;
    private Point Start, LastPosition;
    private Point LensOrigin;
    private Point? DragPreview;
    private Vector2 Tile, Screen, FingerStart;
    private int? Finger;
    private long PressedAt, LastTap, CooldownUntil;
    private GameLocation? Location;
    private TouchSlot? Bar, LastBar;
    private ITarget? LastTarget;
    private bool WaitingForPair;
    public bool Armed { get; private set; }

    public static Point Ui(ICursorPosition cursor) =>
        Utility.ModifyCoordinatesForUIScale(cursor.ScreenPixels).ToPoint();

    public Rectangle Lens
    {
        get
        {
            var c = config();
            if (!c.TouchWorld || !c.AndroidShowLens || !Context.IsPlayerFree || !Game1.displayHUD || Game1.activeClickableMenu != null)
                return Rectangle.Empty;
            int size = Math.Clamp(c.AndroidLensSize, 40, 120);
            if (DragPreview is Point preview)
                return new Rectangle(preview.X, preview.Y, size, size);
            return new Rectangle(Math.Max(0, Game1.uiViewport.Width - size) * Math.Clamp(c.AndroidLensX, 0, 100) / 100,
                Math.Max(0, Game1.uiViewport.Height - size) * Math.Clamp(c.AndroidLensY, 0, 100) / 100, size, size);
        }
    }

    private static TouchSlot? ToolbarSlot(Point p)
    {
        if (!Game1.displayHUD)
            return null;
        foreach (var menu in Game1.onScreenMenus)
        {
            if (menu is not Toolbar bar)
                continue;
            for (int i = 0; i < bar.buttons.Count && i < Game1.player.Items.Count; i++)
            {
                var slot = bar.buttons[i];
                if (slot.visible && slot.bounds.Contains(p) && Game1.player.Items[i] is Item item)
                    return new(bar, item, i, item.Stack);
            }
        }
        return null;
    }

    internal static bool Masked(Point p, ModConfig c, int width, int height)
    {
        if (!c.AndroidGuard || p.Y < height * (100 - Math.Clamp(c.AndroidBottomHeight, 0, 85)) / 100)
            return false;
        return (c.AndroidBlockJoystick && p.X < width * Math.Clamp(c.AndroidLeftWidth, 0, 50) / 100)
            || (c.AndroidBlockButtons && p.X >= width * (100 - Math.Clamp(c.AndroidRightWidth, 0, 50)) / 100);
    }

    private static bool Blocked(Point p, ModConfig c)
    {
        if (!c.AndroidGuard)
            return false;
        if ((c.AndroidBlockMoving && Game1.player.isMoving()) || (c.AndroidBlockTool && Game1.player.UsingTool)
            || Masked(p, c, Game1.uiViewport.Width, Game1.uiViewport.Height))
            return true;
        foreach (var hud in Game1.onScreenMenus)
        {
            if (hud is Toolbar)
                continue;
            string name = hud.GetType().Name;
            if (((c.AndroidBlockJoystick && name.Contains("Joy", StringComparison.OrdinalIgnoreCase))
                || (c.AndroidBlockButtons && name.Contains("Button", StringComparison.OrdinalIgnoreCase)))
                && hud.width > 0 && hud.height > 0 && hud.width < Game1.uiViewport.Width && hud.isWithinBounds(p.X, p.Y))
                return true;
        }
        return false;
    }

    // True means this input belongs exclusively to the lens. Ordinary world
    // taps and tool selection must continue to reach the game.
    public bool Press(ICursorPosition cursor)
    {
        var c = config();
        if (Down != Kind.None || !Context.IsPlayerFree || Game1.activeClickableMenu != null || !c.ToggleLookupOnDoubleTap)
        {
            Cancel();
            return false;
        }
        var p = Ui(cursor);
        var now = Environment.TickCount64;
        if (now < CooldownUntil)
            return false;
        var lens = Lens;
        if (lens.Contains(p))
        {
            Down = Kind.Lens;
            LensOrigin = new Point(lens.X, lens.Y);
            DragPreview = null;
        }
        else if (ToolbarSlot(p) is TouchSlot slot)
        {
            if (!c.TouchMenus || !c.AndroidToolbar || Blocked(p, c))
            {
                Cancel();
                return false;
            }
            Down = Kind.Toolbar;
            Bar = slot;
        }
        else
        {
            if (!c.TouchWorld || (!Armed && c.AndroidMode == "Manual") || Blocked(p, c))
            {
                Cancel();
                return false;
            }
            Down = Armed ? Kind.Manual : Kind.World;
        }
        if (Location != Game1.currentLocation)
            ForgetPair();
        Location = Game1.currentLocation;
        Start = p;
        Screen = cursor.ScreenPixels;
        Tile = cursor.Tile;
        PressedAt = now;
        Finger = null;
        ReadFingers(true);
        return Down is Kind.Manual or Kind.Lens;
    }

    public void Move(ICursorPosition cursor)
    {
        if (Down == Kind.None)
            return;
        var c = config();
        var p = Ui(cursor);
        if (Down == Kind.Lens)
        {
            // While SMAPI is suppressing the click its cursor can differ from
            // the finger. Use only one position source per drag.
            if (Finger == null)
                MoveLens(p, c);
            return;
        }
        if ((RejectDrag(c) && !MenuTouch.Near(Start, p, c.DragDistance))
            || Blocked(p, c))
            Cancel();
    }

    private void MoveLens(Point p, ModConfig c)
    {
        if (DragPreview == null && MenuTouch.Near(Start, p, c.DragDistance))
            return;
        if (!c.AndroidDragLens)
        {
            Cancel();
            return;
        }
        // Keep the grab offset, even when the finger crosses the button edge.
        var bounds = Lens;
        DragPreview = new Point(
            Math.Clamp(LensOrigin.X + p.X - Start.X, 0, Math.Max(0, Game1.uiViewport.Width - bounds.Width)),
            Math.Clamp(LensOrigin.Y + p.Y - Start.Y, 0, Math.Max(0, Game1.uiViewport.Height - bounds.Height)));
    }

    private void SaveLens(Point p, ModConfig c)
    {
        var bounds = Lens;
        if (!c.AndroidDragLens || bounds.Width == 0)
            return;
        int w = Math.Max(1, Game1.uiViewport.Width - bounds.Width);
        int h = Math.Max(1, Game1.uiViewport.Height - bounds.Height);
        int x = Math.Clamp((p.X * 100 + w / 2) / w, 0, 100);
        int y = Math.Clamp((p.Y * 100 + h / 2) / h, 0, 100);
        if (x == c.AndroidLensX && y == c.AndroidLensY)
            return;
        c.AndroidLensX = x;
        c.AndroidLensY = y;
        savePosition();
    }

    private bool RejectDrag(ModConfig c) => Down == Kind.Toolbar || (c.AndroidGuard && c.AndroidIgnoreDrag);

    public void Tick()
    {
        if (Down == Kind.None)
            return;
        if (Game1.activeClickableMenu != null || !Context.IsPlayerFree || Location != Game1.currentLocation
            || Environment.TickCount64 - PressedAt > (Down == Kind.Lens && config().AndroidDragLens ? 30000 : 2000))
        {
            Cancel();
            return;
        }
        ReadFingers(false);
    }

    // Android may expose an early SMAPI release for a suppressed button.
    // While an actual finger ID is available, wait for that finger to lift.
    private void ReadFingers(bool initial)
    {
        var c = config();
        int active = 0;
        bool found = false;
        try
        {
            var touches = TouchPanel.GetState();
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (touch.State is TouchLocationState.Invalid)
                    continue;
                if (touch.State != TouchLocationState.Released)
                    active++;
                if (initial && active == 1 && touch.State != TouchLocationState.Released)
                {
                    Finger = touch.Id;
                    FingerStart = touch.Position;
                }
                if (touch.Id != Finger)
                    continue;
                found = touch.State != TouchLocationState.Released;
                if (Down == Kind.Lens)
                {
                    float scale = Math.Max(0.01f, Game1.options.uiScale);
                    MoveLens(new Point(Start.X + (int)MathF.Round((touch.Position.X - FingerStart.X) / scale),
                        Start.Y + (int)MathF.Round((touch.Position.Y - FingerStart.Y) / scale)), c);
                    if (Down == Kind.None)
                        return;
                }
                else if (RejectDrag(c) && Vector2.DistanceSquared(FingerStart, touch.Position) >
                    MathF.Pow(c.DragDistance * Game1.options.uiScale, 2))
                {
                    Cancel();
                    return;
                }
            }
        }
        catch (Exception)
        {
            Finger = null; // use SMAPI events on ports without TouchPanel support
            return;
        }
        if ((Down == Kind.Lens || (c.AndroidGuard && c.AndroidIgnoreMulti)) && (active > 1 || (Finger != null && !found && active > 0)))
            Cancel();
        else if (!initial && Finger != null && !found)
            Finish();
    }

    public void Release()
    {
        if (Down == Kind.None)
            return;
        if (Finger != null)
            ReadFingers(false);
        else
            Finish();
    }

    private void Finish()
    {
        var c = config();
        var now = Environment.TickCount64;
        var kind = Down;
        var preview = DragPreview;
        DragPreview = null;
        Down = Kind.None;
        Finger = null;
        if (!Context.IsPlayerFree || Location != Game1.currentLocation || Game1.activeClickableMenu != null
            || (preview == null && now - PressedAt >= c.HoldTime && (kind is Kind.Lens or Kind.Toolbar || (c.AndroidGuard && c.AndroidIgnoreHold))))
        {
            Cancel();
            return;
        }
        if (kind == Kind.Lens)
        {
            ForgetPair();
            if (preview is Point position)
                SaveLens(position, c);
            else
                Armed = !Armed;
            return;
        }
        bool paired = WaitingForPair && PressedAt - LastTap <= c.TapWindow
            && MenuTouch.Near(Start, LastPosition, c.TapDistance);
        if (kind == Kind.Toolbar)
        {
            if (Blocked(Start, c) || Bar is not TouchSlot slot || ToolbarSlot(Start) is not TouchSlot current || !slot.Same(current))
            {
                Cancel();
                return;
            }
            if (paired && LastBar is TouchSlot previous && slot.Same(previous))
            {
                Cancel();
                showItem(slot);
            }
            else
            {
                Remember(now);
                LastBar = slot;
            }
            return;
        }
        if (Blocked(Start, c))
        {
            Cancel();
            return;
        }
        var target = resolve(Tile, Screen);
        if (target == null || !Allowed(target, c))
        {
            Cancel();
            return;
        }
        if (kind == Kind.World && (!paired || LastTarget == null || (c.AndroidGuard && c.AndroidSameTarget
            && (LastTarget.Type != target.Type || !Equals(LastTarget.Identity, target.Identity)))))
        {
            Remember(now);
            LastTarget = target;
            return;
        }
        Cancel();
        if (showWorld(target))
        {
            CooldownUntil = now + Math.Clamp(c.AndroidCooldown, 0, 2000);
            if (c.AndroidOneShot)
                Armed = false;
        }
    }

    private static bool Allowed(ITarget target, ModConfig c) => target.Type switch
    {
        SubjectType.Villager or SubjectType.Junimo or SubjectType.Farmer => c.AndroidCharacters,
        SubjectType.Horse or SubjectType.Pet or SubjectType.FarmAnimal => c.AndroidAnimals,
        SubjectType.Monster => c.AndroidMonsters,
        SubjectType.Crop => c.AndroidCrops,
        SubjectType.FruitTree => c.AndroidFruitTrees,
        SubjectType.WildTree or SubjectType.Bush => c.AndroidTrees,
        SubjectType.Building => c.AndroidBuildings,
        SubjectType.Object when target.Identity is Furniture => c.AndroidFurniture,
        SubjectType.Object when target.Identity is StardewValley.Object obj && obj.bigCraftable.Value => c.AndroidMachines,
        SubjectType.FishingWater => c.AndroidWater,
        SubjectType.Tile => c.EnableTileLookups,
        _ => c.AndroidObjects
    };

    private void Remember(long time)
    {
        ForgetPair();
        LastPosition = Start;
        LastTap = time;
        WaitingForPair = true;
    }

    private void ForgetPair()
    {
        LastBar = null;
        LastTarget = null;
        WaitingForPair = false;
    }

    public void Cancel(bool disarm = false)
    {
        ForgetPair();
        Down = Kind.None;
        Finger = null;
        DragPreview = null;
        Bar = null;
        Location = null;
        if (disarm)
            Armed = false;
    }
}
