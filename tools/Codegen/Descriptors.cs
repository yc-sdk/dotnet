using Google.Protobuf;
using Google.Protobuf.Reflection;
using FileOptions = Google.Protobuf.Reflection.FileOptions;

namespace YcSdk.Codegen;

/// <summary>Reads descriptors with the options of cloudapi and changes them before protoc generates C#.</summary>
internal static class Descriptors
{
    // Declared by number: classes generated from validation.proto would make the generator depend on its own output.
    private static readonly Extension<FieldOptions, bool> Required =
        new(101501, FieldCodec.ForBool(WireFormat.MakeTag(101501, WireFormat.WireType.Varint)));

    private static readonly Extension<MethodOptions, ByteString> Operation =
        new(87334, FieldCodec.ForBytes(WireFormat.MakeTag(87334, WireFormat.WireType.LengthDelimited)));

    public static FileDescriptorSet Parse(byte[] set) =>
        FileDescriptorSet.Parser.WithExtensionRegistry([Required, Operation]).ParseFrom(set);

    /// <summary>A required field inside a oneof is not required: the choice is optional by itself.</summary>
    public static bool IsRequired(FieldDescriptorProto field) =>
        field.Options?.GetExtension(Required) == true && (!field.HasOneofIndex || field.Proto3Optional);

    /// <summary>The body of the (yandex.cloud.api.operation) option, or null.</summary>
    public static ByteString? OperationOption(MethodDescriptorProto method) => method.Options?.GetExtension(Operation);

    /// <summary>Sets our namespaces, resolves name conflicts and marks required fields in the comments.</summary>
    public static void Rewrite(FileDescriptorSet set)
    {
        var files = set.File.Where(f => Names.IsOurs(f.Name)).ToList();
        foreach (var file in files)
        {
            // Presence of fields works differently in proto2 and editions: the checks would be silently wrong.
            if (file.Syntax != "proto3")
            {
                throw new GeneratorException($"{file.Name}: only proto3 is supported");
            }

            // A Windows checkout may have CRLF, and protoc keeps the CR in comments.
            foreach (var location in file.SourceCodeInfo.Location)
            {
                location.LeadingComments = location.LeadingComments.Replace("\r", "");
                location.TrailingComments = location.TrailingComments.Replace("\r", "");
            }
        }

        SetNamespaces(files);
        RenameReserved(files);
        foreach (var file in files)
        {
            DocumentRequired(file);
        }
    }

    private static void SetNamespaces(List<FileDescriptorProto> files)
    {
        foreach (var file in files)
        {
            file.Options ??= new FileOptions();
            file.Options.CsharpNamespace = Names.Namespace(file.Name);
        }

        var types = files.SelectMany(f => f.MessageType.Select(m => m.Name).Concat(f.EnumType.Select(e => e.Name))
            .Select(name => f.Options.CsharpNamespace + "." + name)).ToHashSet();
        foreach (var file in files.Where(f => types.Contains(f.Options.CsharpNamespace)))
        {
            file.Options.CsharpNamespace += "s";
        }

        foreach (var file in files)
        {
            for (var ns = file.Options.CsharpNamespace; ns.Contains('.'); ns = ns[..ns.LastIndexOf('.')])
            {
                if (types.Contains(ns))
                {
                    throw new GeneratorException($"{file.Name}: {ns} is both a namespace and a type");
                }
            }
        }
    }

    // protoc adds the static members Descriptor and Parser to each message, so a message cannot have such a name.
    private static void RenameReserved(List<FileDescriptorProto> files)
    {
        var renamed = new Dictionary<string, string>();
        foreach (var file in files)
        {
            foreach (var message in file.MessageType)
            {
                Rename(message, "." + file.Package, "." + file.Package);
            }
        }

        foreach (var file in files)
        {
            foreach (var message in file.MessageType)
            {
                FixFields(message);
            }

            foreach (var method in file.Service.SelectMany(s => s.Method))
            {
                method.InputType = renamed.GetValueOrDefault(method.InputType, method.InputType);
                method.OutputType = renamed.GetValueOrDefault(method.OutputType, method.OutputType);
            }
        }

        void Rename(DescriptorProto message, string oldScope, string newScope)
        {
            oldScope += "." + message.Name;
            if (message.Name is "Descriptor" or "Parser")
            {
                message.Name += "Message";
            }

            newScope += "." + message.Name;
            if (oldScope != newScope)
            {
                renamed[oldScope] = newScope;
                foreach (var nested in message.EnumType)
                {
                    renamed[oldScope + "." + nested.Name] = newScope + "." + nested.Name;
                }
            }

            foreach (var nested in message.NestedType)
            {
                Rename(nested, oldScope, newScope);
            }
        }

        void FixFields(DescriptorProto message)
        {
            foreach (var field in message.Field.Where(f => f.HasTypeName))
            {
                field.TypeName = renamed.GetValueOrDefault(field.TypeName, field.TypeName);
            }

            foreach (var nested in message.NestedType)
            {
                FixFields(nested);
            }
        }
    }

    private static void DocumentRequired(FileDescriptorProto file)
    {
        var locations = file.SourceCodeInfo.Location.ToLookup(l => string.Join('.', l.Path));
        for (var i = 0; i < file.MessageType.Count; i++)
        {
            Visit(file.MessageType[i], $"{FileDescriptorProto.MessageTypeFieldNumber}.{i}");
        }

        void Visit(DescriptorProto message, string path)
        {
            for (var i = 0; i < message.Field.Count; i++)
            {
                if (!IsRequired(message.Field[i]))
                {
                    continue;
                }

                // protoc takes the trailing comment only if there is no leading one.
                var location = locations[$"{path}.{DescriptorProto.FieldFieldNumber}.{i}"].Single();
                var comment = location.LeadingComments.Length > 0 ? location.LeadingComments : location.TrailingComments;
                location.LeadingComments = (comment.Length == 0 ? "" : comment.TrimEnd() + "\n") + " Required.\n";
            }

            for (var i = 0; i < message.NestedType.Count; i++)
            {
                Visit(message.NestedType[i], $"{path}.{DescriptorProto.NestedTypeFieldNumber}.{i}");
            }
        }
    }
}
