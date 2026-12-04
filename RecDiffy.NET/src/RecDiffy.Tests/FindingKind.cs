using System.Reflection;
using System.Reflection.Emit;

namespace RecDiffy.Tests;

internal enum FindingKind
{
    Use,
    Local,
    Door,
    Unresolved,
}
