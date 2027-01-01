using YcSdk.Codegen;

namespace YcSdk.Tests.Codegen;

public class ClientEmitterTests
{
    private const string Ns = "global::YcSdk.Demo.V1.";
    private const string Tail =
        "global::YcSdk.RequestOptions? options = null, global::System.Threading.CancellationToken cancellationToken = default)";

    [ProtocFact]
    public void Client_has_a_public_and_a_mock_constructor()
    {
        var code = Emit("message M {} service ThingService { rpc Get(M) returns (M); }");

        Assert.Contains("public class ThingClient", code);
        Assert.Contains(
            """public ThingClient(global::YcSdk.Sdk sdk) => _stub = new(sdk, "yandex.cloud.demo.v1.ThingService");""", code);
        Assert.Contains("protected ThingClient() => _stub = null!;", code);
    }

    [ProtocFact]
    public void Service_without_the_suffix_keeps_its_name() => Assert.Contains(
        "public class RecognizerClient", Emit("message M {} service Recognizer { rpc Get(M) returns (M); }"));

    [ProtocFact]
    public void Kinds_of_calls()
    {
        var code = Emit("""
            message Req { string id = 1 [(yandex.cloud.required) = true]; }
            message Free {}
            message Res {}
            service ThingService {
              rpc Get(Req) returns (Res);
              rpc Ping(Free) returns (google.protobuf.Empty);
              rpc Watch(Req) returns (stream Res);
              rpc Upload(stream Req) returns (Res);
              rpc Talk(stream Req) returns (stream Res);
              rpc UploadOp(stream Req) returns (yandex.cloud.operation.Operation) {
                option (yandex.cloud.api.operation) = { metadata: "Res" response: "Res" };
              }
            }
            """);

        const string tasks = "global::System.Threading.Tasks.Task";
        foreach (var line in new[]
        {
            $"public virtual {tasks}<{Ns}Res> GetAsync({Ns}Req request, {Tail} =>",
            $"_stub.UnaryAsync<{Ns}Req, {Ns}Res>(\"Get\", request, {Ns}RequiredFields.Missing, options, cancellationToken);",
            $"{tasks}<global::Google.Protobuf.WellKnownTypes.Empty> PingAsync({Ns}Free request, ",
            "(\"Ping\", request, null, options, cancellationToken);",
            $"public virtual global::System.Collections.Generic.IAsyncEnumerable<{Ns}Res> WatchAsync({Ns}Req request, {Tail} =>",
            $"_stub.ServerStreamingAsync<{Ns}Req, {Ns}Res>(\"Watch\", request, {Ns}RequiredFields.Missing, ",
            $"public virtual {tasks}<global::YcSdk.ClientStream<{Ns}Req, {Ns}Res>> UploadAsync({Tail} =>",
            $"_stub.ClientStreamingAsync<{Ns}Req, {Ns}Res>(\"Upload\", options, cancellationToken);",
            $"public virtual {tasks}<global::YcSdk.DuplexStream<{Ns}Req, {Ns}Res>> TalkAsync({Tail} =>",
            $"_stub.DuplexStreamingAsync<{Ns}Req, {Ns}Res>(\"Talk\", options, cancellationToken);",
            $"global::YcSdk.ClientStream<{Ns}Req, global::YcSdk.Operation.Operation>> UploadOpAsync(",
        })
        {
            Assert.Contains(line, code);
        }
    }

    [ProtocTheory]
    [InlineData("{ metadata: \"Meta\" response: \"yandex.cloud.demo.v1.Res\" }", Ns + "Res", Ns + "Meta")]
    [InlineData("{ metadata: \"v1.Meta\" response: \"Res.Inner\" }", Ns + "Res.Types.Inner", Ns + "Meta")]
    [InlineData("{ metadata: \"Meta\" response: \"google.protobuf.Empty\" }", Empty, Ns + "Meta")]
    [InlineData("{ response: \"Res\" }", Ns + "Res", Empty)]
    [InlineData(null, "global::Google.Protobuf.WellKnownTypes.Any", "global::Google.Protobuf.WellKnownTypes.Any")]
    public void Operations_are_typed_by_the_annotation(string? annotation, string response, string metadata)
    {
        var option = annotation is null ? "" : $"option (yandex.cloud.api.operation) = {annotation};";
        var code = Emit($$"""
            message Meta {} message Res { message Inner {} } message Req {}
            service ThingService { rpc Create(Req) returns (yandex.cloud.operation.Operation) { {{option}} } }
            """);

        Assert.Contains($"Task<global::YcSdk.OperationHandle<{response}, {metadata}>> CreateAsync(", code);
        Assert.Contains($"_stub.OperationAsync<{Ns}Req, {response}, {metadata}>(\"Create\", request, null, ", code);
    }

    private const string Empty = "global::Google.Protobuf.WellKnownTypes.Empty";

    [ProtocTheory]
    [InlineData("Missing")]
    [InlineData("Parser")] // renamed: the name inside Any would not match
    public void Unknown_type_of_an_operation_is_an_error(string type)
    {
        var error = Assert.Throws<GeneratorException>(() => Emit($$"""
            message Req {} message Parser {}
            service ThingService { rpc Create(Req) returns (yandex.cloud.operation.Operation) {
              option (yandex.cloud.api.operation) = { response: "{{type}}" }; } }
            """));

        Assert.Contains($"yandex.cloud.demo.v1.ThingService/Create: type {type} ", error.Message);
    }

