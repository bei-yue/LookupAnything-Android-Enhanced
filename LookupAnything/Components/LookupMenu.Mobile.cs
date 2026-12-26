using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using StardewValley;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Components;

internal partial class LookupMenu
{
    private enum Control { Back, Title, Contents, Find, Close, Input, Row, Entity, Link, Outside }
    private readonly record struct Hit(Control Kind, Rectangle Area, object? Value = null);
    private readonly List<Hit> Targets = [];
    private readonly List<MobileRow> Rows = [];
    private readonly Dictionary<ICustomField, int> Measured = new(ReferenceEqualityComparer.Instance);
    private SpriteBatch? MobileBatch;
    private RasterizerState? Clip;
    private SpriteFont? LayoutFont;
    private int LayoutWidth, RowMin, TotalHeight;
    private Rectangle Track, Thumb;
    private bool LayoutDirty = true;
    private string ShortTitle = "";
    private static readonly Color Ink = new(78, 42, 22);
    private static readonly Color Accent = new(29, 68, 128);

    private sealed class MobileRow
    {
        internal readonly ICustomField Field;
        internal readonly DetailText Label;
        internal readonly DetailText? Value;
        internal readonly int ValueX, ValueY, ValueWidth, Icon;
        internal readonly bool Custom;
        internal int Top, Height;

        public MobileRow(ICustomField field, SpriteFont font, int width, int min, bool folded, bool canFold)
        {
            this.Field = field;
            if (field is SectionHeader section)
            {
                string prefix = canFold ? (folded ? "+ " : "− ") : "";
                this.Label = new DetailText(font, prefix + section.Label + "  (" + section.Value![0].Text + ")", width - 18, Ink, true);
                this.Height = Math.Max(min, this.Label.Height + 14);
                return;
            }

            var text = field.ExpandLink?.Value ?? field.Value;
            this.Custom = field.ExpandLink == null && field is CharacterFriendshipField or CheckboxListField or ColorField
                or FishPondDropsField or ItemDropListField or ItemIconListField or ItemRecipesField or PercentageBarField;
            int usable = Math.Max(1, width - 24);
            int labelSize = (int)Math.Ceiling(font.MeasureString(field.Label).X);
            this.Icon = field is ItemIconField ? 38 : 0;
            int length = this.Custom ? 0 : (int)(text?.Sum(p => font.MeasureString(p.Text ?? "").X) ?? 0) + this.Icon;
            bool stacked = labelSize == 0 || DetailScroll.Stack(usable, labelSize, length, this.Custom);
            this.Label = new DetailText(font, field.Label, stacked ? usable : usable / 3, Ink);
            this.ValueX = stacked ? 0 : usable / 3 + 8;
            this.ValueY = stacked && labelSize > 0 ? this.Label.Height + 4 : 0;
            this.ValueWidth = Math.Max(1, usable - this.ValueX - this.Icon);
            if (!this.Custom)
                this.Value = new DetailText(font, text, this.ValueWidth);
            this.Height = Math.Max(min, 14 + Math.Max(this.Label.Height, this.ValueY + Math.Max(this.Icon, this.Value?.Height ?? min)));
        }
    }

