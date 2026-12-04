using System.Buffers.Binary;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace RecDiffy.ApiBaseline;

// The nullable annotations of one signature position, as the compiler stores them: one flag for the whole type, or one
// flag for each part of it, or the flag of the enclosing method or type. 1 is not null, 2 is nullable, 0 is unannotated.
// Reading the attributes here, and not through the runtime's NullabilityInfoContext, gives the same text on net8.0 and net10.0.
internal sealed class Annotations
{
    private readonly byte[]? _each;
    private readonly byte _all;
    private int _read;

    private Annotations(byte[]? each, byte all) => (_each, _all) = (each, all);

    public static Annotations Of(IEnumerable<CustomAttributeData> site, MethodBase? method, Type? declaring) =>
        site.FirstOrDefault(attribute => attribute.AttributeType.Name is "NullableAttribute") switch
        {
            { ConstructorArguments: [{ Value: byte all }] } => new(null, all),
            { ConstructorArguments: [{ Value: IEnumerable<CustomAttributeTypedArgument> each }] } => new([.. each.Select(flag => flag.Value).OfType<byte>()], 0),
            _ => new(null, Context(method, declaring)),
        };

    // each holds one flag for each part, or the one flag that stands for every part. Null means the context decides.
    public static Annotations Of(byte[]? each, byte context) =>
        each switch
        {
            null => new(null, context),
            [var all] => new(null, all),
            _ => new(each, 0),
        };

    public static byte Context(MethodBase? method, Type? declaring) =>
        (method is null ? [] : new[] { method.GetCustomAttributesData() })
            .Concat(Enclosing(declaring).Select(type => type.GetCustomAttributesData()))
            .Select(attributes => Flag(attributes, "NullableContextAttribute"))
            .FirstOrDefault(flag => flag is not null) ?? 0;

    public static byte? Flag(IEnumerable<CustomAttributeData> attributes, string name) =>
        attributes.FirstOrDefault(attribute => attribute.AttributeType.Name == name) is { ConstructorArguments: [var argument] }
            ? argument.Value switch
            {
                byte flag => flag,
                IEnumerable<CustomAttributeTypedArgument> flags => flags.Select(item => item.Value).OfType<byte>().Cast<byte?>().FirstOrDefault(),
                _ => null,
            }
            : null;

    public byte Next() =>
        _each switch
        {
            null => _all,
            _ when _read < _each.Length => _each[_read++],
            _ => 0,
        };

    private static IEnumerable<Type> Enclosing(Type? type)
    {
        for (var current = type; current is not null; current = current.DeclaringType)
            yield return current;
    }
}
