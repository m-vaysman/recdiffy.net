using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace RecDiffy.ThirteenF;

internal static class SecSharedHttp
{
    private static readonly SocketsHttpHandler Handler = new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
    };

    public static readonly HttpClient Client = new(Handler, disposeHandler: false)
    {
        Timeout = TimeSpan.FromSeconds(60),
    };
}
