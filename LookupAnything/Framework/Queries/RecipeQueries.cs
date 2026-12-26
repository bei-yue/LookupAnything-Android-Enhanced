using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewValley;
using SObject = StardewValley.Object;
using StardewValley.Objects;
using Pathoschild.Stardew.LookupAnything.Framework.Constants;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;

internal partial class ItemSubject
{
    private bool VisibleRecipe(RecipeModel r) => (this.ShowUnknownRecipes || r.IsKnown())
        && (this.ShowInvalidRecipes || r.OutputQualifiedItemId == null || ItemRegistry.Exists(r.OutputQualifiedItemId)
            || r.OutputQualifiedItemId == DataParser.ComplexRecipeId);

    /// <summary>Bind a supported flavor, or a verified fixed-output recipe, without loading a real machine.</summary>
    private SObject? ProcessingProduct(RecipeModel recipe, Item? input)
    {
        if (recipe.Type != RecipeType.MachineInput)
            return null;
        if (FlavoredProducts.TryCreate(recipe,input) is SObject flavored)
            return flavored;
        if (recipe.UsesIngredientFlavor || recipe.Processing?.FixedLiteral != true
            || recipe.Ingredients.Length == 0
            || (input == null && recipe.Processing.CopyQuality)
            || (input != null && (!recipe.Ingredients[0].Matches(input) || recipe.ExceptIngredients.Any(slot=>slot.Matches(input)))))
            return null;
        try
        {
            if (recipe.TryCreateItem(input?.getOne()) is not SObject output || output.QualifiedItemId != recipe.OutputQualifiedItemId
                || ReferenceEquals(output,input))
                return null;
            if (recipe.Processing.CopyQuality && input != null)
                output.Quality = input.Quality;
            if (recipe.Quality is 0 or 1 or 2 or 4)
                output.Quality = recipe.Quality.Value;
            return output;
        }
        catch (Exception) { return null; }
    }

    private static bool ConditionalRate(RecipeModel recipe) => recipe.Processing?.ConditionalOutput == true
        || recipe.OutputChance < 100 || recipe.ShareGroups is > 1 || recipe.ShareResults > 1
        || recipe.Conditions.Length > 0;
    private static string Quantity(RecipeModel recipe) => recipe.Processing?.QuantityVariable==true
        ? L("动态","dynamic") : recipe.MinOutput==recipe.MaxOutput ? recipe.MinOutput.ToString() : $"{recipe.MinOutput}–{recipe.MaxOutput}";

    private static string ProcessingTime(MachineProcessingInfo? info, bool detail=false)
    {
        if (info == null || !info.TimeFieldsKnown)
            return L("未知","Unknown");
        string baseTime;
        if (info.Days is int days && days>=0)
        {
            baseTime = days switch
            {
                0 => L("即时","Instant"),
                1 => L("1天（次晨6:00）","1 day (next 06:00)"),
                _ => L($"{days}天（第{days}次清晨6:00）",$"{days} days (morning {days}, 06:00)")
            };
        }
        else if (info.Minutes is int minutes && minutes>0)
        {
            decimal equivalent = minutes/(decimal)MachineProcessingInfo.MinutesPerMachineDay;
            string dayText = equivalent < 0.001m ? "<0.001" : equivalent.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
            if (minutes < 1200)
            {
                string hours = minutes/60 > 0 ? L($"{minutes/60}小时",$"{minutes/60}h ") : "";
                string remainder = minutes%60 > 0 ? L($"{minutes%60}分",$"{minutes%60}m") : "";
                baseTime = hours + remainder + L($"（{dayText}机器日）",$" ({dayText} machine days)");
            }
            else baseTime = L($"{dayText}机器日",$"{dayText} machine days");
            if (detail) baseTime += L($" · 规则 {minutes} 加工分钟",$" · {minutes} processing minutes");
            if (info.OvernightOnly)
            {
                string overnightDays = decimal.Ceiling(equivalent).ToString(System.Globalization.CultureInfo.InvariantCulture);
                baseTime += L($"，需过夜（清晨投料约{overnightDays}天）", $", overnight only (~{overnightDays} days from 06:00)");
            }
        }
        else if (info.Instant || info.Days is null or -1 && info.Minutes is null or -1 or 0)
            baseTime = L("即时/无配置时间","Instant / no configured delay");
        else baseTime = L("未知","Unknown");
        if (info.TimeVariable)
            baseTime += L("（基础规则，实际时长未知）"," (base rule; actual time unknown)");
        return baseTime;
    }

