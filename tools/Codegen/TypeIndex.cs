using Google.Protobuf.Reflection;

namespace YcSdk.Codegen;

/// <summary>A message with its full proto name (with a leading dot, as in descriptors) and its C# name.</summary>
internal sealed record Message(string FullName, string CSharp, DescriptorProto Proto, FileDescriptorProto File);

/// <summary>All messages of a rewritten descriptor set, in the order of files and declarations.</summary>
internal sealed class TypeIndex
{
    private readonly Dictionary<string, Message> _messages = [];

    public TypeIndex(FileDescriptorSet set)
    {
        foreach (var file in set.File)
        {
            foreach (var message in file.MessageType)
            {
                Add(file, message, file.Package.Length == 0 ? "" : "." + file.Package, "global::" + Namespace(file));
            }
        }
    }

    public IEnumerable<Message> Messages => _messages.Values;

    public Message this[string fullName] => _messages[fullName];

    /// <summary>A full name or a name relative to the package or one of its parents.</summary>
    public Message? Resolve(string name, string package)
    {
        if (_messages.TryGetValue("." + name, out var message))
        {
            return message;
        }

        for (var scope = package; scope.Length > 0; scope = scope[..Math.Max(0, scope.LastIndexOf('.'))])
        {
            if (_messages.TryGetValue($".{scope}.{name}", out message))
            {
                return message;
            }
        }

        return null;
    }

    public bool IsMap(FieldDescriptorProto field) =>
        field.Type == FieldDescriptorProto.Types.Type.Message && this[field.TypeName].Proto.Options?.MapEntry == true;

    public static string Namespace(FileDescriptorProto file) => file.Options?.HasCsharpNamespace == true
        ? file.Options.CsharpNamespace
        : string.Join('.', file.Package.Split('.').Select(s => Names.Property(s, "")));

    private void Add(FileDescriptorProto file, DescriptorProto message, string scope, string csharpScope)
    {
        var added = new Message($"{scope}.{message.Name}", $"{csharpScope}.{message.Name}", message, file);
        _messages.Add(added.FullName, added);
        foreach (var nested in message.NestedType)
        {
            Add(file, nested, added.FullName, added.CSharp + ".Types");
        }
    }
}
