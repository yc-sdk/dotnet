using Google.Protobuf.Reflection;
using Type = Google.Protobuf.Reflection.FieldDescriptorProto.Types.Type;

namespace YcSdk.Codegen;

/// <summary>
/// Emits the class RequiredFields of each namespace. It has a method for each message with a required field at any
/// depth; the method returns the path of the first missing field or null.
/// </summary>
internal sealed class RequiredEmitter
{
    private readonly TypeIndex _types;
    private readonly List<Message> _ours;
    private readonly HashSet<string> _checked;

    public RequiredEmitter(TypeIndex types)
    {
        _types = types;
        _ours = [.. types.Messages.Where(m => Names.IsOurs(m.File.Name) && m.Proto.Options?.MapEntry != true)];
        _checked = [.. _ours.Where(m => m.Proto.Field.Any(Descriptors.IsRequired)).Select(m => m.FullName)];
        while (_ours.Count(m => !_checked.Contains(m.FullName) && m.Proto.Field.Any(f => Checked(f) is not null)
            && _checked.Add(m.FullName)) > 0)
        {
            // Until no message is added: a message is checked if it has a field with a checked message.
        }
    }

    /// <summary>The method for a message, or null if it has nothing to check.</summary>
    public string? Reference(string fullName) => _checked.Contains(fullName)
        ? $"global::{TypeIndex.Namespace(_types[fullName].File)}.RequiredFields.Missing"
        : null;

    /// <summary>All required fields as &lt;proto message&gt;.&lt;field&gt;, sorted.</summary>
    public IEnumerable<string> Fields() => _ours
        .SelectMany(m => m.Proto.Field.Where(Descriptors.IsRequired).Select(f => $"{m.FullName[1..]}.{f.Name}"))
        .Order(StringComparer.Ordinal);

    public IEnumerable<(string Namespace, string Code)> Emit()
    {
        foreach (var group in _ours.Where(m => _checked.Contains(m.FullName)).GroupBy(m => TypeIndex.Namespace(m.File)))
        {
            var code = new Code(group.Key);
            code.Block("internal static class RequiredFields", () =>
            {
                foreach (var message in group)
                {
                    code.Block($"internal static string? Missing({message.CSharp} m)", () => EmitBody(code, message));
                }
            });
            yield return (group.Key, code.ToString());
        }
    }

    private void EmitBody(Code code, Message message)
    {
        // A partial update changes only the fields in the mask, so the others may be empty.
        foreach (var mask in message.Proto.Field.Where(f => f.TypeName == ".google.protobuf.FieldMask"
            && (f.Name == "update_mask" || (f.Name == "field_mask" && message.Proto.Name.StartsWith("Update")))))
        {
            code.Line($"if (m.{Property(mask)} is {{ Paths.Count: > 0 }}) return null;");
        }

        foreach (var field in message.Proto.Field)
        {
            var property = Property(field);
            if (Descriptors.IsRequired(field))
            {
                code.Line($"if ({IsMissing(field, property)}) return \"{field.Name}\";");
            }

            if (Checked(field) is not { } check)
            {
                continue;
            }

            if (_types.IsMap(field))
            {
                code.Block($"foreach (var (k, v) in m.{property})", () =>
                    code.Line($$"""if ({{check}}(v) is { } p) return $"{{field.Name}}[\"{k}\"]." + p;"""));
            }
            else if (field.Label == FieldDescriptorProto.Types.Label.Repeated)
            {
                code.Block($"for (var i = 0; i < m.{property}.Count; i++)", () =>
                    code.Line($$"""if ({{check}}(m.{{property}}[i]) is { } p) return $"{{field.Name}}[{i}]." + p;"""));
            }
            else
            {
                var n = field.Number;
                code.Line($$"""if (m.{{property}} is { } v{{n}} && {{check}}(v{{n}}) is { } p{{n}}) return "{{field.Name}}." + p{{n}};""");
            }
        }

        code.Line("return null;");

        string Property(FieldDescriptorProto field) => Names.Property(field.Name, message.Proto.Name);
    }

    /// <summary>The method for the message in a field: itself, its elements or the values of the map.</summary>
    private string? Checked(FieldDescriptorProto field) =>
        field.Type != Type.Message ? null
        : _types.IsMap(field) ? Checked(_types[field.TypeName].Proto.Field.Single(f => f.Name == "value"))
        : Reference(field.TypeName);

    private static string IsMissing(FieldDescriptorProto field, string property) =>
        field.Label == FieldDescriptorProto.Types.Label.Repeated ? $"m.{property}.Count == 0"
        : field.Type == Type.Message ? $"m.{property} is null"
        : field.Proto3Optional ? $"!m.Has{property}"
        : field.Type switch
        {
            Type.String or Type.Bytes => $"m.{property}.Length == 0",
            Type.Bool => $"!m.{property}",
            _ => $"m.{property} == 0",
        };
}
