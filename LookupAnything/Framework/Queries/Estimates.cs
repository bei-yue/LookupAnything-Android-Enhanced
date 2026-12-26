using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.Common.DataParsers;
using Pathoschild.Stardew.LookupAnything.Framework.Constants;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.TerrainFeatures;
using static Pathoschild.Stardew.LookupAnything.Framework.Lookups.QueryPage;

namespace Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;

internal partial class ItemSubject
{
    private ICustomField PriceLink(Item item)
    {
        var prices = this.GetSaleValue(item, this.KnownQuality);
        int stack = item.Stack;
        string? summary = GenericField.GetSaleValueString(prices, stack);
        if (string.IsNullOrEmpty(summary))
            return new GenericField(I18n.Item_SellsFor(), summary);
        IEnumerable<ICustomField> PriceRows(QueryPage page)
        {
            foreach (var price in prices)
                yield return new GenericField(I18n.For(price.Key), QueryMath.PriceLine(price.Value, stack));
            if (this.KnownQuality && item is StardewValley.Object && item.Quality > 0 && this.GameHelper.CanHaveQuality(item))
            {
                var copy = item.getOne();
                if (ReferenceEquals(copy, item))
                    yield break;
                copy.Quality = 0;
                int normal = this.GetRawSalePrice(copy);
                int actual = prices.First().Value;
                yield return new GenericField(L("普通品质对照", "Normal sample"), QueryMath.PriceLine(normal, stack));
                yield return new GenericField(L("每件价差", "Unit Δ"), $"{actual}g − {normal}g = {actual - normal}g");
            }
        }
        return new LinkField(I18n.Item_SellsFor(), summary, () => new QueryPage(item.DisplayName, PriceRows,
            (this.KnownQuality ? L("当前物品", "Selected item") : L("品质示例", "Quality samples")) + " · " +
            (item is StardewValley.Object ? "sellToStorePrice()" : "salePrice() ÷ 2") +
            L("。单价取游戏返回值，职业和模组影响无法单独拆分。", ". Game prices include any applicable modifiers. Their individual effects are unknown.")));
    }

    private int? GetRunway(CropDataParser data, SDate today)
        => QueryMath.Runway(today.Day, (int)today.Season, s => data.Seasons.Contains((Season)s),
            (this.Location ?? Game1.currentLocation).SeedsIgnoreSeasonsHere());

    private IEnumerable<ICustomField> Forecast(CropDataParser data, HoeDirt? dirt, bool seed)
    {
        var today = SDate.Now();
        var crop = data.Crop!;
        if (crop.dead.Value)
        {
            yield return new GenericField("—", L("作物已枯萎", "Dead crop"));
            yield break;
        }
        int remaining = seed ? data.DaysToFirstHarvest : Math.Max(0, data.GetNextHarvest().DaysSinceStart - today.DaysSinceStart);
        int regrow = data.HasMultipleHarvests ? data.DaysToSubsequentHarvest : 0;
        int? runway = this.GetRunway(data, today);
        string basis = seed ? L("种子估算，不预设肥料", "Seed estimate without fertilizer")
            : data.CanHarvestNow ? L("现已成熟，延迟指晚采", "Ready now. Delay means later picking")
            : crop.fullyGrown.Value ? L("读取再生倒计时", "Regrowth countdown")
            : L("按当前阶段剩余天数，不重复计算肥料", "Remaining phase days, no duplicate fertilizer bonus");
        yield return new GenericField(L("依据", "Basis"), basis);
        if (!seed && !crop.fullyGrown.Value && !data.CanHarvestNow)
        {
            int spent = crop.phaseDays.Take(crop.currentPhase.Value).Sum() + crop.dayOfCurrentPhase.Value;
            yield return new GenericField(L("剩余天数", "Days left"), $"{data.DaysToFirstHarvest} − {spent} = {remaining}");
        }
        if (data.CropData!.ExtraHarvestChance is > 0 and <= 1)
        {
            decimal extra = (decimal)data.CropData.ExtraHarvestChance;
            yield return new GenericField(L("额外收获", "Extra roll"), $"{extra:G7} × 100% ≈ {QueryMath.Percent(extra * 100)}"
                + L("（单次判定，非总产量）", " (one roll, not total yield)"));
        }
        if (runway < 0)
        {
            yield return new GenericField("—", L("当前地点不在生长季内，无法按常规预测", "Outside the growing season here"));
            yield break;
        }
        if (MobileMembers.Read(data.CropData!, "NeedsWatering") is false)
            yield return new GenericField(I18n.Crop_Watered(), L("免浇水，延迟仅模拟推迟收获", "No watering needed. Delays model late picking."));
        else if (!seed && !data.CanHarvestNow && dirt != null && dirt.state.Value != HoeDirt.watered)
            yield return new GenericField(I18n.Crop_Watered(), L("当前未浇，若今晚缺水请参考延迟一天", "Dry now. See +1 if still dry tonight."));
        if (runway is int days)
        {
            yield return new GenericField(L("生长季末", "Last day"), this.Stringify(today.AddDays(days)));
            yield return new GenericField(L("余量", "Margin"), L($"{days} − {remaining} = {days - remaining} 天（负数表示来不及）", $"{days} − {remaining} = {days - remaining} days (negative means too late)"));
        }
        else
            yield return new GenericField(L("余量", "Margin"), L("此地无换季期限", "No seasonal cutoff here"));
        if (regrow > 0)
            yield return new GenericField(L("再生间隔", "Regrowth"), L($"{regrow} 天", $"{regrow} days"));
        for (int delay = 0; delay <= 2; delay++)
        {
            string value = this.Stringify(today.AddDays(remaining + delay));
            if (runway is int end)
            {
                int count = QueryMath.HarvestCount(end, remaining, regrow, delay);
                value = count == 0 ? L("来不及 · 0 次", "Too late · 0") : value + L($" · 共 {count} 次", $" · {count} harvest(s)");
            }
            yield return new GenericField(delay == 0 ? L("正常", "On time") : L($"延迟 {delay} 天", $"+{delay} days"), value);
        }
        yield return new GenericField(L("假设", "Assumes"), L("按普通 28 天季节、满足生长条件、成熟即收。延迟只计一次，未预测天气和特殊脚本。", "28-day seasons, uninterrupted growth and immediate harvesting except one delay. No weather or script predictions."));
    }
}
