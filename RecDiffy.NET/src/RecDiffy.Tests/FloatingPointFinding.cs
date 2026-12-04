using System.Reflection;
using System.Reflection.Emit;

namespace RecDiffy.Tests;

// One floating-point use in a method body. A Local finding differs between Debug and Release builds, so the gate does not pin it.
// A Door finding is a call to a conversion door; Unresolved marks a token the scanner could not read and is never allowlisted.
internal sealed record FloatingPointFinding(string Method, string What, FindingKind Kind = FindingKind.Use);
