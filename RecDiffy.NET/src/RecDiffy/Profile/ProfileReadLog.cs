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

/// <summary>The shared empty list of diagnostics, for a profile that has nothing the reader ignored.</summary>
internal static class ProfileDiagnostics
{
    public static IReadOnlyList<ProfileDiagnostic> None { get; } = [];
}

/// <summary>A JSON value, where it is in the profile text, and the log it reports to. Every read in the profile reader goes through one.</summary>
internal readonly record struct ProfileNode(JsonElement Element, string Path, ProfileReadLog Log)
{
    public JsonValueKind Kind => Element.ValueKind;

    public static string Member(string parent, string name) => parent.Length == 0 ? name : parent + "." + name;

    public static string Item(string parent, int index) => parent + "[" + index.ToInvariant() + "]";

    /// <summary>Asks for a member as <see cref="JsonElement.TryGetProperty(string, out JsonElement)"/> does, and records the name.</summary>
    public bool TryGet(string name, out ProfileNode child) => TryGet(name, null, out child);

    public bool TryGet(string name, string? unknownCode, out ProfileNode child)
    {
        Log.Asked(Path, name);
        var found = Element.TryGetProperty(name, out var value);
        child = found ? Log.Open(value, Member(Path, name), unknownCode) : default;
        return found;
    }

    /// <summary>Asks for a member as <see cref="JsonElement.GetProperty(string)"/> does, and records the name.</summary>
    public ProfileNode Get(string name)
    {
        Log.Asked(Path, name);
        return Log.Open(Element.GetProperty(name), Member(Path, name), null);
    }

    /// <summary>Lists every member, as <see cref="JsonElement.EnumerateObject"/> does. The object's names are data, so none is unknown.</summary>
    public IEnumerable<(string Name, ProfileNode Value)> Members(string? unknownCode = null)
    {
        var (log, path) = (Log, Path);
        log.Enumerated(path);
        return Element.EnumerateObject().Select(member => (member.Name, log.Open(member.Value, Member(path, member.Name), unknownCode)));
    }

    /// <summary>Lists the items of an array, as <see cref="JsonElement.EnumerateArray"/> does.</summary>
    public IEnumerable<ProfileNode> Items() =>
        ItemsOf(Element, Path, Log);

    private static IEnumerable<ProfileNode> ItemsOf(JsonElement element, string path, ProfileReadLog log) =>
        element.EnumerateArray().Select((item, index) => log.Open(item, Item(path, index), null));

    /// <summary>The text, or empty text for a JSON null. Any other JSON type throws, as <see cref="JsonElement.GetString"/> does.</summary>
    public string Text()
    {
        var text = Element.GetString();
        if (text is null)
            Note(ProfileDiagnosticCodes.NullValue, "is null, which the reader reads as empty text.");
        return text ?? "";
    }

    /// <summary>The text, or null for a JSON null. Any other JSON type throws.</summary>
    public string? TextOrNull()
    {
        var text = Element.GetString();
        if (text is null)
            Note(ProfileDiagnosticCodes.NullValue, "is null, which the reader reads as not written.");
        return text;
    }

    /// <summary>Asks for a member that must be of <paramref name="kind"/>. A member of another kind is recorded as unusable and reported as not found.</summary>
    public bool TryGetOfKind(string name, JsonValueKind kind, string expected, string used, out ProfileNode child)
    {
        var found = TryGet(name, out var value);
        var usable = found && value.Kind == kind;
        if (found && !usable)
            value.Unusable(expected, used);
        child = usable ? value : default;
        return usable;
    }

    public void Note(string code, string message) => Log.Note(code, Path, $"{Path} {message}");

    /// <summary>Records that the reader could not use this value and read it as <paramref name="used"/>.</summary>
    public void Unusable(string expected, string used) =>
        Note(
            Kind is JsonValueKind.Null ? ProfileDiagnosticCodes.NullValue : ProfileDiagnosticCodes.WrongType,
            $"is {Describe(Kind)}, but the reader needs {expected}, so it is read as {used}.");

    private static string Describe(JsonValueKind kind) => kind switch
    {
        JsonValueKind.String => "text",
        JsonValueKind.Number => "a number",
        JsonValueKind.True or JsonValueKind.False => "true or false",
        JsonValueKind.Array => "a list",
        JsonValueKind.Object => "an object",
        _ => "null",
    };
}
