using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One day of Debt to the Penny, in dollars.</summary>
internal sealed record DebtDay(DateOnly Date, decimal Total, decimal Intragovernmental, decimal Public);
