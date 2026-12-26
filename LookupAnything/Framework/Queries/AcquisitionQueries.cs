using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using StardewValley.TokenizableStrings;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;

internal partial class ItemSubject
{
    private ICustomField AcquisitionField() => new LinkField(L("获取方式","Acquisition"),
        L("购买、种植、加工、掉落等 →","Shops, crops, processing, drops →"),
        () => new QueryPage(this.Name + " · " + L("获取方式","Acquisition"),
            this.AcquisitionRows, L("仅显示能反查的数据；不会模拟掉落，不保证今天能取得。","Known data routes only. No simulated drops or guarantee of availability.")))
        .In(DetailGroup.Acquisition);

    private IEnumerable<ICustomField> AcquisitionRows(QueryPage page)
    {
        var index = this.GameHelper.GetAcquisitionIndex();
        string? flavor = (this.Target as SObject)?.GetPreservedItemId();
        string? parentId = flavor == null ? null : global::Pathoschild.Stardew.LookupAnything.GameHelper.AcquisitionLiteral(flavor);
        // A bottle of generic wine in a shop isn't necessarily strawberry wine.
        // Exact flavored input is handled separately by the recipe query below.
        var sources = index.Get(this.Target.QualifiedItemId)
            .Where(s => flavor == null || s.Kind == AcquisitionKind.Pond && s.Related == parentId)
            .Where(s => s.Kind != AcquisitionKind.Fish || this.Target.Category!=SObject.FishCategory || this.ShowUncaughtFishSpawnRules
                || FishSpawnRulesField.HasPlayerCaughtFish(ItemRegistry.GetDataOrErrorItem(this.Target.QualifiedItemId)))
            .OrderBy(s=>s.Kind).ThenBy(s=>s.Source,StringComparer.Ordinal).ToArray();

        var recipeRows = this.AcquisitionRecipeLinks(parentId,flavor != null).ToArray();
        if (sources.Length == 0 && recipeRows.Length == 0)
            yield return new GenericField(L("提示","Note"),L("没有可确认的来源；不代表游戏中无法获得。","No verified source records; the item may still be obtainable."));
        else
        {
            yield return new GenericField(L("已找到","Found"),L($"{sources.Length} 条数据来源，{recipeRows.Length} 条配方来源。",
                $"{sources.Length} data routes, {recipeRows.Length} recipe routes."));
            foreach (var row in page.List(sources.Select(this.AcquisitionLink).Concat(recipeRows)))
                yield return row;
        }
        if (index.Unavailable.Count>0)
            yield return new GenericField(L("部分读取失败","Partial data"),string.Join(", ",index.Unavailable.OrderBy(v=>v)));
        yield return new GenericField(L("覆盖范围","Coverage"), L("事件、邮件、脚本、复杂随机查询、完整商店营业/解锁状态等未必可反查。游戏已加载的模组数据随每日缓存更新。","Events, mail, scripts, complex random queries and full shop opening/unlock rules may not be indexed. Patched data is refreshed daily."));
    }

    private IEnumerable<ICustomField> AcquisitionRecipeLinks(string? parentId, bool flavoredTarget)
    {
        Item? parent = flavoredTarget && parentId != null ? this.AcquisitionItem(parentId) : null;
        var seen = new HashSet<string>();
        foreach (var recipe in this.GameHelper.AcquisitionRecipes(this.Target.QualifiedItemId))
        {
            if (!this.VisibleRecipe(recipe) || recipe.Type == RecipeType.BuildingBlueprint) continue;
            if (flavoredTarget && (parent == null || !recipe.UsesIngredientFlavor || FlavoredProducts.TryCreate(recipe,parent) is not { } output
                || output.QualifiedItemId != this.Target.QualifiedItemId)) continue;
            string signature = $"{recipe.DisplayType}:{recipe.Key}:{recipe.MachineId}:{recipe.MinOutput}:{recipe.MaxOutput}:{recipe.OutputChance}:{recipe.Processing?.Signature}:"
                + string.Join(";",recipe.Ingredients.Select(i=>Requirement(i))) + ":" + string.Join(";",recipe.Conditions);
            if (!seen.Add(signature)) continue;
            string kind = recipe.Type switch
            {
                RecipeType.Cooking => L("烹饪","Cooking"),
                RecipeType.Crafting => L("制作","Crafting"),
                _ => L("加工","Processing")
            };
            bool known = recipe.IsKnown();
            string title = recipe.DisplayType + (recipe.Key!=null ? " · " + recipe.Key : "");
            string text = title + " · " + (!known ? L("尚未学会","Not learned")
                : recipe.Type is RecipeType.Cooking or RecipeType.Crafting ? L("已学会；核对用料","Known; check materials")
                : L("配方候选；核对设备和条件","Possible; check machine and conditions"));
            yield return new LinkField(kind,text,()=>new QueryPage(title,_=>this.AcquisitionRecipeDetails(recipe,parent)));
        }
    }

