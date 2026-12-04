using System.Reflection;
using System.Reflection.Emit;

namespace RecDiffy.Tests;

// #361: Finds floating-point types in reflected metadata; the IL scanner and the member gate share it.
internal static class FloatingPointTypes
{
    // Types whose arithmetic is IEEE 754 floating point, by full name. A generic type is listed by its definition.
    private static readonly IReadOnlyDictionary<string, string> ByName = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["System.Double"] = "double",
        ["System.Single"] = "float",
        ["System.Half"] = "Half",
        ["System.Runtime.InteropServices.NFloat"] = "NFloat",
        ["System.Numerics.Complex"] = "Complex",
        ["System.Numerics.Vector2"] = "Vector2",
        ["System.Numerics.Vector3"] = "Vector3",
        ["System.Numerics.Vector4"] = "Vector4",
        ["System.Numerics.Vector"] = "Vector",
        ["System.Numerics.Vector`1"] = "Vector<T>",
        ["System.Numerics.Matrix3x2"] = "Matrix3x2",
        ["System.Numerics.Matrix4x4"] = "Matrix4x4",
        ["System.Numerics.Plane"] = "Plane",
        ["System.Numerics.Quaternion"] = "Quaternion",
        ["System.Runtime.Intrinsics.Vector64"] = "Vector64",
        ["System.Runtime.Intrinsics.Vector64`1"] = "Vector64<T>",
        ["System.Runtime.Intrinsics.Vector128"] = "Vector128",
        ["System.Runtime.Intrinsics.Vector128`1"] = "Vector128<T>",
        ["System.Runtime.Intrinsics.Vector256"] = "Vector256",
        ["System.Runtime.Intrinsics.Vector256`1"] = "Vector256<T>",
        ["System.Runtime.Intrinsics.Vector512"] = "Vector512",
        ["System.Runtime.Intrinsics.Vector512`1"] = "Vector512<T>",
    };

    // Every floating-point type inside this type (an array element, a generic argument, a pointer target).
    internal static IEnumerable<string> FindAll(Type? type) => type switch
    {
        null => [],
        { IsByRef: true } or { IsArray: true } or { IsPointer: true } => FindAll(type.GetElementType()),
        { IsFunctionPointer: true } => AllIn([type.GetFunctionPointerReturnType(), .. type.GetFunctionPointerParameterTypes()]),
        { IsGenericParameter: true } => [],
        { IsGenericType: true } => ByName.TryGetValue(type.GetGenericTypeDefinition().FullName ?? "", out var generic)
            ? [generic]
            : AllIn(type.GetGenericArguments()),
        _ => ByName.TryGetValue(type.FullName ?? "", out var plain) ? [plain] : [],
    };

    internal static string? Find(Type? type) => FindAll(type).FirstOrDefault();

    internal static IEnumerable<string> AllIn(IEnumerable<Type?> types) => types.SelectMany(FindAll).Distinct(StringComparer.Ordinal);

    internal static string? FirstOf(IEnumerable<Type?> types) => AllIn(types).FirstOrDefault();

    // A key that names one method or constructor exactly: namespace-qualified type, name, parameter types.
    internal static string MethodKey(MethodBase method) => Signature(method) + ConversionReturn(method);

    // The method key plus the return type, so a change of return type is a different member.
    internal static string MemberKey(MethodBase method) => Signature(method) + ReturnSuffix(method);

    internal static string FieldKey(FieldInfo field) => $"{DeclaringName(field.DeclaringType)}.{field.Name}";

    internal static string FieldMemberKey(FieldInfo field) => $"{FieldKey(field)} : {field.FieldType}";

    private static string Signature(MethodBase method) =>
        $"{DeclaringName(method.DeclaringType)}.{method.Name}{GenericNames(method)}({string.Join(", ", method.GetParameters().Select(parameter => parameter.ParameterType.ToString()))})";

    // A constructed generic type is named without assembly versions, so a key is the same on every framework.
    private static string DeclaringName(Type? type) =>
        type is { IsGenericType: true, IsGenericTypeDefinition: false } ? type.ToString() : type?.FullName ?? "";

    // The conversion operators differ only by return type, so their key carries it.
    private static string ConversionReturn(MethodBase method) =>
        method is MethodInfo { Name: "op_Explicit" or "op_Implicit" } ? ReturnSuffix(method) : "";

    private static string ReturnSuffix(MethodBase method) =>
        method is MethodInfo info ? " : " + info.ReturnType.ToString() : "";

    private static string GenericNames(MethodBase method) =>
        method.IsGenericMethodDefinition ? "<" + string.Join(",", method.GetGenericArguments().Select(argument => argument.Name)) + ">" : "";
}
