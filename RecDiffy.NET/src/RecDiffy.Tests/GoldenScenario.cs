using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

internal sealed record GoldenScenario(string Name, string Profile, ReferenceDataSet Reference, GoldenSide Left, GoldenSide Right, IReadOnlyList<GoldenView> Views)
{
    public CompiledProfile Compile() =>
        Reconciler.Compile(ProfileDocument.Parse(Profile), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
}
