using System.Text.Json;

namespace RecDiffy;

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
