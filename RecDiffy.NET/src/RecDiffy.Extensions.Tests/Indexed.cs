using System.Data;
using System.Globalization;

namespace RecDiffy.Extensions.Tests;

public sealed class Indexed(string id)
{
    public string Id { get; } = id;

    public int this[int index] => index;
}
