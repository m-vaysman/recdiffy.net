using System.Globalization;
using System.Text.RegularExpressions;

namespace RecDiffy.Extensions.Tests;

public sealed record AlignRow(string Status, string Ref, int Qty, decimal Price, double Ratio, string Note);
