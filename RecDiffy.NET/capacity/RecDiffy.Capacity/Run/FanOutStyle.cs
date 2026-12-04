using System.Diagnostics;
using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal enum FanOutStyle
{
    Threads,
    Tasks,
    Parallel,
}
