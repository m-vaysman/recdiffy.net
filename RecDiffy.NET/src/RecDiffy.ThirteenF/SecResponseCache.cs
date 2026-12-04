using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace RecDiffy.ThirteenF;

internal sealed class SecResponseCache
{
    public static readonly SecResponseCache ProcessDefault = new();

    private readonly ConcurrentDictionary<string, byte[]> _entries = new(StringComparer.Ordinal);

    public bool TryGet(Uri uri, out byte[] bytes) => _entries.TryGetValue(uri.AbsoluteUri, out bytes!);

    public void Store(Uri uri, byte[] bytes) => _entries[uri.AbsoluteUri] = bytes;
}
