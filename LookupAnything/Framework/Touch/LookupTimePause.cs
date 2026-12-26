using System;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Pathoschild.Stardew.LookupAnything.Components;
using StardewModdingAPI;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Pause single-player time only while one of our menus is active.
/// Never write the global pause flag or rewind the clock when a menu closes.</summary>
internal static class LookupTimePause
{
    private static Func<ModConfig>? GetConfig;

    public static void Install(string id, Func<ModConfig> getConfig, IMonitor monitor)
    {
        if (StardewModdingAPI.Constants.TargetPlatform != GamePlatform.Android || GetConfig != null)
            return;

        var harmony = new Harmony(id);
        // Prefer the normal time gate for world updates. Also guard the clock
        // itself for builds which advance it independently of that gate.
        bool gate = TryPatch("shouldTimePass", typeof(bool), [typeof(bool)], nameof(CheckTime), postfix: true)
            || TryPatch("shouldTimePass", typeof(bool), Type.EmptyTypes, nameof(CheckTime), postfix: true);
        bool clock = TryPatch("UpdateGameClock", typeof(void), [typeof(GameTime)], nameof(UpdateClock), postfix: false);
        if (gate || clock)
            GetConfig = getConfig;
        else
            monitor.LogOnce("Lookup time pause unavailable on this game build. Using the game's normal menu behavior.", LogLevel.Warn);

        // The mobile port may omit a method or change its signature. An
        // unsupported hook must not prevent the other hook or touch input.
        bool TryPatch(string name, Type result, Type[] args, string patchName, bool postfix)
        {
            try
            {
                MethodInfo? method = typeof(Game1).GetMethod(name,
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase,
                    null, args, null);
                if (method == null || method.ReturnType != result)
                    return false;

                var patch = new HarmonyMethod(typeof(LookupTimePause), patchName);
                if (postfix)
                    harmony.Patch(method, postfix: patch);
                else
                    harmony.Patch(method, prefix: patch);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    private static bool ShouldPause() =>
        Game1.activeClickableMenu is LookupMenu or SearchMenu
        && GetConfig?.Invoke().PauseTimeDuringLookup == true
        && Context.IsWorldReady && !Context.IsMultiplayer;

    private static void CheckTime(ref bool __result)
    {
        if (__result && ShouldPause())
            __result = false;
    }

    private static bool UpdateClock() => !ShouldPause();
}
