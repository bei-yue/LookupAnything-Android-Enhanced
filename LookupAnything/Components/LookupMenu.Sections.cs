using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups.Tiles;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Components;

internal partial class LookupMenu
{
    private bool Mobile => Constants.TargetPlatform == GamePlatform.Android && this.Settings.AndroidDetails;
    private readonly Dictionary<DetailGroup, bool> Folded = [];
    private DetailGroup? JumpGroup;
    private int SavedReading, SavedDirectory;
    private ICustomField? Jump;
    private bool ShowAll;
    private bool CloseChain;
    internal bool ClosingChain => this.CloseChain;
    private sealed class SectionHeader(DetailGroup id, string name, int count) : GenericField(name, count.ToString())
    {
        public readonly DetailGroup Id = id;
    }

    private static string SectionName(DetailGroup group) => group switch
    {
        DetailGroup.Pinned => L("置顶","Pinned"),
        DetailGroup.Water => L("水域信息","Fishing spot"),
        DetailGroup.Available => L("当前已知条件符合","Known checks pass"),
        DetailGroup.Unmet => L("当前条件不符合","Requirements not met"),
        DetailGroup.Seasonal => L("其他季节","Other seasons"),
        DetailGroup.Uncertain => L("特殊条件与未知规则","Special or unknown rules"),
        DetailGroup.Basics => L("基础信息","Overview"),
        DetailGroup.Status => L("当前状态","Status"),
        DetailGroup.Acquisition => L("获取方式","Acquisition"),
        DetailGroup.Processing => L("加工品售价","Processed goods"),
        DetailGroup.Growth => L("种植与生长预测","Growth forecast"),
        DetailGroup.Harvest => L("产量与收益","Harvest and value"),
        DetailGroup.Habitat => L("捕获条件与水域","Fishing conditions"),
        DetailGroup.Combat => L("战斗属性","Combat"),
        DetailGroup.Friendship => L("好感与互动","Friendship"),
        DetailGroup.Owned => L("持有情况","Inventory"),
        DetailGroup.Uses => L("用途与加工","Uses and processing"),
        DetailGroup.Recipes => L("配方与材料","Recipes"),
        DetailGroup.Gifts => L("送礼与喜好","Gifts"),
        DetailGroup.Schedule => L("行程","Schedule"),
        DetailGroup.Collection => L("献祭、收集与任务","Bundles and goals"),
        DetailGroup.Pond => L("鱼塘","Fish pond"),
        DetailGroup.Drops => L("掉落与概率","Drops"),
        DetailGroup.Raw => L("原始数据","Raw data"),
        _ => L("其他信息","Other")
    };

    private bool IsFolded(DetailGroup group) => this.Settings.AndroidCollapseGroups &&
        (this.Folded.TryGetValue(group, out bool folded) ? folded : DetailRules.Folded(group, this.Settings));

    private void ToggleSection(SectionHeader header)
    {
        if (!this.Settings.AndroidCollapseGroups)
            return;
        bool folded = !this.IsFolded(header.Id);
        this.Folded[header.Id] = folded;
        if (this.Settings.AndroidRememberGroups)
        {
            this.Settings.AndroidGroupStates ??= new();
            this.Settings.AndroidGroupStates[header.Id.ToString()] = folded;
            this.SaveAppearance();
        }
        this.RefreshRows();
    }

    private DetailGroup GroupOf(ICustomField field) =>
        this.Settings.PinnedFields.Contains(field.Label) ? DetailGroup.Pinned : field.Category();

    private IEnumerable<ICustomField> Sections()
    {
        if (this.Focus != null)
        {
            yield return this.Focus;
            yield break;
        }
        if (this.Subject is QueryPage)
        {
            foreach (var row in this.AllFields)
                yield return row;
            yield break;
        }
        var sorted = this.AllFields.Where(f => !this.Settings.HiddenFields.Contains(f.Label))
            .OrderBy(f => this.Subject is WaterSubject && !this.Settings.AndroidFishFirst && this.GroupOf(f) is >= DetailGroup.Available and <= DetailGroup.Uncertain
                ? (int)DetailGroup.Available : (int)this.GroupOf(f)).ToArray();
        bool compact = this.Settings.CompactDetails && !this.ShowAll && this.Subject is not WaterSubject;
        foreach (var group in (compact ? sorted.Take(6) : sorted.AsEnumerable()).GroupBy(this.GroupOf))
        {
            var header = new SectionHeader(group.Key, SectionName(group.Key), group.Count());
            if (this.JumpGroup == group.Key)
            {
                this.Jump = header;
                this.JumpGroup = null;
            }
            yield return header;
            if (!this.IsFolded(group.Key))
                foreach (var row in group)
                    yield return row;
        }
        if (compact && sorted.Length > 6)
            yield return this.Local("+", L("显示全部字段", "Show all fields"), () => this.ShowAll = true);
        if (sorted.Length == 0)
            yield return new GenericField("", L("没有可见字段，可在目录中调整显示。", "No visible fields. Change visibility in Contents."));
    }

