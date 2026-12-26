using System;
using System.Collections.Generic;
using Pathoschild.Stardew.LookupAnything.Components;
using StardewValley.Menus;

namespace Pathoschild.Stardew.LookupAnything.Framework;

internal static class DetailStack
{
    // Called after the active menu's cleanup. Dispose top-down so the root lookup
    // restores its original HUD state last. Leave the host menu intact.
    public static void CloseLookups(Stack<IClickableMenu> stack)
    {
        while (stack.Count > 0 && stack.Peek() is LookupMenu or SearchMenu)
        {
            var skipped = stack.Pop();
            (skipped as IDisposable)?.Dispose();
        }
    }
}
