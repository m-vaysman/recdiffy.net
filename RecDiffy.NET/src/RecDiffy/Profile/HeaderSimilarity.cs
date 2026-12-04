using System.Globalization;

namespace RecDiffy;

// Ranks headers by how likely they are the column the profile meant. Deterministic: ties go to the ordinally smaller header.
internal static class HeaderSimilarity
{
    public static string? Closest(string wanted, IEnumerable<string> headers) =>
        headers
            .Select(header => (Header: header, Score: Score(wanted, header)))
            .Where(candidate => candidate.Score is not null)
            .OrderBy(candidate => candidate.Score!.Value.Rank)
            .ThenBy(candidate => candidate.Score!.Value.Distance)
            .ThenBy(candidate => candidate.Header, StringComparer.Ordinal)
            .Select(candidate => candidate.Header)
            .FirstOrDefault();

    // Rank 0: the same once case, spaces and punctuation are ignored (Trade_Date and trade date).
    // Rank 1: an abbreviation (Qty for Quantity): same first letter, every letter in order.
    // Rank 2: a small edit (Quantiy for Quantity), at most a third of the name's length.
    private static (int Rank, int Distance)? Score(string wanted, string header)
    {
        var left = Letters(wanted);
        var right = Letters(header);
        if (left.Length == 0 || right.Length == 0)
            return null;
        var distance = Distance(left, right);
        return (left, right) switch
        {
            _ when left == right => (0, distance),
            _ when left[0] == right[0] && (Subsequence(left, right) || Subsequence(right, left)) => (1, distance),
            _ when distance <= Math.Max(1, Math.Max(left.Length, right.Length) / 3) => (2, distance),
            _ => null,
        };
    }

    private static string Letters(string text) =>
        new([.. text.Where(char.IsLetterOrDigit).Select(character => char.ToUpperInvariant(character))]);

    // The candidate must be strictly shorter. An equal letter sequence is handled as rank 0.
    private static bool Subsequence(string shorter, string longer)
    {
        var position = 0;
        foreach (var character in longer)
        {
            if (position < shorter.Length && shorter[position] == character)
                position++;
        }

        return position == shorter.Length && shorter.Length < longer.Length;
    }

    private static int Distance(string left, string right)
    {
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        for (var row = 1; row <= left.Length; row++)
        {
            var current = new int[right.Length + 1];
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var substitution = previous[column - 1] + (left[row - 1] == right[column - 1] ? 0 : 1);
                current[column] = Math.Min(Math.Min(previous[column] + 1, current[column - 1] + 1), substitution);
            }

            previous = current;
        }

        return previous[right.Length];
    }
}
