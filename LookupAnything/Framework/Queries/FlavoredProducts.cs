using System;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using SObject = StardewValley.Object;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Bind the cached machine output to a selected primary ingredient, without running a machine.</summary>
internal static class FlavoredProducts
{
    // Match the source query too. A fixed bottle of wine from a custom recipe
    // must not acquire a flavor simply because the recipe also consumes fruit.
    internal static bool Supports(string? query, string outputId) =>
        query?.Contains("DROP_IN_ID", StringComparison.Ordinal) == true
        && outputId is "(O)348" or "(O)344" or "(O)350" or "(O)342" or "(O)DriedFruit" or "(O)DriedMushrooms";

    internal static SObject? TryCreate(RecipeModel recipe, Item? input)
    {
        if (!recipe.UsesIngredientFlavor || input is not SObject source || recipe.Ingredients.Length == 0)
            return null;

        try
        {
            if (!recipe.Ingredients[0].Matches(source) || recipe.ExceptIngredients.Any(slot => slot.Matches(source))
                || source.getOne() is not SObject sample || ReferenceEquals(source, sample))
                return null;

            // These are the game's factories used by the existing search index.
            // Use the raw ingredient, never its profession/quality-adjusted selling price.
            var factory = ItemRegistry.GetObjectTypeDefinition();
            SObject? product = recipe.OutputQualifiedItemId switch
            {
                "(O)348" => factory.CreateFlavoredWine(sample),
                "(O)344" => factory.CreateFlavoredJelly(sample),
                "(O)350" => factory.CreateFlavoredJuice(sample),
                "(O)342" => factory.CreateFlavoredPickle(sample),
                "(O)DriedFruit" => factory.CreateFlavoredDriedFruit(sample),
                "(O)DriedMushrooms" => factory.CreateFlavoredDriedMushroom(sample),
                _ => null
            };
            if (product == null || product.QualifiedItemId != recipe.OutputQualifiedItemId
                || ReferenceEquals(product, source) || ReferenceEquals(product, sample))
                return null;
            string? parent = product.GetPreservedItemId();
            if (parent != source.ItemId && parent != source.QualifiedItemId)
                return null;
            if (recipe.Processing?.CopyQuality == true)
                product.Quality = source.Quality;
            if (recipe.Quality is 0 or 1 or 2 or 4)
                product.Quality = recipe.Quality.Value;
            return product;
        }
        catch (Exception)
        {
            // An unsupported content pack should leave the base recipe available.
            return null;
        }
    }

    internal static string Describe(SObject product, int? unitPrice = null)
    {
        int price = unitPrice ?? product.sellToStorePrice();
        return product.DisplayName + " · " + (price > 0
            ? L($"{price}g/件", $"{price}g each")
            : L("无可用售价", "No sale price"));
    }
}