    private IEnumerable<ICustomField> AcquisitionRecipeDetails(RecipeModel recipe,Item? parent)
    {
        yield return new GenericField(L("当前配方","Recipe"),recipe.IsKnown()?L("已学会或无需学习","Known or no unlock required"):L("尚未学会","Not learned"));
        if (parent!=null)
            yield return this.AcquisitionItemLink(L("对应主料","Specific ingredient"),parent.QualifiedItemId,
                parent.DisplayName + L($" · 需要 {Math.Max(1,recipe.Ingredients[0].Count)} 个",$" · needs {Math.Max(1,recipe.Ingredients[0].Count)}"));
        // Only make definitive backpack counts for literal ingredients, because category
        // or tag requirements can overlap. A count isn't proof of machine readiness.
        var exact = new Dictionary<string,int>(StringComparer.Ordinal);
        bool unresolved = false;
        for (int i=0;i<recipe.Ingredients.Length;i++)
        {
            var slot=recipe.Ingredients[i];
            string? id=i==0 && parent!=null ? parent.QualifiedItemId
                : slot.InputContextTags.Length==0 && slot.InputId!=null && !slot.InputId.StartsWith("-") ? global::Pathoschild.Stardew.LookupAnything.GameHelper.AcquisitionLiteral(slot.InputId) : null;
            if (id==null) { unresolved=true; continue; }
            exact[id]=exact.GetValueOrDefault(id)+Math.Max(1,slot.Count);
        }
        bool enough = true;
        foreach (var need in exact)
        {
            int count=this.AcquisitionBagCount(need.Key);
            enough &= count >= need.Value;
            yield return this.AcquisitionItemLink(L("背包现有 / 需要","Bag / need"),need.Key,
                this.AcquisitionItemName(need.Key)+$" · {count}/{need.Value}");
        }
        if (!unresolved && exact.Count > 0)
            yield return new GenericField(L("确切材料","Literal material check"),enough?L("背包中数量符合；仍需核对其余条件","Bag quantities pass; other checks remain"):L("背包材料不足；其他容器未计入","Bag quantities insufficient; other storage not counted"));
        if (unresolved)
            yield return new GenericField(L("其他材料","Other inputs"),L("分类、标签等复合条件请点材料明细核对。","Check category/tag-based inputs in recipe details."));
        foreach (var row in this.RecipeRows(recipe,parent))
            yield return row;
        yield return new GenericField(L("当前可获取性","Availability"),L("材料统计仅为背包快照；设备、位置、配方顺序、时间或概率仍需核对。","Bag counts only. Device, location, recipe order, time and random checks still apply."));
    }

    private static string AcquisitionLabel(AcquisitionKind kind) => kind switch
    {
        AcquisitionKind.Shop => L("购买","Shop"), AcquisitionKind.Crop => L("种植","Crop"), AcquisitionKind.SeedMaker=>L("种子制造","Seed maker"),
        AcquisitionKind.Animal => L("动物产出","Animal"), AcquisitionKind.Forage=>L("野外采集","Forage"),
        AcquisitionKind.Fish=>L("钓鱼","Fishing"), AcquisitionKind.Monster=>L("怪物掉落","Monster drop"),
        AcquisitionKind.FruitTree=>L("果树","Fruit tree"), AcquisitionKind.Tapper=>L("树液采集","Tapper"),
        AcquisitionKind.Pond=>L("鱼塘产出","Fish pond"), AcquisitionKind.Dig=>L("挖掘点","Dig spot"),
        AcquisitionKind.Geode=>L("晶球","Geode"), _=>L("其他","Other")
    };

