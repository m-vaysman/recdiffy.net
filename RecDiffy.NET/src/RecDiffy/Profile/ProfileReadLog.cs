using System.Text.Json;

namespace RecDiffy;

/// <summary>
/// What the profile reader did with the JSON text. Every read goes through a <see cref="ProfileNode"/>, which records
/// the member names it was asked for, so the known members of each object are exactly the ones the reader reads and
/// the two cannot drift apart. Mutable, local to one parse, and never visible outside it.
/// </summary>
internal sealed class ProfileReadLog
{
    private readonly Dictionary<string, ObjectReads> _objects = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ProfileDiagnostic>> _notes = new(StringComparer.Ordinal);
    private readonly HashSet<(string Code, string Path)> _noted = [];

    /// <summary>The path of the value opened last, which is where the reader was when it threw.</summary>
    public string LastOpened { get; private set; } = "";

    public ProfileNode Root(JsonElement element) => Open(element, "", null);

    public ProfileNode Open(JsonElement element, string path, string? unknownCode)
    {
        LastOpened = path;
        if (element.ValueKind is JsonValueKind.Object && !_objects.ContainsKey(path))
            _objects[path] = new ObjectReads(unknownCode ?? ProfileDiagnosticCodes.UnknownMember);
        return new ProfileNode(element, path, this);
    }

    public void Asked(string path, string name)
    {
        if (_objects.TryGetValue(path, out var reads))
            reads.Asked.Add(name);
    }

    public void Enumerated(string path)
    {
        if (_objects.TryGetValue(path, out var reads))
            reads.Enumerated = true;
    }

    public void Note(string code, string path, string message)
    {
        if (!_noted.Add((code, path)))
            return;
        if (!_notes.TryGetValue(path, out var list))
            _notes[path] = list = [];
        list.Add(new ProfileDiagnostic(code, path, message));
    }

    /// <summary>The diagnostics in the order of the document: each member's own first, then what is inside it.</summary>
    public IReadOnlyList<ProfileDiagnostic> Report(JsonElement root)
    {
        var found = new List<ProfileDiagnostic>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Walk(root, "", found, seen);
        return found.Count == 0 ? ProfileDiagnostics.None : [.. found];
    }

    private void Walk(JsonElement element, string path, List<ProfileDiagnostic> found, HashSet<string> seen)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                WalkObject(element, path, found, seen);
                break;
            case JsonValueKind.Array:
                foreach (var (item, index) in element.EnumerateArray().Select((item, index) => (item, index)))
                    Visit(item, ProfileNode.Item(path, index), found, seen);
                break;
        }
    }

    private void Visit(JsonElement element, string path, List<ProfileDiagnostic> found, HashSet<string> seen)
    {
        if (seen.Add(path) && _notes.TryGetValue(path, out var notes))
            found.AddRange(notes);
        Walk(element, path, found, seen);
    }

    private void WalkObject(JsonElement element, string path, List<ProfileDiagnostic> found, HashSet<string> seen)
    {
        var reads = _objects.GetValueOrDefault(path);
        var members = element.EnumerateObject().ToArray();
        var counts = members.GroupBy(member => member.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            var seenBefore = occurrences.GetValueOrDefault(member.Name);
            occurrences[member.Name] = seenBefore + 1;
            var memberPath = ProfileNode.Member(path, member.Name);
            if (reads is not null && seenBefore == 1)
            {
                found.Add(new ProfileDiagnostic(
                    ProfileDiagnosticCodes.RepeatedMember,
                    memberPath,
                    reads.Enumerated
                        ? $"'{member.Name}' appears {counts[member.Name].ToInvariant()} times in this object. The reader accepts the repeat only when the values are identical, and refuses the profile otherwise."
                        : $"'{member.Name}' appears {counts[member.Name].ToInvariant()} times in this object. The reader uses the last one and ignores the others."));
            }

            if (reads is { Enumerated: false } && seenBefore == 0 && !reads.Asked.Contains(member.Name))
                found.Add(new ProfileDiagnostic(reads.UnknownCode, memberPath, $"'{member.Name}' is not a member the reader reads here, so it is ignored."));

            var isLast = seenBefore + 1 == counts[member.Name];
            if (!isLast)
                continue;
            Visit(member.Value, memberPath, found, seen);
        }
    }

    private sealed class ObjectReads(string unknownCode)
    {
        public string UnknownCode { get; } = unknownCode;

        public HashSet<string> Asked { get; } = new(StringComparer.Ordinal);

        public bool Enumerated { get; set; }
    }
}
