using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Components;

internal partial class LookupMenu
{
    private readonly List<(Rectangle Area, object Entity)> InlineLinks = new();
    private readonly ISubjectRegistry Registry;
    private readonly ModConfig Settings;
    private readonly Action SaveAppearance;
    private readonly Func<IEnumerable<ICustomField>> History;
    private ICustomField[] AllFields;
    private Point? PressOrigin;
    private int InitialScroll;
    private long PressTime;
    private bool Dragging;
    private Point? FallbackRelease;
    private Point? LastPosition;

    internal void NotifyMove(Point point)
    {
        if (this.PressOrigin != null)
            this.MovePress(point.X, point.Y);
    }

    internal void NotifyRelease() => this.FallbackRelease = this.LastPosition ?? this.PressOrigin;

    private TextBox? FindBox;
    private string SearchTerm = "";
    private bool Directory;
    private bool Customize;
    private ICustomField? Focus;
    private Rectangle Viewport;
    internal string Title => this.Subject.Name;

    public override void leftClickHeld(int x, int y) => this.MovePress(x, y);

    private void MovePress(int x, int y)
    {
        if (this.PressOrigin is not Point start || x < 0 || y < 0)
            return;
        this.LastPosition = new Point(x, y);
        this.Dragging |= !MenuTouch.Near(start, new Point(x, y), this.Settings.DragDistance);
        if (this.Mobile)
            this.ScrollGesture(start, y);
        else if (this.Dragging)
            this.CurrentScroll = this.InitialScroll + start.Y - y;
    }

    public override void releaseLeftClick(int x, int y)
    {
        if (this.PressOrigin is not Point start)
            return;
        this.MovePress(x, y);
        Point end = this.LastPosition ?? start;
        this.FallbackRelease = this.LastPosition = this.PressOrigin = null;
        if (this.Mobile)
            this.EndGesture(end);
        else if (!this.Dragging && Environment.TickCount64 - this.PressTime < this.Settings.HoldTime)
            this.HandleLeftClick(start.X, start.Y);
    }

    private void RefreshRows()
    {
        if (this.Mobile)
        {
            this.LayoutDirty = true;
            this.Targets.Clear();
            this.Speed = this.Remainder = 0;
            this.Fields = (this.Directory ? this.Contents() : this.Sections()).ToArray();
        }
        else
        {
            this.CurrentScroll = 0;
            this.Fields = this.DisplayRows().ToArray();
        }
    }

    private LinkField Local(string label, string text, Action action) => new(label, text, () =>
    {
        action();
        this.RefreshRows();
        return null;
    });

    private IEnumerable<ICustomField> DisplayRows()
    {
        bool detail = this.Subject is not QueryPage;
        if (!this.Directory)
        {
            yield return this.Local("☰", this.Focus != null ? L("返回全部字段", "All fields") : L("目录 · 查找 · 返回路径", "Contents · Find · History"), () =>
            {
                if (this.Focus != null)
                    this.Focus = null;
                else
                    this.Directory = true;
            });
            if (this.Focus != null)
                yield return this.Focus;
            else
            {
                IEnumerable<ICustomField> rows = this.AllFields;
                if (detail)
                {
                    rows = rows.Where(f => !this.Settings.HiddenFields.Contains(f.Label)).OrderBy(f => !this.Settings.PinnedFields.Contains(f.Label));
                    if (this.Settings.CompactDetails)
                        rows = rows.Take(6);
                }
                foreach (var row in rows)
                    yield return row;
            }
            yield break;
        }

        yield return this.Local("‹", L("返回详情", "Details"), () =>
        {
            this.Directory = this.Customize = false;
            this.SearchTerm = "";
            this.FindBox = null;
        });
        foreach (var link in this.History())
            yield return link;
        yield return this.Local(L("查找", "Find"), L("查找当前页文字", "Find text on this page"), () =>
        {
            this.FindBox ??= new TextBox(Sprites.Textbox.Sheet, null, Game1.smallFont, Color.Black);
            this.SelectFind();
        });
        if (detail)
        {
            yield return this.Local(L("模式", "Mode"), this.Settings.CompactDetails ? L("简洁 · 前六行", "Compact · first six") : L("完整", "Full"), () =>
            {
                this.Settings.CompactDetails = !this.Settings.CompactDetails;
                this.SaveAppearance();
            });
            yield return this.Local(L("排列", "Layout"), this.Customize ? L("完成调整", "Done") : L("调整置顶和隐藏", "Pin or hide fields"), () => this.Customize = !this.Customize);
            if (this.Customize)
                yield return this.Local("↺", L("恢复默认排列和完整模式", "Reset layout and mode"), () =>
                {
                    this.Settings.HiddenFields = this.Settings.PinnedFields = [];
                    this.Settings.CompactDetails = false;
                    this.SaveAppearance();
                });
        }
        foreach (var field in this.AllFields)
        {
            if (this.SearchTerm.Length > 0 && !field.Label.Contains(this.SearchTerm, StringComparison.OrdinalIgnoreCase)
                && !(field.Value?.Any(t => t.Text?.Contains(this.SearchTerm, StringComparison.OrdinalIgnoreCase) == true) ?? false))
                continue;
            if (this.Customize)
            {
                bool pinned = this.Settings.PinnedFields.Contains(field.Label), hidden = this.Settings.HiddenFields.Contains(field.Label);
                yield return this.Local(pinned ? L("置顶", "Pinned") : hidden ? L("隐藏", "Hidden") : L("普通", "Normal"), field.Label, () =>
                {
                    this.Settings.PinnedFields = !pinned && !hidden ? this.Settings.PinnedFields.Append(field.Label).ToArray() : this.Settings.PinnedFields.Where(s => s != field.Label).ToArray();
                    this.Settings.HiddenFields = pinned ? this.Settings.HiddenFields.Append(field.Label).ToArray() : this.Settings.HiddenFields.Where(s => s != field.Label).ToArray();
                    this.SaveAppearance();
                });
            }
            else
            {
                string text = field.Value?.FirstOrDefault()?.Text ?? "";
                string name = field.Label + (text.Length == 0 ? "" : " · " + (text.Length > 32 ? text[..32] + "…" : text));
                yield return this.Local("›", name, () =>
                {
                    this.Focus = field;
                    this.Directory = false;
                    this.FindBox = null;
                    this.SearchTerm = "";
                });
            }
        }
    }

    private void SelectFind()
    {
        if (this.FindBox == null)
            return;
        this.FindBox.Selected = true;
        if (Constants.TargetPlatform == GamePlatform.Android || Game1.options.gamepadControls)
            Game1.showTextEntry(this.FindBox);
    }

    private void UpdateRows()
    {
        if (this.FallbackRelease is Point pt)
        {
            this.FallbackRelease = null;
            this.releaseLeftClick(pt.X, pt.Y);
        }
        if (this.Subject is QueryPage { Dirty: true } page)
        {
            this.Focus = null;
            this.CurrentScroll = 0;
            this.Measured.Clear();
            try
            {
                this.AllFields = page.GetData().Where(f => f.HasValue).ToArray();
            }
            catch (Exception)
            {
                this.AllFields = [new GenericField("?", L("此规则无法解析，请返回上页。", "Unsupported data. Return to the previous page."))];
            }
            this.RefreshRows();
        }
        if (this.FindBox != null && this.SearchTerm != this.FindBox.Text)
        {
            this.SearchTerm = this.FindBox.Text ?? "";
            this.CurrentScroll = 0;
            this.RefreshRows();
        }
    }
}
