using RecDiffy.RulePacks.Trading;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

internal static class RegistryPipe
{
    public static RuleRegistry Let(this RuleRegistry registry, Func<RuleRegistry, RuleRegistry> add) => add(registry);
}
