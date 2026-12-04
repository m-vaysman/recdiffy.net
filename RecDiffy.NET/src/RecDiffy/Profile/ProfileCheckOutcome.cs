using System.Globalization;
using static RecDiffy.ProfileProblemCodes;

namespace RecDiffy;

internal sealed record ProfileCheckOutcome(ProfileDocument Document, IReadOnlyList<ProfileProblem> Problems);