    private void OpenTools(bool find)
    {
        if (!this.Directory)
        {
            this.SavedReading = this.CurrentScroll;
            this.Directory = true;
        }
        this.Customize = false;
        this.CurrentScroll = 0;
        if (find)
        {
            this.FindBox ??= new TextBox(Sprites.Textbox.Sheet, null, Game1.smallFont, Color.Black);
            this.SelectFind();
        }
        else
            this.EndFind();
        this.RefreshRows();
    }

    private void EndFind()
    {
        if (this.FindBox != null)
            this.FindBox.Selected = false;
        this.FindBox = null;
        this.SearchTerm = "";
    }

    private void LeaveTools()
    {
        this.EndFind();
        this.Directory = this.Customize = false;
        this.Focus = null;
        this.CurrentScroll = this.SavedReading;
    }

    private void Locate(ICustomField field)
    {
        this.LeaveTools();
        this.ShowAll = true;
        if (this.Subject is not QueryPage)
        {
            this.Folded[this.GroupOf(field)] = false;
            if (this.Settings.HiddenFields.Contains(field.Label))
                this.Focus = field;
        }
        this.Jump = field;
    }

    private IEnumerable<ICustomField> Contents()
    {
        if (this.FindBox != null)
        {
            bool found = false;
            foreach (var row in this.AllFields)
            {
                string text = string.Concat(row.Value?.Select(t => t.Text) ?? []);
                if (!row.Label.Contains(this.SearchTerm, StringComparison.OrdinalIgnoreCase) && !text.Contains(this.SearchTerm, StringComparison.OrdinalIgnoreCase))
                    continue;
                found = true;
                string preview = DetailText.Shorten(Game1.smallFont, text, Math.Max(120, this.width - 130));
                yield return this.Local("›", row.Label + (text.Length > 0 ? " · " + preview : ""), () => this.Locate(row));
            }
            if (!found)
                yield return new GenericField("", L("本页没有匹配内容", "No matches on this page"));
            yield break;
        }
        foreach (var link in this.History())
            yield return link;
        if (this.Subject is not QueryPage)
        {
            if (!this.Customize)
            {
                foreach (var group in this.AllFields.Where(r => !this.Settings.HiddenFields.Contains(r.Label)).GroupBy(this.GroupOf).OrderBy(g => g.Key))
                    yield return this.Local("›", SectionName(group.Key) + $"  ({group.Count()})", () => { this.Locate(group.First()); this.JumpGroup = group.Key; });
                if (this.Subject is not WaterSubject)
                    yield return this.Local(L("模式","Mode"), this.Settings.CompactDetails ? L("简洁","Compact") : L("完整","Full"), () =>
                    {
                        this.Settings.CompactDetails = !this.Settings.CompactDetails;
                        this.ShowAll = false;
                        this.SaveAppearance();
                    });
            }
            yield return this.Local(L("排列", "Layout"), this.Customize ? L("完成调整", "Done") : L("置顶、隐藏或恢复默认", "Pin, hide or reset"), this.ToggleCustomize);
            if (this.Customize)
            {
                yield return this.Local("↺", L("恢复默认排列、分组和完整模式", "Reset layout and sections"), () =>
                {
                    this.Settings.HiddenFields = this.Settings.PinnedFields = [];
                    this.Settings.CompactDetails = false;
                    this.Settings.AndroidGroupStates?.Clear();
                    this.Folded.Clear();
                    this.SaveAppearance();
                });
                foreach (var row in this.AllFields.DistinctBy(r => r.Label))
                {
                    bool pinned = this.Settings.PinnedFields.Contains(row.Label), hidden = this.Settings.HiddenFields.Contains(row.Label);
                    yield return this.Local(pinned ? L("置顶","Pinned") : hidden ? L("隐藏","Hidden") : L("普通","Normal"), row.Label, () =>
                    {
                        this.Settings.PinnedFields = !pinned && !hidden ? this.Settings.PinnedFields.Append(row.Label).ToArray() : this.Settings.PinnedFields.Where(s => s != row.Label).ToArray();
                        this.Settings.HiddenFields = pinned ? this.Settings.HiddenFields.Append(row.Label).ToArray() : this.Settings.HiddenFields.Where(s => s != row.Label).ToArray();
                        this.SaveAppearance();
                    });
                }
            }
        }
        else
            foreach (var row in this.AllFields)
                yield return this.Local("›", row.Label + " · " + row.Value?.FirstOrDefault()?.Text, () => this.Locate(row));
    }

    private void ToggleCustomize()
    {
        if (this.Customize)
            this.CurrentScroll = this.SavedDirectory;
        else
        {
            this.SavedDirectory = this.CurrentScroll;
            this.CurrentScroll = 0;
        }
        this.Customize = !this.Customize;
    }

    private void GoBack()
    {
        if (this.FindBox?.Selected == true)
        {
            this.FindBox.Selected = false;
            return;
        }
        if (this.Customize)
            this.ToggleCustomize();
        else if (this.Directory || this.Focus != null)
            this.LeaveTools();
        else
        {
            this.QueueExit();
            return;
        }
        this.RefreshRows();
    }
}