    private string AcquisitionSourceName(AcquisitionSource s)
    {
        if (s.Kind==AcquisitionKind.Shop)
            return s.Source switch
            {
                "SeedShop"=>L("皮埃尔杂货店（鹈鹕镇）","Pierre's general store (Town)"),
                "FishShop"=>L("威利鱼店（海滩）","Willy's fish shop (Beach)"),
                "Blacksmith"=>L("克林特铁匠铺（鹈鹕镇）","Clint's blacksmith (Town)"),
                "AnimalShop"=>L("玛妮牧场（煤矿森林）","Marnie's ranch (Forest)"),
                "Carpenter"=>L("罗宾木匠店（山区）","Robin's carpentry (Mountain)"),
                "Sandy"=>L("桑迪绿洲（沙漠）","Oasis (Desert)"),
                "DesertTrade"=>L("沙漠商人","Desert trader"),
                "IslandTrade"=>L("姜岛商人","Island trader"),
                "Traveler"=>L("旅行货车（煤矿森林）","Traveling cart (Forest)"),
                "Festival_EggFestival_Pierre"=>L("复活节皮埃尔摊位","Egg Festival, Pierre"),
                "Festival_FlowerDance_Pierre"=>L("花舞节皮埃尔摊位","Flower Dance, Pierre"),
                "ShadowShop"=>L("科罗布斯（下水道）","Krobus (Sewer)"),
                "Saloon"=>L("星之果实餐吧","Stardrop Saloon"),
                "Joja"=>L("Joja 超市","Joja Mart"),
                "AdventureShop"=>L("探险家公会","Adventurer's Guild"),
                _=>s.Source
            };
        if (s.Kind is AcquisitionKind.Forage or AcquisitionKind.Fish or AcquisitionKind.Dig)
        {
            if (s.Source=="Default") return L("默认地点规则","Default location rule");
            Game1.locationData.TryGetValue(s.Source,out var data);
            return this.GameHelper.GetLocationDisplayName(s.Source,data);
        }
        if (s.Kind==AcquisitionKind.SeedMaker) return this.AcquisitionItemName(s.Source);
        if (s.Kind is AcquisitionKind.Crop or AcquisitionKind.FruitTree or AcquisitionKind.Pond or AcquisitionKind.Geode)
            return s.Related==null?s.Source:this.AcquisitionItemName(s.Related);
        if (!string.IsNullOrWhiteSpace(s.DisplayName))
            try { return TokenParser.ParseText(s.DisplayName) ?? s.Source; } catch(Exception) { }
        return s.Source;
    }

    private static string? FestivalCalendar(string id) => id switch
    {
        "Festival_EggFestival_Pierre"=>"SEASON Spring, DAY_OF_MONTH 13",
        "Festival_FlowerDance_Pierre"=>"SEASON Spring, DAY_OF_MONTH 24",
        "Festival_Luau_Pierre"=>"SEASON Summer, DAY_OF_MONTH 11",
        "Festival_DanceOfTheMoonlightJellies_Pierre"=>"SEASON Summer, DAY_OF_MONTH 28",
        "Festival_StardewValleyFair_StarTokens"=>"SEASON Fall, DAY_OF_MONTH 16",
        "Festival_SpiritsEve_Pierre"=>"SEASON Fall, DAY_OF_MONTH 27",
        "Festival_FestivalOfIce_TravelingMerchant"=>"SEASON Winter, DAY_OF_MONTH 8",
        "Festival_FeastOfTheWinterStar_Pierre"=>"SEASON Winter, DAY_OF_MONTH 25",
        _=>null
    };

