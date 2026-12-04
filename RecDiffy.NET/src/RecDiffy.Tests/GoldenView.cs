using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

internal sealed record GoldenView(string Title, SideBySideSpec Spec);
