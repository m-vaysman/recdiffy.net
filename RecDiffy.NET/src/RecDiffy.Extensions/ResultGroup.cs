using System.Data;
using System.Globalization;
using System.Reflection;
using RecDiffy.Results;

namespace RecDiffy.Extensions;

internal sealed record ResultGroup<TLeft, TRight>(int Group, string Status, IReadOnlyList<TLeft> Left, IReadOnlyList<TRight> Right, string Diffs);
