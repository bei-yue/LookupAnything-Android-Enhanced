using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.LookupAnything.Framework.DataMinedValues;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups;

/// <summary>A read-only drill-down. Changes to filters rebuild just this page.</summary>
internal sealed class QueryPage : ISubject
{
    private readonly Func<QueryPage, IEnumerable<ICustomField>> Rows;
    private int Offset;
    internal Func<QueryPage>? Open { get; init; }
    public bool Dirty { get; private set; }
    public string Name { get; }
    public string? Description { get; }
    public string? Type => null;
    public QueryPage(string name, Func<QueryPage, IEnumerable<ICustomField>> rows, string? description = null)
    {
        this.Name = name;
        this.Rows = rows;
        this.Description = description;
    }

    public IEnumerable<ICustomField> GetData()
    {
        this.Dirty = false;
        return this.Rows(this);
    }

    public LinkField Toggle(string label, string value, Action change) => new(label, value, () =>
    {
        this.Offset = 0;
        change();
        this.Dirty = true;
        return null;
    });

    public IEnumerable<ICustomField> List(IEnumerable<ICustomField> source)
    {
        const int size = 25;
        var rows = source.Skip(this.Offset).Take(size + 1).ToArray();
        if (rows.Length == 0)
            yield return new GenericField("—", L("没有符合要求的结果", "No matches"));
        int start = this.Offset;
        if (start > 0)
            yield return this.Toggle("▲", L("上一页", "Previous"), () => this.Offset = start - size);
        foreach (var row in rows.Take(size))
            yield return row;
        if (rows.Length > size)
            yield return this.Toggle("▼", L("下一页", "Next"), () => this.Offset = start + size);
    }

    public IEnumerable<IDataMinedValue> GetDataMinedValues() => [];
    public bool DrawPortrait(SpriteBatch spriteBatch, Vector2 position, Vector2 size) => false;
    public static string L(string zh, string en) => LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.zh ? zh : en;
}
