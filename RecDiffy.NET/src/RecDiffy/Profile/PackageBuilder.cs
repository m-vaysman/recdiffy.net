using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>A package of linked rows on one side (legs of a swap, allocations of a block), merged into one item before matching.</summary>
public sealed class PackageBuilder
{
    private readonly PackagePlan _plan;

    private PackageBuilder(PackagePlan plan) => _plan = plan;

    /// <summary>Rows sharing a <paramref name="link"/> value form a package; <paramref name="role"/> names each row's role in it. Both are declared fields.</summary>
    public static PackageBuilder Create(string link = "Parent_Link_ID", string role = "Leg_Structure")
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(role);
        return new(new PackagePlan(link, role, [], []));
    }

    /// <summary>A package missing any of these roles is quarantined as incomplete.</summary>
    // Roles append. A second call keeps the roles from the first.
    public PackageBuilder RequireRoles(params string[] roles)
    {
        ArgumentNullException.ThrowIfNull(roles);
        return new(_plan with { RequiredRoles = [.. _plan.RequiredRoles, .. roles] });
    }

    /// <summary>Every member must agree on the field; the package takes that value.</summary>
    public PackageBuilder Same(string field) => Aggregate(field, AggregateKind.Same, null, null);

    public PackageBuilder Sum(string field) => Aggregate(field, AggregateKind.Sum, null, null);

    public PackageBuilder FromRole(string field, string role)
    {
        ArgumentNullException.ThrowIfNull(role);
        return Aggregate(field, AggregateKind.FromRole, role, null);
    }

    /// <summary>The value of <paramref name="role"/> minus the value of <paramref name="otherRole"/>.</summary>
    public PackageBuilder DifferenceByRole(string field, string role, string? otherRole = null)
    {
        ArgumentNullException.ThrowIfNull(role);
        return Aggregate(field, AggregateKind.DifferenceByRole, role, otherRole);
    }

    internal PackagePlan ToPlan() => _plan;

    private PackageBuilder Aggregate(string field, AggregateKind kind, string? role, string? otherRole)
    {
        ArgumentNullException.ThrowIfNull(field);
        return new(_plan with { Aggregates = [.. _plan.Aggregates, new FieldAggregate(field, kind, role, otherRole)] });
    }
}
