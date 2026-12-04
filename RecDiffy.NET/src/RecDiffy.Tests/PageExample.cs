using System.Globalization;
using System.Text.RegularExpressions;
using RecDiffy.Results;

namespace RecDiffy.Tests;

internal sealed record PageExample(string Profile, PageTable? Left, PageTable? Right, string Expected);