    private static string DailyGross(RecipeModel recipe, ProcessingRevenue? quote)
    {
        if (quote is not ProcessingRevenue value)
            return L("日均毛售价未知","Daily gross unknown");
        string title=ConditionalRate(recipe) ? L("候选日均毛售价","Candidate daily gross") : L("理论日均毛售价","Theoretical daily gross");
        return title + " " + ProcessingRevenue.Range(value.MinDaily,value.MaxDaily) + L("g/台日","g/machine-day");
    }

    private static int SampleUnitPrice(SObject product)
    {
        try { return Math.Max(0,product.sellToStorePrice()); }
        catch(Exception) { return 0; }
    }

    private ProcessingRevenue? Quote(RecipeModel recipe,SObject? product,Item? input,int? unitPrice = null)
    {
        if (product==null) return null;
        try
        {
            int? inputPrice = null;
            try { if (input!=null) inputPrice=this.GetRawSalePrice(input); } catch(Exception) { }
            return ProcessingRevenue.TryCalculate(recipe.Processing,unitPrice??SampleUnitPrice(product),recipe.MinOutput,recipe.MaxOutput,
                inputPrice,recipe.Ingredients.Length>0?Math.Max(1,recipe.Ingredients[0].Count):1);
        }
        catch(Exception) { return null; }
    }

    private string ProcessingSummary(RecipeModel recipe,SObject product,Item? input)
    {
        int unitPrice=SampleUnitPrice(product);
        string description = FlavoredProducts.Describe(product,unitPrice);
        if (recipe.Processing?.PriceVariable==true)
            description += L("（样品价，动态售价未知）"," (sample; dynamic price unknown)");
        if (recipe.Ingredients.Length>0)
        {
            int count=Math.Max(1,recipe.Ingredients[0].Count);
            description += L($" · 每批需 {count} 个主料 → {Quantity(recipe)} 件成品",$" · {count} inputs → {Quantity(recipe)} outputs");
        }
        description += L(" · 耗时 "," · Time ") + ProcessingTime(recipe.Processing) + " · " + DailyGross(recipe,this.Quote(recipe,product,input,unitPrice));
        if (ConditionalRate(recipe) || recipe.Ingredients.Length>1)
            description += L(" · 有额外条件或概率"," · conditional or random");
        if (recipe.Processing?.SecondaryOutput==true)
            description += L(" · 副产物未单独核算产能"," · secondary output; rate not counted independently");
        else if (recipe.Processing?.AdditionalOutputs==true)
            description += L(" · 仅主产物，附加产物未计"," · main product only; extra outputs excluded");
        return description;
    }

    private IEnumerable<ICustomField> ProcessingPrices(RecipeModel[] recipes, Item input)
    {
        HashSet<(string? Machine, string Output, int Quality, string Text, MachineProcessingInfo? Timing)>? seen = null;
        foreach (var recipe in recipes)
        {
            if (!this.VisibleRecipe(recipe) || this.ProcessingProduct(recipe,input) is not SObject product)
                continue;
            string description = this.ProcessingSummary(recipe,product,input);
            seen ??= [];
            // Distinct times and batch sizes stay separate. Identical route values
            // are still collapsed so repeated ingredient/output enumeration is not double-counted.
            if (seen.Add((recipe.MachineId, product.QualifiedItemId, product.Quality, description,recipe.Processing is { } info ? info with {RuleId=null} : null)))
                yield return new ItemIconField(this.GameHelper, recipe.DisplayType, product, this.Codex, description);
        }
    }

    private IEnumerable<ICustomField> RecipeLinks(IEnumerable<RecipeModel> recipes)
    {
        foreach (var r in recipes.Distinct().Where(this.VisibleRecipe))
        {
            var preview = this.ProcessingProduct(r, this.Target);
            string name = preview?.DisplayName ?? (r.OutputQualifiedItemId == null ? null : ItemRegistry.GetData(r.OutputQualifiedItemId)?.DisplayName)
                ?? r.SpecialOutput?.DisplayText ?? r.Key ?? I18n.Item_RecipesForMachine_TooComplex();
            string title = r.DisplayType + " · " + name;
            string text = preview == null ? title + " × " + Quantity(r) : r.DisplayType + " · " + this.ProcessingSummary(r,preview,this.Target);
            if (preview==null && r.Type==RecipeType.MachineInput)
                text += L(" · 耗时 "," · Time ") + ProcessingTime(r.Processing) + " · " + DailyGross(r,null);
            yield return new LinkField(r.IsKnown() ? "›" : "?", text,
                () => new QueryPage(title, _ => this.RecipeRows(r, r.Ingredients.FirstOrDefault()?.Matches(this.Target) == true ? this.Target : null)));
        }
    }

