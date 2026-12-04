using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Rules;

// One operand of a condition or route as the compiler fixed it. A number operand holds its value. A text operand holds its
// text, and, when the subject is a Date field and the text is an ISO date, that date. Nothing is parsed again for a row.
internal readonly record struct TypedOperand(string Text, decimal? Number, DateOnly? Date);
