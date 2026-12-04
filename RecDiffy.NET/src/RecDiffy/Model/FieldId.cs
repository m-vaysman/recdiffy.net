namespace RecDiffy;

public readonly record struct FieldId(string Name)
{
    public override string ToString() => Name;
}