    private string CalendarStatus(AcquisitionSource s)
    {
        string? normalDate = s.Kind==AcquisitionKind.Shop ? FestivalCalendar(s.Source) : null;
        var check = AcquisitionIndex.CheckCalendar(s.Seasons,normalDate ?? s.Condition,Game1.currentSeason,Game1.dayOfMonth);
        if (check.SeasonPass==false || check.DayPass==false)
            return L("常规日历条件不符","Standard calendar mismatch");
        if (check.Unknown || s.Candidate)
            return L("可能来源；条件或概率待核对","Possible; conditions or chance unchecked");
        if (check.SeasonPass==true || check.DayPass==true)
            return L("已知日历条件符合；其余待核对","Known calendar checks pass; other checks remain");
        return L("已有来源记录；仍需核对条件","Listed route; check remaining conditions");
    }

    private ICustomField AcquisitionLink(AcquisitionSource s)
    {
        string title = this.AcquisitionSourceName(s);
        if (s.Kind==AcquisitionKind.Shop && s.Price is int price)
            title += $" · {price}{Currency(s.Currency)}" + L("标价"," listed");
        return new LinkField(AcquisitionLabel(s.Kind),title+" · "+this.CalendarStatus(s),
            ()=>new QueryPage(title,_=>this.AcquisitionDetails(s)));
    }

    private static string Currency(string? currency) => currency switch
    {
        null or "" or "0" or "Money"=>"g",
        "1"=>L("星星币"," star tokens"),"2"=>L("齐币"," Qi coins"),"4"=>L("齐钻"," Qi gems"),
        _=>" "+currency
    };

