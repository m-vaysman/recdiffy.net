using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed class FieldSchema(IReadOnlyList<FieldDeclaration> fields)
{
    private readonly ImmutableDictionary<string, FieldDeclaration> _fields = Index(fields);

    private static ImmutableDictionary<string, FieldDeclaration> Index(IReadOnlyList<FieldDeclaration> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields.ToImmutableDictionary(field => field.Name, StringComparer.Ordinal);
    }

    public bool TryGet(string name, [NotNullWhen(true)] out FieldDeclaration? field) => _fields.TryGetValue(name, out field);

    public int Scale(string name) => _fields[name].Scale;
}
