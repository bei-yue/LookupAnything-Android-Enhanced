using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.LookupAnything.Framework;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Components;

/// <summary>Wrap once per layout. Each visible run carries the same entity as its source snippet.</summary>
internal sealed class DetailText
{
    internal readonly record struct Run(string Text, Color Color, bool Bold, object? Entity, Rectangle Bounds);
    internal readonly List<Run> Runs = [];
    public int Height { get; }
    public int Width { get; }

    internal DetailText(SpriteFont font, string text, int width, Color color, bool bold = false)
        : this(font, [new FormattedText(text, color, bold)], width) { }

    internal DetailText(SpriteFont font, IFormattedText[]? parts, int width)
    {
        if (parts == null)
            return;
        width = Math.Max(1, width);
        int line = (int)Math.Ceiling(font.MeasureString("Ag").Y) + 4;
        int x = 0, y = 0;
        foreach (var part in parts)
        {
            if (string.IsNullOrEmpty(part.Text))
                continue;
            object? entity = (part as FormattedText?)?.Entity;
            bool nextLine = false;
            foreach (string paragraph in part.Text.Replace("\r", "").Split('\n'))
            {
                if (nextLine)
                {
                    x = 0;
                    y += line;
                }
                nextLine = true;
                string rest = paragraph;
                if (entity != null && x > 0 && font.MeasureString(rest).X > width - x)
                {
                    y += line;
                    x = 0;
                }
                while (rest.Length > 0)
                {
                    int fit = FittingLength(font, rest, width - x);
                    if (fit == 0 && x > 0)
                    {
                        x = 0;
                        y += line;
                        continue;
                    }
                    if (fit == 0)
                        fit = StringInfo.GetNextTextElement(rest).Length;
                    if (fit < rest.Length)
                    {
                        int space = rest.LastIndexOf(' ', fit - 1);
                        if (space > fit / 2)
                            fit = space + 1;
                    }
                    string slice = rest[..fit];
                    int w = (int)Math.Ceiling(font.MeasureString(slice).X);
                    this.Runs.Add(new Run(slice, part.Color ?? Color.Black, part.Bold, entity, new Rectangle(x, y, w, line)));
                    x += w;
                    this.Width = Math.Max(this.Width, x);
                    this.Height = y + line;
                    rest = rest[fit..];
                    if (rest.Length > 0)
                    {
                        y += line;
                        x = 0;
                    }
                }
            }
        }
    }

    private static int FittingLength(SpriteFont font, string text, int width)
    {
        if (font.MeasureString(text).X <= width)
            return text.Length;
        var starts = StringInfo.ParseCombiningCharacters(text);
        int lo = 0, hi = starts.Length;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (font.MeasureString(text[..starts[mid]]).X <= width)
                lo = mid;
            else
                hi = mid;
        }
        return starts[lo];
    }

    internal static string Shorten(SpriteFont font, string text, int width)
    {
        if (width <= 0 || text.Length == 0)
            return "";
        if (font.MeasureString(text).X <= width)
            return text;
        int fit = FittingLength(font, text, width - (int)font.MeasureString("…").X);
        return fit == 0 ? "" : text[..fit] + "…";
    }

    internal void Draw(SpriteBatch batch, SpriteFont font, int x, int y, Rectangle clip,
        List<(Rectangle Area, object Entity)> links)
    {
        foreach (var run in this.Runs)
        {
            Rectangle area = run.Bounds;
            area.Offset(x, y);
            if (area.Top >= clip.Bottom)
                break;
            if (area.Bottom <= clip.Top)
                continue;
            var at = new Vector2(area.X, area.Y);
            if (run.Bold)
                Utility.drawBoldText(batch, run.Text, font, at, run.Color, 1);
            else
                batch.DrawString(font, run.Text, at, run.Color);
            if (run.Entity != null)
                links.Add((Rectangle.Intersect(area, clip), run.Entity));
        }
    }
}
