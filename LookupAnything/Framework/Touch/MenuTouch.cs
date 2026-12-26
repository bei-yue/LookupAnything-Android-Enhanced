using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Defer only occupied slots, before the game's first transfer or sale.</summary>
internal sealed class MenuTouch(Func<ModConfig> config, Action<TouchSlot> show)
{
    private static MenuTouch? Instance;
    private readonly HashSet<MethodInfo> Patched = new();
    private readonly HashSet<Type> Enabled = new();
    private Harmony Harmony = null!;
    private IMonitor Monitor = null!;
    private IClickableMenu? Owner;
    private TouchSlot Slot;
    private Point Start, End;
    private long PressedAt, ReleasedAt;
    private bool Down, Second, PlaySound, Replaying, ReleasePending, Dragged;
    private Point? InputPoint;
    private long InputTime;

    public void Install(string id, IMonitor monitor)
    {
        Instance = this;
        Monitor = monitor;
        Harmony = new Harmony(id);
        foreach (Type t in new[] { typeof(GameMenu), typeof(ItemGrabMenu), typeof(ShopMenu), typeof(InventoryPage),
            typeof(CollectionsPage), typeof(CraftingPage), typeof(JunimoNoteMenu), typeof(TailoringMenu) })
            Enable(t);
    }

    public void Changed(IClickableMenu? menu)
    {
        Reset();
        InputPoint = null;
        if (Harmony != null && menu is MenuWithInventory or GameMenu or ShopMenu or Billboard or ProfileMenu or SocialPage or SkillsPage)
            Enable(menu.GetType());
    }

    private void Enable(Type type)
    {
        if (Enabled.Contains(type))
            return;
        try
        {
            Hook("releaseLeftClick", nameof(Release), typeof(int), typeof(int));
            Hook("leftClickHeld", nameof(Hold), typeof(int), typeof(int));
            Hook("receiveLeftClick", nameof(Press), typeof(int), typeof(int), typeof(bool));
            Enabled.Add(type);
        }
        catch (Exception ex)
        {
            Monitor.LogOnce($"Touch lookup unavailable for {type.Name}: {ex.Message}", LogLevel.Warn);
        }

        void Hook(string name, string prefix, params Type[] args)
        {
            var method = AccessTools.Method(type, name, args) ?? throw new MissingMethodException(type.Name, name);
            method = AccessTools.DeclaredMethod(method.DeclaringType, name, args);
            if (Patched.Contains(method))
                return;
            Harmony.Patch(method, prefix: new HarmonyMethod(typeof(MenuTouch), prefix));
            Patched.Add(method);
        }
    }

    private enum Phase { Press, Hold, Release }

    private static bool Press(IClickableMenu __instance, int __0, int __1, bool __2) =>
        Instance?.Handle(__instance, new(__0, __1), Phase.Press, __2) ?? true;

    private static bool Hold(IClickableMenu __instance, int __0, int __1) =>
        Instance?.Handle(__instance, new(__0, __1), Phase.Hold) ?? true;

    private static bool Release(IClickableMenu __instance, int __0, int __1) =>
        Instance?.Handle(__instance, new(__0, __1), Phase.Release) ?? true;

    // Some mobile menus don't forward release to the root. Give the native
    // release callback priority, then finish a captured press at UpdateTicked.
    public void InputPressed(Point point)
    {
        InputPoint = point;
        InputTime = Environment.TickCount64;
    }

    public void InputMoved(Point point)
    {
        if (Down && InputPoint is Point initial && !Near(initial, point, config().DragDistance))
            Dragged = true;
    }

    public void InputReleased()
    {
        ReleasePending = Down;

        InputPoint = null;
    }

    public static bool Near(Point a, Point b, int radius)
    {
        long x = (long)a.X - b.X, y = (long)a.Y - b.Y;
        return x * x + y * y <= radius * radius;
    }

    private bool Handle(IClickableMenu menu, Point p, Phase phase, bool sound = true)
    {
        if (Replaying || menu != Game1.activeClickableMenu || !Enabled.Contains(menu.GetType()))
            return true;
        bool captured = Owner == menu && Down;
        try
        {
            var c = config();
            long now = Environment.TickCount64;
            if (phase == Phase.Press)
            {
                if (Owner != menu || Down || now - ReleasedAt > 1500)
                    Reset();
                if (!Context.IsWorldReady || !c.TouchMenus || !c.AndroidMenuDoubleTap)
                    return true;

                // Native coordinates are already UI-scaled. Use the SMAPI
                // position only for mobile callbacks without a position.
                if ((p.X < 0 || p.Y < 0) && InputPoint is Point input && now - InputTime < 100)
                    p = input;
                var hit = TouchSlot.Find(menu, p, c);
                Second = Owner != null && now - ReleasedAt <= c.TapWindow
                    && hit is TouchSlot next && Slot.Same(next) && Near(Start, p, c.TapDistance);
                if (Owner != null && !Second)
                {
                    Replay(true);
                    if (menu != Game1.activeClickableMenu)
                        return false;
                    hit = TouchSlot.Find(menu, p, c);
                }
                if (hit is not TouchSlot target)
                    return true;
                Owner = menu;
                Slot = target;
                Start = End = p;
                PressedAt = now;
                PlaySound = sound;
                Dragged = false;
                Down = true;
                return false;
            }

            if (!captured)
                return Owner != menu; // suppress duplicate native release after the SMAPI fallback
            if (p.X < 0 || p.Y < 0)
                p = End;
            if (!Near(Start, p, c.DragDistance) || now - PressedAt >= c.HoldTime)
            {
                // Start a real drag/hold, then let the native event continue.
                return Replay(false) && menu == Game1.activeClickableMenu;
            }
            End = p;
            if (phase == Phase.Release)
            {
                Down = ReleasePending = false;
                ReleasedAt = now;
                if (TouchSlot.Find(menu, p, c) is not TouchSlot hit || !Slot.Same(hit))
                    Reset();
                else if (Second)
                {
                    var target = Slot;
                    Reset();
                    show(target);
                }
            }
            return false;
        }
        catch (Exception)
        {
            Reset();
            return !captured && phase == Phase.Press;
        }
    }

    public void Tick()
    {
        if (Owner == null)
            return;
        long now = Environment.TickCount64;
        if (Owner != Game1.activeClickableMenu || !Context.IsWorldReady || (Down ? now - PressedAt > 2000 : now - ReleasedAt > 1500))
            Reset();
        else if (Down && ReleasePending)
        {
            if (Dragged || now - PressedAt >= config().HoldTime)
                Reset();
            else
                Handle(Owner, End, Phase.Release);
        }
        else if (!Down && now - ReleasedAt > config().TapWindow)
        {
            bool push = !Game1.uiMode;
            if (push)
                Game1.PushUIMode();
            try { Replay(true); }
            catch (Exception) { Reset(); }
            finally
            {
                if (push)
                    Game1.PopUIMode();
            }
        }
    }

    private bool Replay(bool complete)
    {
        var menu = Owner;
        var target = Slot;
        Reset();
        if (menu == null || menu != Game1.activeClickableMenu
            || TouchSlot.Find(menu, Start, config()) is not TouchSlot hit || !target.Same(hit))
            return false;
        Replaying = true;
        try
        {
            menu.receiveLeftClick(Start.X, Start.Y, PlaySound);
            if (complete && menu == Game1.activeClickableMenu)
                menu.releaseLeftClick(End.X, End.Y);
            return true;
        }
        finally { Replaying = false; }
    }

    private void Reset()
    {
        Owner = null;
        Slot = default;
        Down = Second = ReleasePending = false;
    }
}
