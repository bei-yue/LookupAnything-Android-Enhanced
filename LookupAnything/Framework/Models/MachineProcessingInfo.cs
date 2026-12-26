using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Pathoschild.Stardew.LookupAnything.Framework.Models;

/// <summary>Read timing and quote limitations from the actual machine rule, not the machine's name.
/// No callbacks or game-state queries are run, and nothing is consumed.</summary>
internal sealed record MachineProcessingInfo
{
    internal const int MinutesPerMachineDay = 20 * 60 + 4 * 100;
    internal int? Minutes { get; init; }
    internal int? Days { get; init; }
    internal bool TimeFieldsKnown { get; init; }
    internal bool OvernightOnly { get; init; }
    internal bool TimeVariable { get; init; }
    internal bool PriceVariable { get; init; }
    internal bool QuantityVariable { get; init; }
    internal bool FixedLiteral { get; init; }
    internal bool CopyQuality { get; init; }
    internal bool ConditionalOutput { get; init; }
    internal bool SecondaryOutput { get; init; }
    internal bool AdditionalOutputs { get; init; }
    internal string Signature => $"{Minutes}:{Days}:{TimeFieldsKnown}:{OvernightOnly}:{TimeVariable}:{PriceVariable}:{QuantityVariable}:{FixedLiteral}:{CopyQuality}:{ConditionalOutput}:{SecondaryOutput}:{AdditionalOutputs}";
    internal string? RuleId { get; init; }

    /// <summary>Unrounded production-equivalent duration. Explicit day rules take precedence.
    /// For minute rules restricted to overnight completion, model a 06:00 load
    /// and collection at the first qualifying morning.</summary>
    internal decimal? ProductionDays
    {
        get
        {
            if (!this.TimeFieldsKnown || this.TimeVariable || this.Days is < -1 || this.Minutes is < -1) return null;
            if (this.Days is >= 0)
                return this.Days > 0 ? this.Days.Value : null;
            if (this.Minutes is > 0)
            {
                decimal duration = this.Minutes.Value / (decimal)MinutesPerMachineDay;
                return this.OvernightOnly ? decimal.Ceiling(duration) : duration;
            }
            return null; // instant, missing or invalid duration has no meaningful daily rate
        }
    }

    internal bool Instant => this.TimeFieldsKnown && !this.TimeVariable &&
        (this.Days == 0 || this.Days is null or -1 && this.Minutes is null or -1 or 0);

    private static bool HasField(object? value, string name)
    {
        if (value is IDictionary dict) return dict.Contains(name);
        if (value == null) return false;
        return value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public) != null
            || value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public) != null;
    }

    private static bool HasValue(object? value, string name)
    {
        object? field = AcquisitionIndex.Field(value, name);
        if (field == null) return false;
        if (field is string text) return !string.IsNullOrWhiteSpace(text);
        if (field is IEnumerable sequence) return sequence.Cast<object?>().Any();
        if (field is bool boolean) return boolean;
        if (field.GetType().IsEnum) return Convert.ToInt64(field, CultureInfo.InvariantCulture) != 0;
        return true;
    }

    /// <summary>Vanilla uses int fields with -1 = unspecified. A changed API/shape or a script
    /// override is explicitly unknown; zero is never a denominator.</summary>
    internal static MachineProcessingInfo Read(object machine, object rule, object output, object mainOutput,
        bool fixedLiteral, bool candidate, bool secondary, bool additionalOutputs = false)
    {
        try
        {
            bool script = HasValue(output,"OutputMethod") || HasValue(mainOutput,"OutputMethod");
            int? days = AcquisitionIndex.Number(rule,"DaysUntilReady");
            int? minutes = AcquisitionIndex.Number(rule,"MinutesUntilReady");
            bool knownFields = HasField(rule,"DaysUntilReady") || HasField(rule,"MinutesUntilReady");
            bool copyQuality = AcquisitionIndex.True(output,"CopyQuality");
            int? quality = AcquisitionIndex.Number(output,"Quality");
            bool recalculate = AcquisitionIndex.True(rule,"RecalculateOnCollect");
            bool randomQuality = HasValue(output,"QualityModifiers");
            bool customPrice = HasValue(output,"PriceModifiers") || AcquisitionIndex.True(output,"CopyPrice");
            // A fixed item with manually assigned preserve/flavor is not the plain item sample.
            bool fixedPreserve = fixedLiteral && (HasValue(output,"PreserveId")
                || AcquisitionIndex.Field(output,"PreserveType") != null
                    && AcquisitionIndex.Field(output,"PreserveType")!.ToString() is not ("None" or "-1" or "0"));

            return new()
            {
                Days = days, Minutes = minutes,
                TimeFieldsKnown = knownFields,
                OvernightOnly = AcquisitionIndex.True(machine,"OnlyCompleteOvernight"),
                TimeVariable = script || days is < -1 || minutes is < -1
                    || HasValue(machine,"ReadyTimeModifiers") || HasValue(rule,"ReadyTimeModifiers")
                    || HasValue(output,"ReadyTimeModifiers") || HasValue(machine,"PreventTimePass"),
                PriceVariable = script || customPrice || randomQuality || recalculate || fixedPreserve
                    || (copyQuality && quality is 0 or 1 or 2 or 4),
                QuantityVariable = script || recalculate || HasValue(output,"StackModifiers"),
                FixedLiteral = fixedLiteral && !fixedPreserve,
                CopyQuality = copyQuality,
                ConditionalOutput = candidate || recalculate || HasValue(machine,"ClearContentsOvernightCondition"),
                SecondaryOutput = secondary,
                AdditionalOutputs = additionalOutputs,
                RuleId = AcquisitionIndex.Text(rule,"Id")
            };
        }
        catch (Exception)
        {
            return new() { TimeVariable=true, PriceVariable=true, QuantityVariable=true, ConditionalOutput=true };
        }
    }
}

/// <summary>Per machine, per batch, in gold. Rates divide by the exact unrounded
/// production duration, never by a displayed rounded day count or input count.</summary>
internal readonly record struct ProcessingRevenue(decimal Days, decimal MinBatch, decimal MaxBatch,
    decimal MinDaily, decimal MaxDaily, decimal? MinDeltaDaily, decimal? MaxDeltaDaily)
{
    internal static ProcessingRevenue? TryCalculate(MachineProcessingInfo? info, int unitPrice, int minOutput, int maxOutput,
        int? inputUnitPrice = null, int inputCount = 1)
    {
        if (info?.ProductionDays is not decimal days || days <= 0 || info.PriceVariable || info.QuantityVariable
            || info.SecondaryOutput || unitPrice <= 0 || minOutput < 1 || maxOutput < minOutput)
            return null;

        decimal min = (decimal)unitPrice * minOutput, max = (decimal)unitPrice * maxOutput;
        decimal? cost = inputUnitPrice is > 0 && inputCount > 0 ? (decimal)inputUnitPrice.Value * inputCount : null;
        return new(days,min,max,min/days,max/days,cost.HasValue ? (min-cost.Value)/days : null,
            cost.HasValue ? (max-cost.Value)/days : null);
    }

    internal static string Gold(decimal amount) => amount.ToString("0.##",CultureInfo.InvariantCulture);
    internal static string Range(decimal min,decimal max) => min==max ? Gold(min) : Gold(min)+"–"+Gold(max);
}