    [ProtocFact]
    public void Paged_method_gets_all_and_list_resolves_ids()
    {
        var code = Emit("""
            message Item { string id = 1; string name = 2; }
            message Req { int64 page_size = 1; string page_token = 2; string filter = 3; }
            message Res { repeated Item items = 1; string next_page_token = 2; map<string, Item> by_name = 3; repeated string notes = 4; }
            service ThingService { rpc List(Req) returns (Res); rpc ListOld(Req) returns (Res); }
            """);

        const string paging =
            "new(static r => r.PageToken, static (r, v) => r.PageToken = v, static r => r.NextPageToken, static r => r.Items)";
        Assert.Contains($"IAsyncEnumerable<{Ns}Item> ListAllAsync({Ns}Req request, {Tail} =>", code);
        Assert.Contains($"_stub.ListAllAsync<{Ns}Req, {Ns}Res, {Ns}Item>(\"List\", request, null, {paging}, options, ", code);
        Assert.Contains(" ListOldAllAsync(", code);
        Assert.Contains($"Task<string> ResolveIdAsync({Ns}Req request, string name, {Tail} =>", code);
        Assert.Contains(
            $"_stub.ResolveIdAsync<{Ns}Req, {Ns}Res, {Ns}Item>(\"List\", request, name, null, {paging}, "
            + "new(static r => r.Filter, static (r, v) => r.Filter = v, static i => i.Id, static i => i.Name), options, ", code);
        Assert.Equal(2, code.Split("ResolveIdAsync").Length - 1);
    }

    [ProtocTheory]
    [InlineData("int64 page_size = 1;", "repeated Item items = 1; string next_page_token = 2;")]
    [InlineData("string page_token = 2;", "repeated Item items = 1; string next_page_token = 2;")]
    [InlineData("int64 page_size = 1; string page_token = 2;", "repeated Item items = 1;")]
    [InlineData("int64 page_size = 1; string page_token = 2;", "repeated string items = 1; string next_page_token = 2;")]
    [InlineData("int64 page_size = 1; string page_token = 2;", "map<string, Item> items = 1; string next_page_token = 2;")]
    [InlineData("int64 page_size = 1; string page_token = 2;",
        "repeated Item items = 1; repeated Item more = 3; string next_page_token = 2;")]
    public void Method_that_is_not_paged_gets_no_all(string request, string response) =>
        Assert.DoesNotContain("AllAsync", Emit($$"""
            message Item {} message Req { {{request}} } message Res { {{response}} }
            service ThingService { rpc List(Req) returns (Res); }
            """));

    [ProtocTheory]
    [InlineData("", "string id = 1; string name = 2;", "List")]
    [InlineData("string filter = 3;", "string id = 1;", "List")]
    [InlineData("string filter = 3;", "string id = 1; string name = 2;", "ListMore")]
    public void Ids_are_resolved_only_by_a_list_with_a_filter_and_names(string filter, string item, string rpc)
    {
        var code = Emit($$"""
            message Item { {{item}} }
            message Req { int64 page_size = 1; string page_token = 2; {{filter}} }
            message Res { repeated Item items = 1; string next_page_token = 2; }
            service ThingService { rpc {{rpc}}(Req) returns (Res); }
            """);

        Assert.Contains("AllAsync", code);
        Assert.DoesNotContain("ResolveId", code);
    }

    [ProtocFact]
    public void Comments_are_escaped_and_deprecated_methods_marked()
    {
        var code = Emit("""
            message M {}
            // Manages <things> & more.
            service ThingService {
              // Returns a thing.
              //
              // For a [List] use </br>.
              rpc Get(M) returns (M);
              rpc Old(M) returns (M) { option deprecated = true; }
            }
            """);

        Assert.Contains("/// <summary>\n/// Manages &lt;things> &amp; more.\n/// </summary>\npublic class ThingClient", code);
        Assert.Contains("    /// Returns a thing.\n    ///\n    /// For a [List] use &lt;/br>.\n    /// </summary>\n    public", code);
        Assert.Single(code.Split("[global::System.Obsolete]").Skip(1));
        Assert.Matches(@"\[global::System\.Obsolete\]\n    public virtual \S+ OldAsync", code);
    }

    [ProtocFact]
    public void Two_methods_with_one_name_are_an_error()
    {
        var error = Assert.Throws<GeneratorException>(() => Emit("""
            message Item {} message Req { int64 page_size = 1; string page_token = 2; }
            message Res { repeated Item items = 1; string next_page_token = 2; }
            service ThingService { rpc List(Req) returns (Res); rpc ListAll(Req) returns (Res); }
            """));

        Assert.Contains("yandex.cloud.demo.v1.ThingService: two methods ListAllAsync", error.Message);
    }

    private static string Emit(string body)
    {
        using var fixture = new Fixture(("demo/v1/thing_service.proto", body));
        var set = fixture.Rewritten();
        var types = new TypeIndex(set);
        return new ClientEmitter(types, new RequiredEmitter(types))
            .Emit(set.File.Single(f => f.Name == fixture.Files[0])).Single().Code;
    }
}
