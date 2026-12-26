using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.Common;

namespace Pathoschild.Stardew.LookupAnything.Components;

/// <summary>A small pixel-art button drawn in HUD coordinates. No external texture dependency.</summary>
internal static class TouchLens
{
    public static void Draw(SpriteBatch batch, Rectangle bounds, bool armed)
    {
        if (bounds.Width == 0)
            return;
        Color border = new(65, 36, 29);
        Color rim = new(255, 210, 124);
        Color fill = armed ? new(34, 138, 64) : new(85, 91, 103);
        Color glass = armed ? new(171, 255, 159) : new(185, 218, 234);

        void Box(int x, int y, int w, int h, Color color)
        {
            int left = x * bounds.Width / 20, top = y * bounds.Height / 20;
            batch.Draw(CommonHelper.Pixel, new Rectangle(bounds.X + left, bounds.Y + top,
                (x + w) * bounds.Width / 20 - left, (y + h) * bounds.Height / 20 - top), color);
        }

        Box(2, 0, 16, 20, border);
        Box(0, 2, 20, 16, border);
        Box(2, 1, 16, 18, rim);
        Box(1, 2, 18, 16, rim);
        Box(2, 2, 16, 16, fill);
        Box(3, 2, 14, 1, Color.White * 0.4f);
        for (int i = 10; i < 15; i++)
            Box(i, i, 3, 3, border);
        for (int i = 12; i < 16; i++)
            Box(i, i, 1, 1, rim);
        Box(6, 4, 5, 9, border);
        Box(4, 6, 9, 5, border);
        Box(5, 5, 7, 7, border);
        Box(6, 5, 5, 7, glass);
        Box(5, 6, 7, 5, glass);
        Box(6, 7, 1, 2, Color.White);
        Box(7, 6, 2, 1, Color.White);
    }
}
