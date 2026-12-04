using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>The change in Debt to the Penny since the previous published day, in total and by holder, in millions.</summary>
public sealed record DebtChange(DateOnly Date, DateOnly Since, decimal Net, decimal Intragovernmental, decimal Public);
