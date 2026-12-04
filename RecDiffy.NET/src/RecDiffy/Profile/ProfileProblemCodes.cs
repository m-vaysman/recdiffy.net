using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RecDiffy;

/// <summary>The stable codes a <see cref="ProfileBuilder"/> reports. Compile problems keep the compiler's own codes.</summary>
public static class ProfileProblemCodes
{
    public const string DuplicateField = "DuplicateField";
    public const string UndeclaredField = "UndeclaredField";
    public const string UndeclaredRuleTarget = "UndeclaredRuleTarget";
    public const string UndeclaredPassField = "UndeclaredPassField";
    public const string UndeclaredDiffField = "UndeclaredDiffField";
    public const string ToleranceMismatch = "ToleranceMismatch";
    public const string DuplicatePath = "DuplicatePath";
    public const string DuplicatePass = "DuplicatePass";
    public const string MissingPath = "MissingPath";
    public const string MultipleOperands = "MultipleOperands";
}