    private void PrepareRows(SpriteFont font, int width, int titleSpace)
    {
        if (this.LayoutWidth != width || this.LayoutFont != font)
        {
            this.LayoutWidth = width;
            this.LayoutFont = font;
            this.LayoutDirty = true;
            this.Measured.Clear();
        }
        if (!this.LayoutDirty)
            return;

        this.ShortTitle = DetailText.Shorten(font, this.Title, titleSpace);
        this.Rows.Clear();
        this.TotalHeight = 0;
        void Add(ICustomField field)
        {
            var row = new MobileRow(field, font, width, this.RowMin,
                field is SectionHeader h && this.IsFolded(h.Id), this.Settings.AndroidCollapseGroups);
            if (row.Custom && this.Measured.TryGetValue(field, out int height))
                row.Height = height;
            row.Top = this.TotalHeight;
            this.TotalHeight += row.Height;
            this.Rows.Add(row);
        }
        if (!this.Directory && this.Focus == null)
        {
            string summary = string.Join(" · ", new[] { this.ShortTitle != this.Title ? this.Title : null, this.Subject.Type, this.Subject.Description }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            if (summary.Length > 0)
                Add(new GenericField("", summary));
        }
        foreach (var field in this.Fields)
            if (field.HasValue)
                Add(field);
        this.LayoutDirty = false;
    }

    private void PaintNavigation(SpriteBatch batch, SpriteFont font, Rectangle rect, int button, Rectangle frame, bool portrait)
    {
        int left = rect.Left, right = rect.Right;
        void DrawButton(Control kind, string text, Rectangle area)
        {
            var size = font.MeasureString(text);
            if (this.PressOrigin.HasValue && !this.Dragging && area.Contains(this.PressOrigin.Value))
                batch.DrawLine(area.X, area.Y, new Vector2(area.Width, area.Height), Ink * 0.14f);
            batch.DrawString(font, text, new Vector2(area.Center.X - size.X / 2, area.Center.Y - size.Y / 2), kind == Control.Close ? Color.DarkRed : Accent);
            this.Targets.Add(new Hit(kind, Rectangle.Intersect(area, frame)));
        }
        bool small = button < font.MeasureString(L("目录","Contents")).X + 8;
        DrawButton(Control.Back, small ? "<" : L("返回","Back"), new Rectangle(left, rect.Y, button, rect.Height));
        DrawButton(Control.Close, "×", new Rectangle(right - button, rect.Y, button, rect.Height));
        DrawButton(Control.Find, small ? "?" : L("查找","Find"), new Rectangle(right - 2*button, rect.Y, button, rect.Height));
        DrawButton(Control.Contents, small ? "≡" : L("目录","Contents"), new Rectangle(right - 3*button, rect.Y, button, rect.Height));
        var title = new Rectangle(left + button, rect.Y, rect.Width - 4*button, rect.Height);
        int sx = title.X + 4 + (portrait ? 46 : 0);
        batch.DrawString(font, this.ShortTitle, new Vector2(sx, rect.Center.Y - font.MeasureString("Ag").Y / 2), Ink);
        this.Targets.Add(new Hit(Control.Title, Rectangle.Intersect(title, frame)));
        batch.DrawLine(left, rect.Bottom - 2, new Vector2(rect.Width, 2), Ink * 0.50f);
    }

    private void PaintRow(SpriteBatch batch, SpriteFont font, MobileRow row, int y)
    {
        var field = row.Field;
        int x = this.Viewport.Left, width = this.Viewport.Width;
        var bounds = new Rectangle(x, y, width, row.Height);
        if (field is SectionHeader)
        {
            batch.DrawLine(x, y + 2, new Vector2(width, row.Height - 4), Ink * 0.12f);
            row.Label.Draw(batch, font, x+9, y+(row.Height-row.Label.Height)/2, this.Viewport, this.InlineLinks);
            if (this.Settings.AndroidCollapseGroups)
                this.Targets.Add(new Hit(Control.Row, Rectangle.Intersect(bounds, this.Viewport), field));
            return;
        }

        int dx = x + 10, dy = y + 7;
        int vx = dx + row.ValueX, vy = dy + row.ValueY;
        bool single = field is LinkField or ItemIconField || field.ExpandLink != null;
        if (single && this.PressOrigin.HasValue && !this.Dragging && bounds.Contains(this.PressOrigin.Value))
            batch.DrawLine(x, y, new Vector2(width, row.Height), Accent * 0.12f);
        row.Label.Draw(batch, font, dx, row.ValueY > 0 ? dy : y + (row.Height - row.Label.Height)/2, this.Viewport, this.InlineLinks);
        if (row.Custom)
        {
            // These fields own their sprites and link rectangles. Learn their full
            // height on first appearance, then skip the entire row when offscreen.
            Vector2 size = field.DrawValue(batch, font, new Vector2(vx,vy), row.ValueWidth, float.MaxValue) ?? Vector2.Zero;
            int height = Math.Max(this.RowMin, row.ValueY + (int)Math.Ceiling(size.Y) + 14);
            if (row.Height != height)
            {
                this.TotalHeight += height - row.Height;
                row.Height = height;
                this.Measured[field] = height;
                bounds.Height = height;
            }
            if (field is GenericField custom)
                foreach (var link in custom.DrawnLinks)
                {
                    var visible = Rectangle.Intersect(Rectangle.Intersect(link.PixelArea, bounds), this.Viewport);
                    if (visible.Width > 0 && visible.Height > 0)
                        this.Targets.Add(new Hit(Control.Link, visible, link.Subject));
                }
        }
        else if (row.Value is { } value)
        {
            if (row.ValueY == 0)
                vy = y + (row.Height - Math.Max(row.Icon, value.Height)) / 2;
            if (field is ItemIconField icon)
                batch.DrawSpriteWithin(icon.Sprite, vx, vy, new Vector2(32));
            value.Draw(batch, font, vx + row.Icon, vy, this.Viewport, this.InlineLinks);
            if (single && field.MayHaveLinks)
            {
                var hit = this.Settings.AndroidRowTap ? bounds : new Rectangle(vx, vy, value.Width + row.Icon, Math.Max(value.Height,row.Icon));
                this.Targets.Add(new Hit(Control.Row, Rectangle.Intersect(hit, this.Viewport), field));
                batch.DrawString(font, "›", new Vector2(bounds.Right - 14, y + (row.Height - font.MeasureString("›").Y)/2), Accent);
            }
        }
        batch.DrawLine(x + 6, bounds.Bottom - 1, new Vector2(width - 12, 1), Ink * 0.22f);
    }

    private void DrawMobile(int x, int y, SpriteFont font)
    {
        var device = Game1.graphics.GraphicsDevice;
        this.MobileBatch ??= new SpriteBatch(device);
        this.Clip ??= new RasterizerState { ScissorTestEnable = true };
        var batch = this.MobileBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.PointClamp);
        this.Theme.Background.Draw(batch, x, y, this.width, this.height);
        batch.End();
        var previous = device.ScissorRectangle;
        var frame = Rectangle.Intersect(new Rectangle(x+15, y+15, this.width-30, this.height-30), device.Viewport.Bounds);
        this.Targets.Clear();
        if (frame.Width < 150 || frame.Height < 110)
            return;
        this.RowMin = Math.Clamp(this.Settings.AndroidRowHeight, 48, 96);
        int navHeight = Math.Min(Math.Max(this.RowMin, 56), frame.Height/2);
        int button = Math.Min(Math.Max(68, (int)font.MeasureString(L("目录","Contents")).X+16), frame.Width / 6);
        int bar = this.Settings.AndroidScrollBar ? Math.Min(48, frame.Width / 8) : 0;
        int body = frame.Width - bar;
        int title = frame.Width - 4*button;
        this.PrepareRows(font, body, title - (title >= 130 ? 54 : 8));
        int fixedHeight = this.Settings.AndroidStickyHeader || this.Directory ? navHeight : 0;
        int input = this.FindBox?.Height ?? 0;
        int view = Math.Max(1, frame.Height - fixedHeight - input);
        int extra = navHeight - fixedHeight;
        this.MaxScroll = Math.Max(0, this.TotalHeight + extra - view);
        if (this.Jump != null)
        {
            var destination = this.Rows.FirstOrDefault(r => r.Field == this.Jump);
            if (destination != null)
                this.CurrentScroll = extra + destination.Top;
            this.Jump = null;
        }
        this.CurrentScroll = Math.Clamp(this.CurrentScroll,0,this.MaxScroll);
        int shift = extra == 0 ? 0 : this.CurrentScroll;
        var header = new Rectangle(frame.X, frame.Y-shift,frame.Width,navHeight);
        int top = Math.Max(header.Bottom,frame.Y) + input;
        this.Viewport = new Rectangle(frame.X, top, body, Math.Max(1,frame.Bottom-top));
        int origin = frame.Y + navHeight + input - this.CurrentScroll;
        this.Track = this.Thumb = Rectangle.Empty;
        try
        {
            // Some upstream portraits draw a fixed 64px item, ignoring size.
            // Render at the original 70px scale and fit the whole slot in the header.
            bool portrait = false;
            var slot = new Rectangle(header.Left + button + 4, header.Center.Y - 20, 40, 40);
            if (title >= 130 && slot.Bottom > frame.Top)
            {
                var clip = Rectangle.Intersect(frame, slot);
                var transform = Matrix.CreateScale(40f / 70f, 40f / 70f, 1f) * Matrix.CreateTranslation(slot.X, slot.Y, 0);
                device.ScissorRectangle = clip;
                batch.Begin(SpriteSortMode.Deferred,this.ContentBlendState,SamplerState.PointClamp,null,this.Clip,null,transform);
                portrait = this.Subject.DrawPortrait(batch, Vector2.Zero, new Vector2(70));
                device.ScissorRectangle = clip;
                batch.End();
            }
            device.ScissorRectangle = frame;
            batch.Begin(SpriteSortMode.Deferred,this.ContentBlendState,SamplerState.PointClamp,null,this.Clip);
            if (header.Bottom > frame.Top)
                this.PaintNavigation(batch,font,header,button,frame,portrait);
            if (this.FindBox is { } box)
            {
                box.X = frame.X;
                box.Y = header.Bottom;
                box.Width = body;
                box.Draw(batch);
                this.Targets.Add(new Hit(Control.Input,new Rectangle(box.X,box.Y,box.Width,box.Height)));
            }
            batch.End();

            device.ScissorRectangle = Rectangle.Intersect(frame, this.Viewport);
            batch.Begin(SpriteSortMode.Deferred,this.ContentBlendState,SamplerState.PointClamp,null,this.Clip);
            int offset = 0;
            foreach (var row in this.Rows)
            {
                row.Top = offset;
                int ry = origin + offset;
                if (ry < frame.Bottom && ry + row.Height > top)
                    this.PaintRow(batch,font,row,ry);
                offset += row.Height;
            }
            batch.End();
            foreach (var (area, entity) in this.InlineLinks)
                this.Targets.Add(new Hit(Control.Entity, area, entity));
            this.MaxScroll = Math.Max(0, this.TotalHeight + extra - view);
            if (bar > 0 && this.MaxScroll > 0)
            {
                this.Track = new Rectangle(frame.Right - bar, top, bar, this.Viewport.Height);
                int h = DetailScroll.ThumbHeight(this.Track.Height,this.MaxScroll);
                int pos = DetailScroll.Offset(this.CurrentScroll,this.MaxScroll,this.Track.Height-h);
                this.Thumb = new Rectangle(this.Track.Left,this.Track.Top+pos,bar,h);
                device.ScissorRectangle = frame;
                batch.Begin(SpriteSortMode.Deferred,this.ContentBlendState,SamplerState.PointClamp,null,this.Clip);
                batch.DrawLine(this.Track.Center.X-2,top,new Vector2(4,this.Track.Height),Ink*0.20f);
                batch.DrawLine(this.Track.Center.X-6,this.Thumb.Y,new Vector2(12,h),Ink*0.72f);
                batch.End();
            }
        }
        finally
        {
            device.ScissorRectangle = previous;
        }
    }
}
