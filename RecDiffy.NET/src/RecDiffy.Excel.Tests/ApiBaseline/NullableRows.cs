using System.Buffers.Binary;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace RecDiffy.ApiBaseline;

// The compiler writes the annotations of an implemented interface and of a type constraint on metadata rows that
// reflection does not expose. They are read from the assembly file, so the text does not depend on the runtime.
internal sealed class NullableRows(MetadataReader reader)
{
    public Annotations Interface(Type type, Type contract)
    {
        var declared = reader.GetTypeDefinition((TypeDefinitionHandle)MetadataTokens.EntityHandle(type.MetadataToken));
        var rows = declared.GetInterfaceImplementations().Select(reader.GetInterfaceImplementation)
            .Where(row => Resolve(type.Module, row.Interface, type.GetGenericArguments(), null) == contract)
            .Select(row => Flags(row.GetCustomAttributes()));
        return Annotations.Of(rows.FirstOrDefault(), Annotations.Context(null, type));
    }

    public Annotations Constraint(Type parameter, Type constraint)
    {
        var declared = reader.GetGenericParameter((GenericParameterHandle)MetadataTokens.EntityHandle(parameter.MetadataToken));
        var rows = declared.GetConstraints().Select(reader.GetGenericParameterConstraint)
            .Where(row => Resolve(parameter.Module, row.Type, parameter.DeclaringType?.GetGenericArguments(), parameter.DeclaringMethod?.GetGenericArguments()) == constraint)
            .Select(row => Flags(row.GetCustomAttributes()));
        return Annotations.Of(rows.FirstOrDefault(), Annotations.Context(parameter.DeclaringMethod, parameter.DeclaringType));
    }

    private static Type Resolve(Module module, EntityHandle type, Type[]? typeArguments, Type[]? methodArguments) =>
        module.ResolveType(MetadataTokens.GetToken(type), typeArguments, methodArguments);

    // The attribute holds one byte, or a count and that many bytes, after a two-byte prolog.
    private byte[]? Flags(CustomAttributeHandleCollection attributes) =>
        attributes.Select(reader.GetCustomAttribute)
            .Where(attribute => AttributeName(attribute.Constructor) is "NullableAttribute")
            .Select(attribute => reader.GetBlobBytes(attribute.Value))
            .Select(blob => blob.Length is 5 ? [blob[2]] : blob[6..(6 + BinaryPrimitives.ReadInt32LittleEndian(blob.AsSpan(2)))])
            .FirstOrDefault();

    private string AttributeName(EntityHandle constructor) =>
        constructor.Kind switch
        {
            HandleKind.MemberReference when reader.GetMemberReference((MemberReferenceHandle)constructor).Parent is { Kind: HandleKind.TypeReference } parent =>
                reader.GetString(reader.GetTypeReference((TypeReferenceHandle)parent).Name),
            HandleKind.MethodDefinition =>
                reader.GetString(reader.GetTypeDefinition(reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType()).Name),
            _ => "",
        };
}
