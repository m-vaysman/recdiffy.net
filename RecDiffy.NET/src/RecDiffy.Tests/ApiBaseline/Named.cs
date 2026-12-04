using System.Diagnostics.CodeAnalysis;

namespace RecDiffy.Tests.ApiShapes;

#pragma warning disable MA0016, MA0095
public abstract class Named<T> : List<string?>, IEquatable<Named<T>?>, IComparable<string[]?>
    where T : notnull
{
    public abstract bool Equals(Named<T>? other);

    public abstract int CompareTo(string[]? other);
}
