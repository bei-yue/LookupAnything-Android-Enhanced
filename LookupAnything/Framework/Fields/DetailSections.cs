namespace Pathoschild.Stardew.LookupAnything.Framework.Fields;

internal static class DetailSections
{
    public static ICustomField In(this ICustomField field, DetailGroup section)
    {
        if (field is GenericField row && row.Section == DetailGroup.Auto)
            row.Section = section;
        return field;
    }

    internal static DetailGroup Category(this ICustomField field) => field switch
    {
        GenericField { Section: not DetailGroup.Auto } row => row.Section,
        ItemRecipesField => DetailGroup.Recipes,
        ItemGiftTastesField or CharacterGiftTastesField or MovieTastesField => DetailGroup.Gifts,
        CharacterFriendshipField => DetailGroup.Friendship,
        ScheduleField => DetailGroup.Schedule,
        FishSpawnRulesField => DetailGroup.Habitat,
        FishPondDropsField => DetailGroup.Pond,
        ItemDropListField => DetailGroup.Drops,
        DataMiningField => DetailGroup.Raw,
        GenericField => DetailGroup.Basics,
        _ => DetailGroup.Other
    };
}
