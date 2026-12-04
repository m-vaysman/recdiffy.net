using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One line of the Daily Treasury Statement's public debt transactions, in millions of dollars.</summary>
public sealed record DtsLine(DateOnly Date, string Type, string Market, string Security, string Description, decimal Amount)
{
    /// <summary>Issues add to the debt; redemptions take from it.</summary>
    public decimal Signed => Type is "Redemptions" ? -Amount : Amount;

    /// <summary>Government Account Series securities are held by government trust funds, which is our mapping to intragovernmental holdings.</summary>
    public bool Intragovernmental => Security is "Government Account Series";
}
