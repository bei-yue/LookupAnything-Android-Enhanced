using System;
using System.Collections.Generic;
using Pathoschild.Stardew.LookupAnything.Framework.Models;

internal static class ProcessingTests
{
    // Match the public field shape of the game's pinned 1.6.15 reference assemblies.
    private sealed class Machine
    {
        public bool OnlyCompleteOvernight;
        public List<string>? PreventTimePass;
        public List<object>? ReadyTimeModifiers;
        public string? ClearContentsOvernightCondition;
    }
    private sealed class Rule
    {
        public string Id = "fixture";
        public int MinutesUntilReady = -1;
        public int DaysUntilReady = -1;
        public bool RecalculateOnCollect;
    }
    private sealed class Output
    {
        public string? OutputMethod;
        public string? PreserveId;
        public bool CopyPrice;
        public bool CopyQuality;
        public int Quality=-1;
        public List<object>? PriceModifiers;
        public List<object>? StackModifiers;
        public List<object>? QualityModifiers;
    }
    internal static void Run(Action<bool,string> check)
    {
        MachineProcessingInfo Parse(Machine m, Rule r, Output o, bool fixedItem=false,bool conditional=false,bool secondary=false) =>
            MachineProcessingInfo.Read(m,r,o,o,fixedItem,conditional,secondary);
        var machine=new Machine();
        var output=new Output();
        var wine=Parse(machine,new Rule {MinutesUntilReady=10000},output);
        check(wine is {Minutes:10000,Days:-1,TimeFieldsKnown:true,ProductionDays:6.25m},"read machine rule minutes at 1600 per machine day");
        var jam=Parse(machine,new Rule {MinutesUntilReady=4000},output);
        check(jam.ProductionDays==2.5m,"preserves jar crosses two nights");
        var dry=Parse(machine,new Rule {DaysUntilReady=1,MinutesUntilReady=1750},output);
        check(dry.ProductionDays==1,"explicit days override minutes; next-morning dehydrator cycle");
        check(Parse(machine,new Rule {DaysUntilReady=2,MinutesUntilReady=60},output).ProductionDays==2,"two-day morning rule wins over competing minutes");
        var instant=Parse(machine,new Rule {DaysUntilReady=0,MinutesUntilReady=60},output);
        check(instant.Instant&&instant.ProductionDays==null,"explicit zero days takes precedence and is instant");
        check(Parse(machine,new Rule(),output).Instant,"unset -1 fields are immediate, not a division");
        check(Parse(machine,new Rule {MinutesUntilReady=0},output).ProductionDays==null,"zero minutes never divided");
        check(Parse(machine,new Rule {MinutesUntilReady=-2},output) is {TimeVariable:true,ProductionDays:null},"negative malformed duration unavailable");
        check(MachineProcessingInfo.Read(machine,new object(),output,output,false,false,false).ProductionDays==null,"missing API fields unknown rather than instant");
        check(Parse(machine,new Rule {MinutesUntilReady=800},output).ProductionDays==0.5m,"half-day minute denominator");
        check(Parse(machine,new Rule {MinutesUntilReady=150},output).ProductionDays==0.09375m,"short duration not rounded to one day");
        check(Parse(new Machine {OnlyCompleteOvernight=true},new Rule {MinutesUntilReady=150},output).ProductionDays==1,"overnight-only short rule waits for next morning in 06:00 model");
        check(Parse(new Machine {OnlyCompleteOvernight=true},new Rule {MinutesUntilReady=1750},output).ProductionDays==2,"overnight-only long rule uses next eligible morning");
        check(Parse(new Machine {ReadyTimeModifiers=[new object()]},new Rule {MinutesUntilReady=10000},output) is {Minutes:10000,TimeVariable:true,ProductionDays:null},"time modifiers retain base but no unverified actual duration");
        check(Parse(new Machine {PreventTimePass=["Rain"]},new Rule {MinutesUntilReady=1000},output) is {TimeVariable:true,ProductionDays:null},"conditional machine pause not treated as continuous");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {OutputMethod="Custom"}) is {TimeVariable:true,PriceVariable:true,QuantityVariable:true,ProductionDays:null},"custom callback can override duration, price or batch");
        check(Parse(machine,new Rule {MinutesUntilReady=100,RecalculateOnCollect=true},output) is {PriceVariable:true,QuantityVariable:true,ConditionalOutput:true},"recalculated product price and yield uncertain");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {PriceModifiers=[new object()]}) is {PriceVariable:true},"price modifiers not applied to sample");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {CopyPrice=true}) is {PriceVariable:true},"copy-price may override fixed output value");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {StackModifiers=[new object()]}) is {QuantityVariable:true},"stack modifiers invalidate fixed batch quote");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {QualityModifiers=[new object()]}) is {PriceVariable:true},"quality modifications invalidate price quote");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {CopyQuality=true},fixedItem:true) is {FixedLiteral:true,CopyQuality:true,PriceVariable:false},"simple copy-quality supported using actual input quality");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {CopyQuality=true,Quality=2}) is {PriceVariable:true},"conflicting quality policy not guessed");
        check(Parse(machine,new Rule {MinutesUntilReady=100},new Output {PreserveId="400"},fixedItem:true) is {FixedLiteral:false,PriceVariable:true},"fixed item with custom preserve not a plain sale sample");
        check(Parse(new Machine {ClearContentsOvernightCondition="WEATHER"},new Rule {MinutesUntilReady=1000},output) is {ConditionalOutput:true},"conditional overnight discard flagged");
        var a=ProcessingRevenue.TryCalculate(wine,360,1,1,120,1);
        check(a is {MinBatch:360m,MinDaily:57.6m,MinDeltaDaily:38.4m},"wine gross 360/6.25 and main-input delta");
        check(ProcessingRevenue.TryCalculate(jam,290,1,1) is {MinDaily:116m},"jam 290/2.5");
        check(ProcessingRevenue.TryCalculate(dry,925,1,1,120,5) is {MinBatch:925m,MinDaily:925m,MinDeltaDaily:325m},"dehydrator five input unit costs, one batch price");
        check(ProcessingRevenue.TryCalculate(dry,1295,1,1) is {MinDaily:1295m},"artisan dehydrated price from game sample");
        var half=Parse(machine,new Rule {MinutesUntilReady=800},output);
        check(ProcessingRevenue.TryCalculate(half,100,2,2) is {MinBatch:200m,MinDaily:400m},"two outputs multiply unit price before division");
        check(ProcessingRevenue.TryCalculate(half,100,2,4) is {MinDaily:400m,MaxDaily:800m},"range is not expected or weighted value");
        check(ProcessingRevenue.TryCalculate(half,100,0,1)==null && ProcessingRevenue.TryCalculate(half,100,3,2)==null,"invalid quantity bounds no rate");
        check(ProcessingRevenue.TryCalculate(half,0,1,1)==null && ProcessingRevenue.TryCalculate(half,-1,1,1)==null,"unsellable or negative sample not priced");
        check(ProcessingRevenue.TryCalculate(instant,100,1,1)==null && ProcessingRevenue.TryCalculate(null,100,1,1)==null,"unknown and instant no fake rate");
        check(ProcessingRevenue.TryCalculate(half with {PriceVariable=true},100,1,1)==null && ProcessingRevenue.TryCalculate(half with {QuantityVariable=true},100,1,1)==null,"dynamic price or yield blocks gross calculation");
        check(ProcessingRevenue.TryCalculate(half with {SecondaryOutput=true},100,1,1)==null,"attached bonus output not independent machine throughput");
        check(ProcessingRevenue.TryCalculate(half with {ConditionalOutput=true},100,1,1) is {MinDaily:200m},"candidate conditional rate if this output occurs, not expected income");
        check(ProcessingRevenue.TryCalculate(half,100,1,1,200,1) is {MinDeltaDaily:-200m},"negative opportunity-cost delta retained");
        check(ProcessingRevenue.TryCalculate(half,100,1,1,0,1) is {MinDeltaDaily:null},"unverified input price suppresses only auxiliary delta");
        check(ProcessingRevenue.TryCalculate(half,int.MaxValue,int.MaxValue,int.MaxValue) is {MinBatch:>4000000000000000000m},"huge batch uses decimal without 32-bit overflow");
        check(ProcessingRevenue.Range(57.6m,57.6m)=="57.6"&&ProcessingRevenue.Range(400,800)=="400–800","compact invariant daily-money formatting");
    }
}
