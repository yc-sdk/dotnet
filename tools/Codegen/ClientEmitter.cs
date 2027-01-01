using Google.Protobuf;
using Google.Protobuf.Reflection;
using Label = Google.Protobuf.Reflection.FieldDescriptorProto.Types.Label;
using Type = Google.Protobuf.Reflection.FieldDescriptorProto.Types.Type;

namespace YcSdk.Codegen;

/// <summary>Emits the public client of each service. The calls themselves are in YcSdk.Internal.ServiceStub.</summary>
internal sealed class ClientEmitter(TypeIndex types, RequiredEmitter required)
{
    private const string Task = "global::System.Threading.Tasks.Task";
    private const string AsyncEnumerable = "global::System.Collections.Generic.IAsyncEnumerable";
    private const string WellKnown = "global::Google.Protobuf.WellKnownTypes.";

    // Every name is written in full: a message of an area may be called Task, as in YcSdk.Backup.V1.
    private const string Tail =
        "global::YcSdk.RequestOptions? options = null, global::System.Threading.CancellationToken cancellationToken = default)";

    public IEnumerable<(string Name, string Code)> Emit(FileDescriptorProto file)
    {
        var comments = file.SourceCodeInfo.Location.ToLookup(l => string.Join('.', l.Path), l => l.LeadingComments);
        for (var i = 0; i < file.Service.Count; i++)
        {
            yield return EmitClient(file, file.Service[i], $"{FileDescriptorProto.ServiceFieldNumber}.{i}", comments);
        }
    }

    private (string Name, string Code) EmitClient(
        FileDescriptorProto file, ServiceDescriptorProto service, string path, ILookup<string, string> comments)
    {
        const string suffix = "Service";
        var name = (service.Name.EndsWith(suffix) ? service.Name[..^suffix.Length] : service.Name) + "Client";
        var fullName = $"{file.Package}.{service.Name}";
        var code = new Code(TypeIndex.Namespace(file));
        var methods = new HashSet<string>();

        Summary(code, comments[path]);
        Obsolete(code, service.Options?.Deprecated);
        code.Block($"public class {name}", () =>
        {
            code.Line("private readonly global::YcSdk.Internal.ServiceStub _stub;");
            code.Line();
            code.Line("/// <summary>A light object over the connections and credentials of the SDK.</summary>");
            code.Line($"public {name}(global::YcSdk.Sdk sdk) => _stub = new(sdk, \"{fullName}\");");
            code.Line();
            code.Line("/// <summary>For mocks.</summary>");
            code.Line($"protected {name}() => _stub = null!;");
            for (var i = 0; i < service.Method.Count; i++)
            {
                EmitMethod(i);
            }
        });
        return (name, code.ToString());

        void EmitMethod(int i)
        {
            var method = service.Method[i];
            var comment = comments[$"{path}.{ServiceDescriptorProto.MethodFieldNumber}.{i}"];
            var request = types[method.InputType];
            var response = types[method.OutputType];
            var check = required.Reference(method.InputType) ?? "null";
            var generics = $"{request.CSharp}, {response.CSharp}";
            switch (method.ClientStreaming, method.ServerStreaming)
            {
                case (true, true):
                    Member($"{Task}<global::YcSdk.DuplexStream<{generics}>>", method.Name + "Async", "",
                        $"DuplexStreamingAsync<{generics}>(\"{method.Name}\", ");
                    break;
                case (true, false):
                    Member($"{Task}<global::YcSdk.ClientStream<{generics}>>", method.Name + "Async", "",
                        $"ClientStreamingAsync<{generics}>(\"{method.Name}\", ");
                    break;
                case (false, true):
                    Member($"{AsyncEnumerable}<{response.CSharp}>", method.Name + "Async", $"{request.CSharp} request, ",
                        $"ServerStreamingAsync<{generics}>(\"{method.Name}\", request, {check}, ");
                    break;
                default:
                    EmitUnary();
                    break;
            }

            void EmitUnary()
            {
                if (method.OutputType == ".yandex.cloud.operation.Operation")
                {
                    var (result, metadata) = OperationTypes(file, fullName, method);
                    Member($"{Task}<global::YcSdk.OperationHandle<{result}, {metadata}>>", method.Name + "Async",
                        $"{request.CSharp} request, ",
                        $"OperationAsync<{request.CSharp}, {result}, {metadata}>(\"{method.Name}\", request, {check}, ");
                    return;
                }

                Member($"{Task}<{response.CSharp}>", method.Name + "Async", $"{request.CSharp} request, ",
                    $"UnaryAsync<{generics}>(\"{method.Name}\", request, {check}, ");
                if (Items(request, response) is not { } items)
                {
                    return;
                }

                var item = types[items.TypeName];
                var paging = $"new({Accessors(request, "page_token")}, {Getter("r", response, "next_page_token")}, "
                    + $"{Getter("r", response, items.Name)})";
                Member($"{AsyncEnumerable}<{item.CSharp}>", method.Name + "AllAsync", $"{request.CSharp} request, ",
                    $"ListAllAsync<{generics}, {item.CSharp}>(\"{method.Name}\", request, {check}, {paging}, ",
                    "All items: the pages are requested one by one during the enumeration.");
                if (method.Name == "List" && HasString(request, "filter") && HasString(item, "id") && HasString(item, "name"))
                {
                    var naming = $"new({Accessors(request, "filter")}, {Getter("i", item, "id")}, {Getter("i", item, "name")})";
                    Member($"{Task}<string>", "ResolveIdAsync", $"{request.CSharp} request, string name, ",
                        $"ResolveIdAsync<{generics}, {item.CSharp}>(\"{method.Name}\", request, name, {check}, {paging}, {naming}, ",
                        "The ID of the only item with this name; the filter and the page token of the request must be empty.");
                }
            }

            void Member(string type, string member, string parameters, string call, string? note = null)
            {
                if (!methods.Add(member))
                {
                    throw new GeneratorException($"{fullName}: two methods {member}");
                }

                code.Line();
                Summary(code, note is null ? comment : [" " + note]);
                Obsolete(code, method.Options?.Deprecated);
                code.Line($"public virtual {type} {member}({parameters}{Tail} =>");
                code.Line($"    _stub.{call}options, cancellationToken);");
            }
        }
    }