    private IEnumerable<ICustomField> RecipeRows(RecipeModel r, Item? input)
    {
        if (r.MachineId != null && ItemRegistry.Create(r.MachineId, allowNull: true) is Item machine)
            yield return new LinkField(L("设备", "Machine"), machine.DisplayName, () => this.Codex.GetByEntity(machine, null));
        foreach (var slot in r.Ingredients)
        {
            string label = L("材料", "Input");
            if (slot.InputId == null || slot.InputId.StartsWith('-') || slot.InputContextTags.Length > 0)
                yield return new LinkField(label, Requirement(slot), () => this.Materials(r, slot));
            else if (ItemRegistry.Create(slot.InputId, allowNull: true) is Item material)
                yield return new LinkField(label, Requirement(slot), () => this.Codex.GetByEntity(material, null));
            else
                yield return new GenericField(label, Requirement(slot));
        }
        if (r.GoldPrice > 0)
            yield return new GenericField(L("费用", "Cost"), $"{r.GoldPrice}g");
        if (r.Conditions.Length > 0)
            yield return new GenericField(L("未核验条件", "Unchecked"), string.Join(" · ", r.Conditions));
        if (r.Type==RecipeType.MachineInput)
            yield return new GenericField(L("加工耗时","Processing time"),ProcessingTime(r.Processing,detail:true));
        var flavored = this.ProcessingProduct(r, input);
        Item? product = flavored ?? r.TryCreateItem(r.UsesIngredientFlavor ? null : input?.getOne());
        if (product == null || r.OutputQualifiedItemId == DataParser.ComplexRecipeId)
        {
            yield return new GenericField(L("产物", "Output"), I18n.Item_RecipesForMachine_TooComplex());
            if (r.Type==RecipeType.MachineInput)
                yield return new GenericField(L("日均毛售价","Daily gross"),L("未知；无法确认产物或价格","Unknown; output or price unavailable"));
            yield break;
        }
        string quantity = Quantity(r);
        yield return new LinkField(L("可能产物", "Possible"), product.DisplayName + " × " + quantity, () => this.Codex.GetByEntity(product, null));
        int? unitPrice = flavored!=null ? SampleUnitPrice(flavored) : null;
        if (flavored != null)
            yield return new GenericField(L("成品单价", "Unit price"), FlavoredProducts.Describe(flavored,unitPrice)
                + (r.Processing?.PriceVariable==true ? L("（样品价，动态售价未知）"," (sample; dynamic price unknown)") : ""));
        else if (r.UsesIngredientFlavor)
            yield return new GenericField(L("成品单价", "Unit price"), L("需要具体原料才能确定售价", "Select an ingredient to get a price"));
        if (r.Type==RecipeType.MachineInput)
        {
            var quote=this.Quote(r,flavored,input,unitPrice);
            if (quote is ProcessingRevenue value)
            {
                yield return new GenericField(L("每批毛售价","Batch gross"),ProcessingRevenue.Range(value.MinBatch,value.MaxBatch)+"g");
                yield return new GenericField(L("日均毛售价","Daily gross"),DailyGross(r,value));
                if (value.MinDeltaDaily is decimal low && value.MaxDeltaDaily is decimal high)
                    yield return new GenericField(L("日均主料价差","Daily main-input delta"),
                        ProcessingRevenue.Range(low,high)+L("g/台日（每批毛售价扣主料直接出售价值；未扣辅料、设备等成本）","g/machine-day (minus main ingredient sell value only; excludes fuel, equipment and other costs)"));
            }
            else
            {
                if (unitPrice is > 0 && r.Processing is {PriceVariable:false,QuantityVariable:false} && r.MinOutput>0 && r.MaxOutput>=r.MinOutput)
                    yield return new GenericField(L("每批毛售价","Batch gross"),ProcessingRevenue.Range((decimal)unitPrice.Value*r.MinOutput,(decimal)unitPrice.Value*r.MaxOutput)+"g");
                yield return new GenericField(L("日均毛售价","Daily gross"),L("未知（耗时、批量或售价无法确认；即时配方不除零）","Unknown (duration, yield or price unverified; no division by zero for instant recipes)"));
            }
            if (r.Processing?.AdditionalOutputs==true)
                yield return new GenericField(L("附加产物","Extra outputs"),L("这里只计当前主产物，未把附加产物重复计入单台收益。","Only the current main product is counted; extra outputs are not counted twice."));
            yield return new GenericField(L("计算口径","Calculation"),L("每台每批实际成品单价×成品数÷加工天数。1机器日=白天1200+夜间400加工分钟。显式天数按第N次清晨收取；仅过夜规则按06:00投料模型估算。未扣主料与辅料，不计装料、睡眠收取间隔；随机候选不是实际期望收入。","Per machine: unit sell price × output count ÷ production days. 1600 processing minutes/day = 1200 daytime + 400 overnight. Day rules collect on morning N; overnight-only minutes assume 06:00 loading. No input costs or handling/sleep downtime; a random candidate is not expected income."));
        }
        if (r.ShareGroups is int groups)
            yield return new GenericField(L("等权估算", "Est. share"), $"100% ÷ {groups} ÷ {r.ShareResults} ≈ {QueryMath.Percent(r.OutputChance)}"
                + L("。按候选组数及组内结果数均分，不代表实际触发率。", ". Equal shares across groups and results, not trigger odds."));
        else if (r.OutputChance < 100)
            yield return new GenericField(L("配方标注", "Listed odds"), QueryMath.Percent(r.OutputChance));
        else if (r.Type == RecipeType.MachineInput)
            yield return new GenericField(L("触发概率", "Trigger odds"), L("规则未提供，未知", "Unknown"));
        if (input != null && r.Type == RecipeType.MachineInput && r.Ingredients.Length > 0 && (!r.UsesIngredientFlavor || flavored != null)
            && r.Processing?.PriceVariable!=true && r.Processing?.QuantityVariable!=true)
        {
            var sample = flavored ?? product.getOne();
            if (r.Quality is >= 0 && !ReferenceEquals(sample, input) && !ReferenceEquals(sample, product))
                sample.Quality = r.Quality.Value;
            int price = unitPrice ?? this.GetRawSalePrice(sample), cost = this.GetRawSalePrice(input), need = Math.Max(1, r.Ingredients[0].Count);
            long delta = QueryMath.Total(price, r.MinOutput) - QueryMath.Total(cost, need);
            yield return new GenericField(L("样品价差", "Sample Δ"), $"{price}g × {r.MinOutput} − {cost}g × {need} = {delta}g"
                + L("。按最少产量和主料售价，未扣辅料、时间或失败成本。", ". Minimum yield vs main input only. Excludes fuel, time and failure.")
                + (flavored == null ? L("动态产物实际价格未知。", " Dynamic prices unknown.") : ""));
        }
    }

