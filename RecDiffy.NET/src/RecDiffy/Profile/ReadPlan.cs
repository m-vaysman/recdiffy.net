using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>One read, decided at compile: the one source column or the one field a name stands for.</summary>
/// <param name="Name">The name of the column or the field.</param>
/// <param name="Source">Whether the name is a source column or a declared field.</param>
/// <param name="Type">The declared type of the field. Null for a source column, which has none, and for an attribution input that is not a declared field.</param>
/// <param name="Scale">The declared scale of a Decimal field. Null for every other read.</param>
public sealed record ReadPlan(string Name, ReadSource Source, FieldType? Type, int? Scale);
