using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record FieldDeclaration(string Name, FieldType Type, FieldRole Role, int Scale);
