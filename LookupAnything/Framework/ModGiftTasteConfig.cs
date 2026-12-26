namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>As part of <see cref="ModConfig"/>, which gift taste levels to show in NPC and item lookups.</summary>
internal class ModGiftTasteConfig
{
    /// <summary>Whether to show loved gifts.</summary>
    public bool Loved { get; set; } = true;

    /// <summary>Whether to show liked gifts.</summary>
    public bool Liked { get; set; } = true;

    /// <summary>Whether to show neutral gifts.</summary>
    public bool Neutral { get; set; }

    /// <summary>Whether to show disliked gifts.</summary>
    public bool Disliked { get; set; }

    /// <summary>Whether to show hated gifts.</summary>
    public bool Hated { get; set; }

    internal bool Includes(Constants.GiftTaste taste) => taste switch
    {
        Constants.GiftTaste.Love => this.Loved,
        Constants.GiftTaste.Like => this.Liked,
        Constants.GiftTaste.Neutral => this.Neutral,
        Constants.GiftTaste.Dislike => this.Disliked,
        Constants.GiftTaste.Hate => this.Hated,
        _ => false
    };
    internal static string Title(Constants.GiftTaste taste) => Lookups.QueryPage.L(taste switch
    {
        Constants.GiftTaste.Love => "最爱",
        Constants.GiftTaste.Like => "喜欢",
        Constants.GiftTaste.Neutral => "普通",
        Constants.GiftTaste.Dislike => "不喜",
        _ => "讨厌"
    }, taste.ToString());
}
