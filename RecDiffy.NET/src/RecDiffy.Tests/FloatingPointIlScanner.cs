using System.Reflection;
using System.Reflection.Emit;

namespace RecDiffy.Tests;

// #361: Reads the IL of every method and constructor body and reports floating-point constants, conversions, locals and members.
internal static class FloatingPointIlScanner
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    // Opcodes that only ever act on a floating-point value.
    private static readonly HashSet<string> FloatingOpCodes = new(StringComparer.Ordinal)
    {
        "ldc.r4", "ldc.r8", "conv.r4", "conv.r8", "conv.r.un", "ckfinite",
        "ldelem.r4", "ldelem.r8", "stelem.r4", "stelem.r8", "ldind.r4", "ldind.r8", "stind.r4", "stind.r8",
    };

    // Opcode value (the two-byte forms start with 0xFE) to its description.
    private static readonly IReadOnlyDictionary<short, OpCode> OpCodeTable = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(OpCode))
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(opCode => opCode.Value);

    private sealed record Instruction(OpCode Op, int OperandOffset);

    internal static IReadOnlyList<FloatingPointFinding> Scan(Assembly assembly, IReadOnlySet<string> doors) => Scan(assembly.GetTypes(), doors);

    // Every method, constructor and static constructor of every type, nested and compiler-generated types included.
    // A door is a method that turns a boxed floating-point value into a decimal with no floating-point type in its signature.
    internal static IReadOnlyList<FloatingPointFinding> Scan(IEnumerable<Type> types, IReadOnlySet<string> doors) =>
    [
        .. Methods(types).SelectMany(method => Inspect(method, doors)),
    ];

    // The key of every method and constructor of the types, to check that an allowlist entry names a real one.
    internal static IReadOnlySet<string> MethodKeys(IEnumerable<Type> types) =>
        Methods(types).Select(FloatingPointTypes.MethodKey).ToHashSet(StringComparer.Ordinal);

    private static IEnumerable<MethodBase> Methods(IEnumerable<Type> types) =>
        types.SelectMany(type => type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)));

    private static IEnumerable<FloatingPointFinding> Inspect(MethodBase method, IReadOnlySet<string> doors)
    {
        var body = method.GetMethodBody();
        if (body is null)
            return [];

        var key = FloatingPointTypes.MethodKey(method);

        var locals = body.LocalVariables
            .SelectMany(local => FloatingPointTypes.FindAll(local.LocalType))
            .Select(found => new FloatingPointFinding(key, $"declares a local of type {found}", FindingKind.Local));

        var il = body.GetILAsByteArray() ?? [];
        var instructions = Decode(il).SelectMany(instruction => Findings(method, il, instruction, key, doors));

        return [.. locals, .. instructions];
    }

    private static IEnumerable<Instruction> Decode(byte[] il)
    {
        var offset = 0;
        while (offset < il.Length)
        {
            var first = il[offset];
            offset++;
            var value = first == 0xFE ? unchecked((short)(0xFE00 | il[offset++])) : first;
            var op = OpCodeTable[value];
            yield return new Instruction(op, offset);
            offset += OperandSize(op, il, offset);
        }
    }

    private static int OperandSize(OpCode op, byte[] il, int offset) => op.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, offset)),
        _ => 4,
    };

    private static IEnumerable<FloatingPointFinding> Findings(MethodBase method, byte[] il, Instruction instruction, string key, IReadOnlySet<string> doors)
    {
        var op = instruction.Op;

        var constant = op.Name switch
        {
            "ldc.r4" => $" {BitConverter.ToSingle(il, instruction.OperandOffset).ToInvariant()}",
            "ldc.r8" => $" {BitConverter.ToDouble(il, instruction.OperandOffset).ToInvariant()}",
            _ => "",
        };

        var byOpCode = FloatingOpCodes.Contains(op.Name!)
            ? [new FloatingPointFinding(key, $"uses the floating-point opcode {op.Name}{constant}")]
            : Array.Empty<FloatingPointFinding>();

        var byOperand = op.OperandType switch
        {
            OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok or OperandType.InlineType =>
                ByMember(method, op, BitConverter.ToInt32(il, instruction.OperandOffset), key, doors),
            OperandType.InlineSig => [new FloatingPointFinding(key, $"{op.Name} has a signature the scanner cannot read", FindingKind.Unresolved)],
            _ => [],
        };

        return [.. byOpCode, .. byOperand];
    }

    private static FloatingPointFinding[] ByMember(MethodBase method, OpCode op, int token, string key, IReadOnlySet<string> doors) =>
        Resolve(method, token) switch
        {
            null => [new FloatingPointFinding(key, $"{op.Name} token 0x{token.ToInvariant("x8")} cannot be resolved", FindingKind.Unresolved)],
            MethodBase door when doors.Contains(FloatingPointTypes.MethodKey(door)) =>
                [new FloatingPointFinding(key, $"{Verb(op)} {Describe(door)}", FindingKind.Door)],
            { } member when FloatingPointTypesIn(member).Any() || IsRuntimeConversion(member) =>
                [new FloatingPointFinding(key, $"{Verb(op)} {Describe(member)}")],
            _ => [],
        };

    // Resolves with the declaring type's and the method's generic arguments; null when the token cannot be read.
    private static MemberInfo? Resolve(MethodBase method, int token)
    {
        var typeArguments = method.DeclaringType is { IsGenericType: true } declaring ? declaring.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;

        try
        {
            return method.Module.ResolveMember(token, typeArguments, methodArguments);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or BadImageFormatException or TypeLoadException or NotSupportedException or MissingMemberException)
        {
            return null;
        }
    }

    // Every floating-point type in the member's signature, declaring type or generic arguments.
    private static IEnumerable<string> FloatingPointTypesIn(MemberInfo member) => member switch
    {
        MethodInfo method => FloatingPointTypes.AllIn(
            [method.DeclaringType, method.ReturnType, .. method.GetParameters().Select(parameter => parameter.ParameterType), .. method.GetGenericArguments()]),
        ConstructorInfo constructor => FloatingPointTypes.AllIn(
            [constructor.DeclaringType, .. constructor.GetParameters().Select(parameter => parameter.ParameterType)]),
        FieldInfo field => FloatingPointTypes.AllIn([field.DeclaringType, field.FieldType]),
        Type type => FloatingPointTypes.FindAll(type),
        _ => [],
    };

    // Runtime conversions that turn a boxed double or float into a decimal with no floating-point token in the code:
    // Convert.ToDecimal(object, ...), Convert.ChangeType, the IConvertible methods and C# dynamic call sites.
    private static bool IsRuntimeConversion(MemberInfo member) =>
        member.DeclaringType is { } declaring
        && (declaring == typeof(IConvertible)
            || declaring.Namespace is "Microsoft.CSharp.RuntimeBinder"
            || declaring.FullName?.StartsWith("System.Runtime.CompilerServices.CallSite", StringComparison.Ordinal) is true
            || (declaring == typeof(Convert) && member is MethodBase method && ConvertsAnObject(method)));

    private static bool ConvertsAnObject(MethodBase method) =>
        method.Name is "ChangeType"
        || (method.Name is "ToDecimal" && method.GetParameters().FirstOrDefault()?.ParameterType == typeof(object));

    private static string Describe(MemberInfo member) => member switch
    {
        MethodBase method => FloatingPointTypes.MethodKey(method),
        FieldInfo field => FloatingPointTypes.FieldKey(field),
        _ => member.ToString() ?? member.Name,
    };

    private static string Verb(OpCode op) => op.Name switch
    {
        "call" or "callvirt" => "calls",
        "newobj" => "constructs",
        "ldfld" or "ldsfld" or "ldflda" or "ldsflda" => "reads field",
        "stfld" or "stsfld" => "writes field",
        "ldftn" or "ldvirtftn" => "takes the address of",
        _ => op.Name ?? "uses",
    };
}
