using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record PackagePlan(
    string LinkField,
    string RoleField,
    IReadOnlyList<string> RequiredRoles,
    IReadOnlyList<FieldAggregate> Aggregates);
