using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record SheetValue
{
    private SheetValue()
    {
    }

    public static SheetValue Empty { get; } = new Blank();

    public sealed record Blank : SheetValue;

    public sealed record Text(string Value) : SheetValue;

    public sealed record Number(decimal Value) : SheetValue;

    public sealed record Date(DateTime Value, bool HasTime) : SheetValue;
}
