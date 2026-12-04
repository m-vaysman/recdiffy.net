using System.Data;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.Extensions.Tests;

public sealed record Line(string Id, decimal Amount, string Note, DateOnly Day, DateTime At);
