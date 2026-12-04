using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

internal sealed record SideReadings(ReadSource Code, ReadSource Quantity, ReadSource Perspective);