    private IEnumerable<ICustomField> AcquisitionDetails(AcquisitionSource s)
    {
        yield return new GenericField(L("当前条件","Current checks"),this.CalendarStatus(s));
        if (s.Related!=null)
        {
            string label=s.Kind switch
            {
                AcquisitionKind.Crop=>L("所需种子","Seed"), AcquisitionKind.SeedMaker=>L("可能主料","Possible input"), AcquisitionKind.FruitTree=>L("树苗","Sapling"),
                AcquisitionKind.Pond=>L("池中鱼种","Pond fish"), AcquisitionKind.Geode=>L("晶球物品","Geode item"),
                _=>L("相关物品","Related item")
            };
            yield return this.AcquisitionItemLink(label,s.Related,this.AcquisitionItemName(s.Related));
            if (s.Kind is AcquisitionKind.Crop or AcquisitionKind.FruitTree)
                yield return new GenericField(L("背包持有","In bag"),this.AcquisitionBagCount(s.Related).ToString());
        }
        if (s.Kind==AcquisitionKind.SeedMaker)
        {
            yield return this.AcquisitionItemLink(L("设备","Machine"),s.Source,this.AcquisitionItemName(s.Source));
            yield return new GenericField(L("注意","Note"),L("依据种子-作物对应及种子生产器输入规则；实际随机产物与数量可能不同。","Crop/seed pair and seed-maker input rule; actual random output may differ."));
        }
        if (s.Seasons!=null) yield return new GenericField(L("普通季节","Normal seasons"),
            string.Join(" / ",s.Seasons.Split(',').Select(v=>this.GameHelper.TranslateSeason(v.Trim().ToLowerInvariant()))));
        if (s.Condition!=null) yield return new GenericField(L("数据条件（未执行）","Data conditions (not executed)"),s.Condition);
        if (s.Additional!=null) yield return new GenericField(L("附加限制","Extra restrictions"),s.Additional);
        if (s.Kind==AcquisitionKind.Shop)
        {
            yield return new GenericField(L("商店 ID","Shop ID"),s.Source);
            yield return new GenericField(L("数据标价","Listed price"),s.Price is int price
                ? $"{price}{Currency(s.Currency)}" + (s.PriceVariable?L("（可能随折扣/利润率变化）"," (may vary)"): "")
                : L("由存档或游戏定价，未核实","Dynamic/default price not verified"));
            if (s.TradeItem is string trade)
                yield return this.AcquisitionItemLink(L("兑换材料","Trade item"),trade,
                    this.AcquisitionItemName(trade)+$" × {s.TradeCount??1}");
            if (s.Stock is >= 0)
                yield return new GenericField(L("货单限量（非实时库存）","Listed limit (not live stock)"),s.Stock.ToString());
            if (FestivalCalendar(s.Source) is string festival)
            {
                var check=AcquisitionIndex.CheckCalendar(null,festival,Game1.currentSeason,Game1.dayOfMonth);
                string date = festival.Replace("SEASON ", "").Replace(", DAY_OF_MONTH ", " ");
                yield return new GenericField(L("原版节日日期参考","Vanilla festival calendar"),date
                    + (check.Until is int n ? L($" · 距常规日期 {n} 天",$" · {n} days until usual date"):""));
            }
            yield return new GenericField(L("注意","Note"),L("库存、营业时间、解锁、特殊节日或随机商店仍以游戏实际状态为准。","Stock, hours, unlocks, festivals and random stock must be checked in game."));
        }
        if (s.Days is int days && days>0)
            yield return new GenericField(s.Kind==AcquisitionKind.Crop?L("基础生长天数","Base growth days"):
                s.Kind==AcquisitionKind.FruitTree?L("参考成熟天数","Typical maturity"):L("基础周期（天）","Base interval (days)"),days.ToString());
        if (s.Regrow is > 0) yield return new GenericField(L("再次收获（天）","Regrowth (days)"),s.Regrow.Value.ToString());
        if (s.Quantity!=null) yield return new GenericField(L("数据数量","Listed quantity"),s.Quantity);
        if (s.Harvest!=null) yield return new GenericField(L("采收方式","Harvest method"),s.Harvest);
        if (s.Friendship is > 0) yield return new GenericField(L("最低友谊值","Minimum friendship"),s.Friendship.Value.ToString());
        if (s.Deluxe) yield return new GenericField(L("高级产出","Deluxe produce"),L("受动物友谊、心情等额外条件影响。","Depends on additional animal conditions."));
        if (s.Population is > 0) yield return new GenericField(L("鱼塘最低数量","Minimum fish population"),s.Population.Value.ToString());
        if (s.Chance is >= 0 and <= 1)
            yield return new GenericField(L("数据内概率","Listed chance"),$"{s.Chance.Value*100:0.##}%"+L("（单条规则，非实际总概率）"," (one rule, not overall odds)"));
        if (s.Kind is AcquisitionKind.Crop or AcquisitionKind.FruitTree)
            yield return new GenericField(L("环境","Environment"),L("农场室外季节参考；肥料、职业、室内与姜岛可能改变结果。","Outdoor season reference; fertilizer, profession, indoors and Ginger Island may differ."));
        if (s.Kind==AcquisitionKind.Fish && this.Target.Category==SObject.FishCategory)
            foreach (var row in this.GetAcquisitionFishDetail())
                yield return row;
    }

    private IEnumerable<ICustomField> GetAcquisitionFishDetail()
    {
        // Same fish rule field and spoiler preference as the standard item page.
        yield return new FishSpawnRulesField(this.GameHelper,I18n.Item_FishSpawnRules(),
            ItemRegistry.GetDataOrErrorItem(this.Target.QualifiedItemId),this.ShowUncaughtFishSpawnRules);
    }

    private Item? AcquisitionItem(string id)
    {
        try { return ItemRegistry.Create(id,allowNull:true); }
        catch(Exception) { return null; }
    }
    private string AcquisitionItemName(string id) => ItemRegistry.GetData(id)?.DisplayName ?? id;
    private ICustomField AcquisitionItemLink(string label,string id,string text) => new LinkField(label,text,()=>
        this.AcquisitionItem(id) is Item item ? this.Codex.GetByEntity(item,null) : null);
    private int AcquisitionBagCount(string id) => Game1.player.Items.Where(i=>i!=null&&i.QualifiedItemId==id).Sum(i=>i.Stack);
}