    private QueryPage MachineInputs(RecipeModel[] recipes)
    {
        bool bagOnly = true;
        var inputs = this.GameHelper.GetAllOwnedItems().Where(f => f.Parent is Chest || Game1.player.Items.Any(i => ReferenceEquals(i, f.Item)))
            .GroupBy(f => (f.Item.QualifiedItemId, f.Item.Quality, f.Item.Name))
            .Select(g => (Item: g.First().Item, Bag: g.Where(f => f.Parent is Farmer).Sum(f => f.GetCount()), Total: g.Sum(f => f.GetCount())))
            .ToArray();
        IEnumerable<ICustomField> Results()
        {
            foreach (var entry in inputs)
            {
                int count = bagOnly ? entry.Bag : entry.Total;
                if (count < 1)
                    continue;
                foreach (var r in recipes)
                {
                    if (r.Ingredients.FirstOrDefault() is not { } slot || !slot.Matches(entry.Item)
                        || r.ExceptIngredients.Any(e => e.Matches(entry.Item)))
                        continue;
                    string output = this.ProcessingProduct(r, entry.Item) is { } preview
                        ? this.ProcessingSummary(r,preview,entry.Item)
                        : (r.OutputQualifiedItemId == null ? "?" : ItemRegistry.GetData(r.OutputQualifiedItemId)?.DisplayName ?? "?")
                          + L(" · 耗时 "," · Time ") + ProcessingTime(r.Processing) + " · " + DailyGross(r,null);
                    yield return new LinkField($"{count}/{Math.Max(1, slot.Count)}", entry.Item.DisplayName + " · " + I18n.For((ItemQuality)entry.Item.Quality) + " → " + output,
                        () => new QueryPage(entry.Item.DisplayName, _ => this.RecipeRows(r, entry.Item)));
                }
            }
        }
        IEnumerable<ICustomField> Render(QueryPage page)
        {
            yield return page.Toggle(L("范围", "Scope"), bagOnly ? L("背包", "Bag") : L("背包和箱子", "Bag and chests"), () => bagOnly = !bagOnly);
            foreach (var row in page.List(Results()))
                yield return row;
        }
        return new QueryPage(this.Name, Render, L("持有量 / 主料需要量。仅核对主料，点开核对辅料、条件和样品价差。", "Stock / main input needed. Open to inspect extra requirements and sample prices."));
    }
}