    private (string Response, string Metadata) OperationTypes(
        FileDescriptorProto file, string service, MethodDescriptorProto method)
    {
        if (Descriptors.OperationOption(method) is not { Length: > 0 } option)
        {
            return (WellKnown + "Any", WellKnown + "Any");
        }

        var (metadata, response) = ("", "");
        var input = option.CreateCodedInput();
        while (input.ReadTag() is var tag and not 0)
        {
            switch (WireFormat.GetTagFieldNumber(tag))
            {
                case 1: metadata = input.ReadString(); break;
                case 2: response = input.ReadString(); break;
                default: input.SkipLastField(); break;
            }
        }

        return (Resolve(response), Resolve(metadata));

        string Resolve(string type) => type.Length == 0
            ? WellKnown + "Empty"
            : types.Resolve(type, file.Package)?.CSharp
                ?? throw new GeneratorException($"{service}/{method.Name}: type {type} of the operation is not found or renamed");
    }

    /// <summary>The field with the items if the method is paged.</summary>
    private FieldDescriptorProto? Items(Message request, Message response)
    {
        var lists = response.Proto.Field
            .Where(f => f.Label == Label.Repeated && f.Type == Type.Message && !types.IsMap(f)).ToList();
        var paged = request.Proto.Field.Any(f => f.Name == "page_size" && f.Label != Label.Repeated)
            && HasString(request, "page_token") && HasString(response, "next_page_token");
        return paged && lists.Count == 1 ? lists[0] : null;
    }

    private static bool HasString(Message message, string field) =>
        message.Proto.Field.Any(f => f.Name == field && f.Type == Type.String && f.Label != Label.Repeated);

    private static string Getter(string parameter, Message message, string field) =>
        $"static {parameter} => {parameter}.{Names.Property(field, message.Proto.Name)}";

    private static string Accessors(Message message, string field) =>
        $"{Getter("r", message, field)}, static (r, v) => r.{Names.Property(field, message.Proto.Name)} = v";

    private static void Obsolete(Code code, bool? deprecated)
    {
        if (deprecated == true)
        {
            code.Line("[global::System.Obsolete]");
        }
    }

    private static void Summary(Code code, IEnumerable<string> comments)
    {
        var text = string.Concat(comments).Trim('\n').TrimEnd();
        if (text.Length == 0)
        {
            return;
        }

        code.Line("/// <summary>");
        foreach (var line in text.Replace("&", "&amp;").Replace("<", "&lt;").Split('\n'))
        {
            code.Line(("///" + line).TrimEnd());
        }

        code.Line("/// </summary>");
    }
}
