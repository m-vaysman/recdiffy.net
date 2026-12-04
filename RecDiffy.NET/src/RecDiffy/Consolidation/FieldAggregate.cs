using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record FieldAggregate(string Field, AggregateKind Kind, string? Role, string? OtherRole);
