using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework;

internal static class AcquisitionTests
{
    private static Dictionary<string, object?> Row(params (string,object?)[] fields) =>
        fields.ToDictionary(x=>x.Item1,x=>x.Item2,StringComparer.Ordinal);

    internal static void Run(Action<bool,string> check)
    {
        string? Qualify(string s) => s=="missing" || s=="(O)missing" || s=="RANDOM" ? null :
            s.StartsWith("(") ? s : "(O)"+s;
        var index = new AcquisitionIndex(Qualify);
        index.Load("Shops",Row(
            ("SeedShop",Row(("Currency",0),("Items",new[] {
                Row(("ItemId","(O)472"),("Price",20),("Condition","SEASON spring"),("AvailableStock",12)),
                Row(("ItemId","(O)400"),("RandomItemId",new[]{"(O)268","(O)402"}),("Price",50)),
                Row(("ItemId","(O)400"),("IsRecipe",true),("Price",10)),
                Row(("ItemId","(O)400"),("AvailableStock",0)),
                Row(("ItemId","(BC)472"),("Price",-1),("TradeItemId","(O)388"),("TradeItemAmount",10)),
                Row(("ItemId","RANDOM (O)400")),
                Row(("ItemId","(O)missing"))
            }))),
            ("Festival_EggFestival_Pierre",Row(("Items",new[]{
                Row(("ItemId","(O)745"),("Price",100)), Row(("ItemId","(O)745"),("Price",100))
            })))));
        var shop=index.Get("(O)472").Single();
        check(shop.Kind==AcquisitionKind.Shop&&shop.Price==20&&shop.Stock==12,"shop literal price and listed stock");
        check(shop.Condition=="SEASON spring"&&!shop.Candidate,"shop season is retained, no random alternative");
        check(index.Get("(O)268").Single().Candidate && index.Get("(O)402").Single().Candidate,"random stock recorded only as candidate");
        check(index.Get("(O)400").Count==0,"random overrides fixed ID; recipes and zero-stock entries excluded");
        check(index.Get("(BC)472").Single() is {Price:null,TradeItem:"(O)388",TradeCount:10},"barter and unspecified purchase price");
        check(index.Get("(O)missing").Count==0,"unknown IDs skipped");
        check(index.Get("(O)745").Count==1&&index.Get("(O)745")[0].Price==100,"duplicate shop rows deduplicated");
        index.Load("Crops",Row(
            ("745",Row(("HarvestItemId","400"),("Seasons",new[]{"Spring"}),("DaysInPhase",new[]{1,1,2,2,2,99999}),("RegrowDays",4))),
            ("Mod.Seed",Row(("HarvestItemId","Mod.Crop"),("Seasons",new[]{"Summer","Fall"}),("DaysInPhase",new[]{2,3})))));
        check(index.Get("(O)400").Single() is {Related:"(O)745",Days:8,Regrow:4},"strawberry reverse crop, sentinel excluded");
        check(index.Get("(O)Mod.Crop").Single() is {Related:"(O)Mod.Seed",Days:5,Seasons:"Summer, Fall"},"mod crop loaded from runtime data");
        check(index.Get("(BC)400").Count==0,"qualified IDs do not collide");
        index.Load("FarmAnimals",Row(("Cow",Row(("DaysToProduce",1),("DisplayName","Cow"),
            ("ProduceItemIds",new[]{Row(("ItemId","184"),("MinimumFriendship",0))}),
            ("DeluxeProduceItemIds",new[]{Row(("ItemId","186"),("MinimumFriendship",200),("Condition","CUSTOM"))})))));
        check(index.Get("(O)184").Single() is {Days:1,Candidate:true},"animal yield not guaranteed today");
        check(index.Get("(O)186").Single() is {Deluxe:true,Friendship:200,Condition:"CUSTOM"},"deluxe requirements retained");
        index.Load("Locations",Row(("Forest",Row(("Forage",new[]{Row(("ItemId","(O)296"),("Season","Spring"),("Chance",0.5))}),
            ("Fish",new[]{Row(("ItemId","(O)128"),("Chance",0.25),("FishAreaId","Lake"))}),
            ("ArtifactSpots",new[]{Row(("ItemId","(O)330"),("Chance",0.4))})))));
        check(index.Get("(O)296").Single() is {Kind:AcquisitionKind.Forage,Seasons:"Spring",Chance:0.5,Candidate:true},"forage chance and season retained");
        check(index.Get("(O)128").Single() is {Kind:AcquisitionKind.Fish,Additional:"Lake",Candidate:true},"fishing area candidate");
        check(index.Get("(O)330").Single().Kind==AcquisitionKind.Dig,"artifact spot source");
        index.Load("FruitTrees",Row(("628",Row(("Seasons",new[]{"Spring"}),("Fruit",new[]{Row(("ItemId","638"),("Chance",1.0))})))));
        check(index.Get("(O)638").Single() is {Related:"(O)628",Seasons:"Spring",Candidate:true},"fruit tree and sapling source");
        index.Load("WildTrees",Row(("Oak",Row(("SeedItemId","309"),("TapItems",new[]{
            Row(("ItemId","725"),("DaysUntilReady",7),("Chance",1.0)),
            Row(("ItemId","726"),("Chance",0.0))
        })))));
        check(index.Get("(O)725").Single() is {Kind:AcquisitionKind.Tapper,Days:7,Related:"(O)309"},"tap item and processing interval");
        check(index.Get("(O)726").Count==0,"zero-chance drop excluded");
        index.LoadPond("698",Row(("ProducedItems",new[]{Row(("ItemId","812"),("RequiredPopulation",3),("Chance",0.2),("MinStack",1),("MaxStack",2))})));
        check(index.Get("(O)812").Single() is {Related:"(O)698",Population:3,Quantity:"1–2",Candidate:true},"pond fish and minimum population");
        index.Load("Objects",Row(("537",Row(("GeodeDrops",new[]{Row(("ItemId","(O)74"),("Chance",0.02))}))),
            ("96",Row(("ArtifactSpotChances",Row(("Town",0.03)))))));
        check(index.Get("(O)74").Single() is {Kind:AcquisitionKind.Geode,Related:"(O)537",Chance:0.02},"explicit geode reward candidate");
        check(index.Get("(O)96").Single() is {Kind:AcquisitionKind.Dig,Source:"Town",Chance:0.03},"object artifact chance reverse lookup");
        index.LoadMonster("Slime","766",1,3,0.5,"CUSTOM");
        check(index.Get("(O)766").Single() is {Kind:AcquisitionKind.Monster,Quantity:"1–3",Candidate:true,Condition:"CUSTOM"},"monster candidate, quantity and condition");
        index.Load("WildTrees",null);
        check(index.Unavailable.Contains("WildTrees")&&index.Get("(O)725").Count==1,"one unavailable asset leaves previous sources intact");
        check(index.Get("missing").Count==0,"no data is not a guaranteed impossibility");
        var spring=AcquisitionIndex.CheckCalendar("spring",null,"spring",15);
        check(spring.SeasonPass==true&&!spring.Unknown,"known crop season");
        var fall=AcquisitionIndex.CheckCalendar("spring, summer",null,"fall",15);
        check(fall.SeasonPass==false,"ordinary season mismatch");
        var egg=AcquisitionIndex.CheckCalendar(null,"SEASON Spring, DAY_OF_MONTH 13","spring",15);
        check(egg.DayPass==false&&egg.Until==110,"annual date rollover from spring 15");
        check(AcquisitionIndex.CheckCalendar(null,"SEASON Spring, DAY_OF_MONTH 13","spring",13).Until==0,"festival day current");
        var custom=AcquisitionIndex.CheckCalendar(null,"SEASON spring, RANDOM 0.1, PLAYER_HAS_MAIL Current flag","spring",1);
        check(custom.Unknown&&custom.SeasonPass==true&&custom.Until==null,"complex and random conditions not executed or guaranteed");
        check(DetailRules.Folded(DetailGroup.Acquisition,new ModConfig())==false,"acquisition group expanded by default");
    }
}
