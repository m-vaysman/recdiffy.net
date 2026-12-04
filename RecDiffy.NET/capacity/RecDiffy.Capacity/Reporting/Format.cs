using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RecDiffy.Capacity;

internal static class Format
{
    public static string Seconds(double value) => value.ToInvariant("0.000");

    public static string Percent(double value) => value.ToInvariant("0.0");

    public static string Decimal(double value, string format) => value.ToInvariant(format);

    public static string Megabytes(long bytes) => (bytes / 1024.0 / 1024.0).ToInvariant("0.0");

    public static string Gigabytes(long bytes) => (bytes / 1024.0 / 1024.0 / 1024.0).ToInvariant("0.0");

    public static string Count(long value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Join(IEnumerable<string> values, string separator) => string.Join(separator, values);
}
