using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using StardewValley.Buildings;

namespace Pathoschild.Stardew.LookupAnything;

internal partial class GameHelper
{
    private AcquisitionIndex? AcquisitionCache;
    private ILookup<string, RecipeModel>? AcquisitionRecipeCache;

    internal static string? AcquisitionLiteral(string raw)
    {
        try
        {
            string? id = ItemRegistry.QualifyItemId(raw);
            return id != null && ItemRegistry.Exists(id) ? id : null;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Load the game's patched runtime assets via existing DataLoader. Reflection isolates
    /// optional loaders from differences between desktop and Android's game assemblies.</summary>
    private static object? AcquisitionData(string name)
    {
        var method = typeof(DataLoader).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == 1
                && m.GetParameters()[0].ParameterType.IsInstanceOfType(Game1.content));
        if (method != null) return method.Invoke(null,[Game1.content]);
        return null;
    }

    internal AcquisitionIndex GetAcquisitionIndex()
    {
        if (this.AcquisitionCache != null) return this.AcquisitionCache;
        var index = new AcquisitionIndex(AcquisitionLiteral);
        foreach (string asset in new[] {"Shops","Crops","FruitTrees","WildTrees","FarmAnimals","Locations","Objects"})
        {
            try
            {
                index.Load(asset,asset=="Locations" ? Game1.locationData : AcquisitionData(asset));
            }
            catch (Exception)
            {
                index.Unavailable.Add(asset);
            }
        }
        try
        {
            foreach (var monster in this.GetMonsterData())
                foreach (var drop in monster.Drops)
                    index.LoadMonster(monster.Name,drop.ItemId,drop.MinDrop,drop.MaxDrop,drop.Probability,drop.Conditions);
        }
        catch (Exception) { index.Unavailable.Add("Monsters"); }
        try
        {
            foreach (var fish in DataLoader.Fish(Game1.content))
                try { index.LoadPond(fish.Key,FishPond.GetRawData(fish.Key)); }
                catch (Exception) { index.Unavailable.Add("FishPonds"); }
        }
        catch (Exception) { index.Unavailable.Add("FishPonds"); }
        try
        {
            // The vanilla seed maker uses a dynamic output method. Match an actual
            // crop/seed pair only when an installed seed-maker rule accepts that crop.
            if (DataLoader.Machines(Game1.content).TryGetValue("(BC)25", out var maker))
            {
                foreach (var crop in index.Crops().ToArray())
                {
                    if (crop.Related == null || ItemRegistry.Create(crop.Target, allowNull:true) is not Item sample) continue;
                    foreach (var rule in AcquisitionIndex.List(AcquisitionIndex.Field(maker,"OutputRules")))
                    {
                        if (!AcquisitionIndex.List(AcquisitionIndex.Field(rule,"OutputItem"))
                            .Any(output=>AcquisitionIndex.Text(output,"OutputMethod")?.Contains("SeedMaker",StringComparison.OrdinalIgnoreCase)==true))
                            continue;
                        foreach (var trigger in AcquisitionIndex.List(AcquisitionIndex.Field(rule,"Triggers")))
                        {
                            string? required=AcquisitionIndex.Text(trigger,"RequiredItemId");
                            var tags=AcquisitionIndex.List(AcquisitionIndex.Field(trigger,"RequiredTags")).Select(t=>t.ToString()!).ToArray();
                            if (required==null && tags.Length==0) continue;
                            if (required!=null && required!=sample.ItemId && required!=sample.QualifiedItemId && required!=sample.Category.ToString()) continue;
                            if (tags.Length>0 && !ItemContextTagManager.DoAllTagsMatch(tags,sample.GetContextTags())) continue;
                            index.Add(new(AcquisitionKind.SeedMaker,crop.Related,"(BC)25")
                            {
                                Related=crop.Target, Candidate=true, Condition=AcquisitionIndex.Text(trigger,"Condition")
                            });
                        }
                    }
                }
            }
        }
        catch(Exception) { index.Unavailable.Add("SeedMaker"); }
        return this.AcquisitionCache = index;
    }

    internal IEnumerable<RecipeModel> AcquisitionRecipes(string output)
    {
        // Use the existing lazy recipe parsing, but don't try to create every
        // recipe's output for every item lookup.
        this.AcquisitionRecipeCache ??= this.GetRecipes()
            .Where(r => r.OutputQualifiedItemId != null && r.OutputQualifiedItemId != global::Pathoschild.Stardew.LookupAnything.DataParser.ComplexRecipeId)
            .ToLookup(r=>r.OutputQualifiedItemId!,StringComparer.Ordinal);
        return this.AcquisitionRecipeCache[output];
    }
}
