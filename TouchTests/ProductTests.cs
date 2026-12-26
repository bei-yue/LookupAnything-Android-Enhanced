// Exercise the actual product resolver and item/recipe/machine rows. The game
// factories and price calls are deterministic fixtures, not game code.
using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using SObject = StardewValley.Object;

namespace StardewValley
{
    public partial class Item
    {
        public string ItemId = "";
        public string QualifiedItemId => "(O)" + ItemId;
        public string Name => DisplayName;
        public Item getOne() => (Item)MemberwiseClone();
    }
    public partial class Object
    {
        public string? ParentId;
        public int Price;
        public static bool Artisan;
        public int sellToStorePrice() => Artisan && ParentId != null ? Price * 14 / 10 : Price;
        public string? GetPreservedItemId() => ParentId;
    }
    public static partial class ItemRegistry
    {
        internal static bool Exists(string id) => id != "missing";
        internal static TestFactory GetObjectTypeDefinition() => new();
    }
    internal sealed class TestFactory
    {
        private static Object Make(Object input,string id,string kind,int price)
        {
            if (input.ItemId == "broken") throw new InvalidOperationException();
            return new Object { ItemId=id, ParentId=input.ItemId=="invalid" ? "other" : input.ItemId,
                DisplayName=input.DisplayName+kind, Price=price };
        }
        public Object CreateFlavoredWine(Object input) => Make(input,"348","果酒",input.ItemId=="400" ? 360 : 2250);
        public Object CreateFlavoredJelly(Object input) => Make(input,"344","果酱",290);
        public Object CreateFlavoredJuice(Object input) => Make(input,"350","汁",301);
        public Object CreateFlavoredPickle(Object input) => Make(input,"342","腌菜",302);
        public Object CreateFlavoredDriedFruit(Object input) => Make(input,"DriedFruit","干",925);
        public Object CreateFlavoredDriedMushroom(Object input) => Make(input,"DriedMushrooms","干",304);
    }
}
namespace StardewValley.Objects { internal class Chest {} }
namespace Pathoschild.Stardew.LookupAnything.Framework.Constants { internal enum ItemQuality { Normal,Silver,Gold } }
namespace Pathoschild.Stardew.LookupAnything.Framework.Models
{
    internal record Slot(string? InputId, int Count=1)
    {
        public bool Matches(Item item) => InputId==item.ItemId || InputId=="-79";
        public string[] InputContextTags => [];
    }
    internal record RecipeModel(string OutputQualifiedItemId,string DisplayType,Slot[] Ingredients)
    {
        public string MachineId => DisplayType;
        public RecipeType Type => RecipeType.MachineInput;
        public string? Key => null;
        public int MinOutput => 1;
        public int MaxOutput => 1;
        public int GoldPrice => 0;
        public int? ShareGroups => null;
        public int ShareResults => 1;
        public decimal OutputChance => 100;
        public int? Quality { get; init; }
        public bool Known { get; init; } = true;
        public bool IsKnown() => Known;
        public string[] Conditions { get; init; } = [];
        public Slot[] ExceptIngredients { get; init; } = [];
        public bool UsesIngredientFlavor { get; init; } = true;
        public record Output(string DisplayText);
        public Output? SpecialOutput => null;
        public Item? TryCreateItem(Item? input) => new SObject { DisplayName="generic" };
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework
{
    internal static class DataParser { public const string ComplexRecipeId = "complex"; }
    internal partial class GameHelper
    {
        internal record Owned(Item Item,object Parent) { public int GetCount() => Item.Stack; }
        internal IEnumerable<Owned> GetAllOwnedItems() => Game1.player.Items.Select(i=>new Owned(i,new Farmer()));
    }
    internal static partial class I18n
    {
        public static string For(Constants.ItemQuality quality) => quality.ToString();
        public static string Item_RecipesForMachine_TooComplex() => "?";
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups
{
    internal partial class ISubjectRegistry
    {
        public Item? Last;
        public ISubject? GetByEntity(Item item,object? location) { Last=item; return null; }
    }
}
namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items
{
    internal partial class ItemSubject
    {
        private readonly GameHelper GameHelper=new();
        private readonly ISubjectRegistry Codex=new();
        private bool ShowUnknownRecipes => false;
        private bool ShowInvalidRecipes => false;
        private Item Target = new();
        private string Name => Target.DisplayName;
        private int GetRawSalePrice(Item item) => ((SObject)item).sellToStorePrice();
        private static string Requirement(Slot slot) => slot.Count.ToString();
        private QueryPage? Materials(RecipeModel recipe, Slot slot) => null;

        internal static void TestProducts(Action<bool,string> check)
        {
            LocalizedContentManager.CurrentLanguageCode=LocalizedContentManager.LanguageCode.zh;
            var berry=new SObject {ItemId="400",DisplayName="草莓",Price=180,Quality=2,Stack=12};
            var star=new SObject {ItemId="268",DisplayName="杨桃",Price=750};
            var subject=new ItemSubject {Target=berry};
            var wine=new RecipeModel("(O)348","小桶",[new("-79")]);
            var jam=new RecipeModel("(O)344","罐头瓶",[new("-79")]);
            var dry=new RecipeModel("(O)DriedFruit","脱水机",[new("-79",5)]);
            check(FlavoredProducts.Supports("FLAVORED_ITEM Wine DROP_IN_ID","(O)348") && FlavoredProducts.Supports("FLAVORED_ITEM Jelly DROP_IN_ID","(O)344"),"ingredient query preserves wine and jelly");
            check(!FlavoredProducts.Supports("(O)348","(O)348") && !FlavoredProducts.Supports("FLAVORED_ITEM Wine 400","(O)348") && !FlavoredProducts.Supports("DROP_IN_ID","(O)unknown"),"fixed, predefined flavor and unknown outputs stay generic");
            ItemIconField[] Products(params RecipeModel[] recipes) => subject.ProcessingPrices(recipes,berry).Cast<ItemIconField>().ToArray();
            var fields=Products(wine,jam,dry,wine);
            check(fields.Length==3 && fields[0].Text=="草莓果酒 · 360g/件" && fields[1].Text=="草莓果酱 · 290g/件","deduplicated strawberry product rows with unit prices");
            check(fields[2].Text.Contains("925g/件") && fields[2].Text.Contains("5 个主料"),"dried fruit shows batch requirement separately");
            check(fields.All(f=>f.Target is SObject {ParentId:"400",Quality:0}),"all product links carry the selected fruit and normal output quality");
            check(berry.Quality==2 && berry.Stack==12 && berry.ParentId==null && berry.Price==180,"gold stack and source price unchanged");
            check(FlavoredProducts.TryCreate(wine,star) is {DisplayName:"杨桃果酒",Price:2250} && FlavoredProducts.TryCreate(wine,berry)?.Price==360,"same cached recipe rebinds for each fruit");
            SObject.Artisan=true;
            fields=Products(wine,jam);
            check(fields[0].Text.Contains("504g") && fields[1].Text.Contains("406g"),"profession-adjusted fixture prices used once");
            SObject.Artisan=false;
            check(!Products(wine with {Known=false},jam with {UsesIngredientFlavor=false}).Any(),"hidden recipes and fixed outputs excluded");
            check(!Products(wine with {ExceptIngredients=[new("400")]},wine with {Ingredients=[new("other"),new("400")]}).Any(),"ingredient exceptions and secondary ingredients excluded");
            check(!Products(wine with {Ingredients=[]}).Any() && FlavoredProducts.TryCreate(wine,null)==null,"no primary input produces no quote");
            check(FlavoredProducts.TryCreate(wine,new SObject {ItemId="broken"})==null && FlavoredProducts.TryCreate(wine,new SObject {ItemId="invalid"})==null,"factory failure or mismatched parent cannot display a false quote");
            check(FlavoredProducts.TryCreate(wine with {Quality=1},berry)?.Quality==1 && berry.Quality==2,"explicit output quality touches only the sample");
            check(Products(wine with {Conditions=["conditional"]}).Single().Text.Contains("额外条件"),"conditional recipes flagged");
            check(Products(new RecipeModel("(O)350","K",[new("-79")]), new RecipeModel("(O)342","P",[new("-79")]),new RecipeModel("(O)DriedMushrooms","D",[new("-79")])).Length==3,"juice, pickle, dried mushroom factory dispatch");
            var link=subject.RecipeLinks([wine]).Cast<LinkField>().Single();
            check(link.Text.Contains("草莓果酒 · 360g/件"),"recipe list retains product name and price");
            var rows=((QueryPage)link.Open()!).GetData().Cast<GenericField>().ToArray();
            check(rows.Any(r=>r.Label=="成品单价" && r.Text.Contains("360g")) && rows.Any(r=>r.Text.Contains("360g × 1 − 180g × 1 = 180g")),"recipe delta uses normal finished goods and actual input quality");
            rows.OfType<LinkField>().Single(f=>f.Label=="可能产物").Tap();
            check(subject.Codex.Last is SObject {ParentId:"400",Price:360},"recipe output opens a flavored entity");
            var generic=subject.RecipeRows(wine,null).Cast<GenericField>().ToArray();
            check(generic.Any(r=>r.Text.Contains("需要具体原料")) && generic.All(r=>r.Label!="样品价差"),"unbound machine recipe does not guess the price");
            Game1.player.Items=[berry,star];
            var machine=subject.MachineInputs([wine]).GetData().Cast<GenericField>().ToArray();
            check(machine.Any(r=>r.Text.Contains("草莓果酒 · 360g/件")) && machine.Any(r=>r.Text.Contains("杨桃果酒 · 2250g/件")),"same machine lists stock-specific product prices");
        }
    }
}
