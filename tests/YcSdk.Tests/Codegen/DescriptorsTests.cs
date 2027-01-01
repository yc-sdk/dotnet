using YcSdk.Codegen;

namespace YcSdk.Tests.Codegen;

public class DescriptorsTests
{
    [ProtocFact]
    public void Namespace_comes_from_the_folder_even_if_the_proto_has_its_own()
    {
        using var fixture = new Fixture(
            ("demo/v1/thing.proto", "option csharp_namespace = \"Other\"; message Thing {}"));

        Assert.Contains("namespace YcSdk.Demo.V1 {", fixture.Messages()["Demo/V1/Thing.g.cs"]);
    }

    [ProtocFact]
    public void Namespace_equal_to_a_type_gets_s()
    {
        using var fixture = new Fixture(
            ("demo/v1/endpoint.proto", "message Endpoint {}"),
            ("demo/v1/endpoint/mysql.proto", "message Mysql {}"));

        Assert.Contains("namespace YcSdk.Demo.V1.Endpoints {", fixture.Messages()["Demo/V1/Endpoints/Mysql.g.cs"]);
    }

    [ProtocFact]
    public void Namespace_still_equal_to_a_type_is_an_error()
    {
        using var fixture = new Fixture(
            ("demo/v1/endpoint.proto", "message Endpoint {} message Endpoints {}"),
            ("demo/v1/endpoint/mysql.proto", "message Mysql {}"));

        var error = Assert.Throws<GeneratorException>(fixture.Rewritten);
        Assert.Contains("YcSdk.Demo.V1.Endpoints", error.Message);
    }

    [ProtocFact]
    public void Reserved_message_is_renamed_with_its_references()
    {
        using var fixture = new Fixture(("demo/v1/parser.proto", """
            message Parser { message Inner {} enum Kind { NONE = 0; } }
            message Outer { Parser parser = 1; Parser.Inner inner = 2; Parser.Kind kind = 3; Descriptor d = 4; message Descriptor {} }
            service ParserService { rpc Get(Parser) returns (Outer.Descriptor); }
            """));

        var code = fixture.Messages()["Demo/V1/Parser.g.cs"];
        Assert.Contains("class ParserMessage :", code);
        Assert.Contains("global::YcSdk.Demo.V1.ParserMessage.Types.Inner Inner {", code);
        Assert.Contains("global::YcSdk.Demo.V1.ParserMessage.Types.Kind Kind {", code);
        Assert.Contains("global::YcSdk.Demo.V1.Outer.Types.DescriptorMessage D {", code);
        var method = fixture.Rewritten().File.Single(f => f.Name == fixture.Files[0]).Service[0].Method[0];
        Assert.Equal(".yandex.cloud.demo.v1.ParserMessage", method.InputType);
        Assert.Equal(".yandex.cloud.demo.v1.Outer.DescriptorMessage", method.OutputType);
    }

    [ProtocFact]
    public void Required_field_is_documented()
    {
        using var fixture = new Fixture(("demo/v1/thing.proto", """
            message Thing {
              // The name.
              string name = 1 [(yandex.cloud.required) = true];
              string bare = 2 [(yandex.cloud.required) = true];
              // Optional one.
              string other = 3;
              message Nested {
                string deep = 1 [(yandex.cloud.required) = true]; // After the field.
              }
              oneof source { string url = 4 [(yandex.cloud.required) = true]; }
            }
            """));

        var code = fixture.Messages()["Demo/V1/Thing.g.cs"];
        Assert.Equal(3, code.Split("/// Required.\n").Length - 1);
        Assert.Contains("/// The name.\n    /// Required.\n    /// </summary>", code);
        Assert.Contains("/// After the field.\n", code);
    }
}
