using YcSdk.Codegen;

namespace YcSdk.Tests.Codegen;

public class RequiredEmitterTests
{
    private const string Required = "[(yandex.cloud.required) = true]";

    [ProtocFact]
    public void Each_kind_of_field_is_compared_with_its_default()
    {
        var code = Emit($$"""
            enum Color { NONE = 0; }
            message Thing {
              string name = 1 {{Required}};
              bytes data = 2 {{Required}};
              int64 size = 3 {{Required}};
              double rate = 4 {{Required}};
              bool on = 5 {{Required}};
              Color color = 6 {{Required}};
              google.protobuf.Any spec = 7 {{Required}};
              google.protobuf.Int64Value wrapped = 8 {{Required}};
              repeated string list = 9 {{Required}};
              map<string, string> labels = 10 {{Required}};
              optional string maybe = 11 {{Required}};
              optional int64 maybe_size = 12 {{Required}};
              string free = 13;
            }
            """);

        foreach (var line in new[]
        {
            """if (m.Name.Length == 0) return "name";""",
            """if (m.Data.Length == 0) return "data";""",
            """if (m.Size == 0) return "size";""",
            """if (m.Rate == 0) return "rate";""",
            """if (!m.On) return "on";""",
            """if (m.Color == 0) return "color";""",
            """if (m.Spec is null) return "spec";""",
            """if (m.Wrapped is null) return "wrapped";""",
            """if (m.List.Count == 0) return "list";""",
            """if (m.Labels.Count == 0) return "labels";""",
            """if (!m.HasMaybe) return "maybe";""",
            """if (!m.HasMaybeSize) return "maybe_size";""",
        })
        {
            Assert.Contains(line, code);
        }

        Assert.DoesNotContain("free", code);
        Assert.Contains("internal static string? Missing(global::YcSdk.Demo.V1.Thing m)", code);
    }

    [ProtocFact]
    public void Nested_messages_are_checked_with_the_path_to_the_element()
    {
        var code = Emit($$"""
            message Part { string id = 1 {{Required}}; }
            message Plain { string id = 1; }
            message Thing {
              Part one = 1;
              repeated Part many = 2;
              map<string, Part> named = 3;
              oneof source { Part part = 4; string url = 5 {{Required}}; }
              Plain plain = 6;
              map<string, string> labels = 7;
            }
            """);

        const string check = "global::YcSdk.Demo.V1.RequiredFields.Missing";
        Assert.Contains($$"""if (m.One is { } v1 && {{check}}(v1) is { } p1) return "one." + p1;""", code);
        Assert.Contains("for (var i = 0; i < m.Many.Count; i++)", code);
        Assert.Contains($$"""if ({{check}}(m.Many[i]) is { } p) return $"many[{i}]." + p;""", code);
        Assert.Contains("foreach (var (k, v) in m.Named)", code);
        Assert.Contains($$"""if ({{check}}(v) is { } p) return $"named[\"{k}\"]." + p;""", code);
        Assert.Contains($$"""if (m.Part is { } v4 && {{check}}(v4) is { } p4) return "part." + p4;""", code);
        Assert.DoesNotContain("Url", code);
        Assert.DoesNotContain("Plain", code);
        Assert.DoesNotContain("Labels", code);
    }

    [ProtocFact]
    public void Recursive_messages_are_checked()
    {
        var code = Emit($$"""
            message Node { string id = 1 {{Required}}; Node left = 2; Other other = 3; }
            message Other { Node node = 1; }
            message Loop { Loop next = 1; }
            """);

        Assert.Contains("m.Left is { } v2", code);
        Assert.Contains("Missing(global::YcSdk.Demo.V1.Other m)", code);
        Assert.DoesNotContain("Loop", code);
    }

    [ProtocFact]
    public void Update_mask_turns_the_check_off()
    {
        var code = Emit($$"""
            message UpdateThingRequest { string id = 1 {{Required}}; google.protobuf.FieldMask update_mask = 2; }
            message UpdateOtherRequest { string id = 1 {{Required}}; google.protobuf.FieldMask field_mask = 2; }
            message GetThingRequest { string id = 1 {{Required}}; google.protobuf.FieldMask field_mask = 2; }
            message UpdateOddRequest { string id = 1 {{Required}}; string update_mask = 2; }
            """);

        Assert.Equal(["UpdateThingRequest", "UpdateOtherRequest"], code.Split("internal static").Skip(1)
            .Where(method => method.Contains("Mask is { Paths.Count: > 0 }) return null;"))
            .Select(method => method.Split(" m)")[0].Split('.')[^1]));
        Assert.Contains("if (m.UpdateMask is { Paths.Count: > 0 }) return null;", code);
        Assert.Contains("if (m.FieldMask is { Paths.Count: > 0 }) return null;", code);
    }

    [ProtocFact]
    public void Names_of_properties_are_the_ones_protoc_generates()
    {
        using var fixture = new Fixture(("demo/v1/thing.proto", $$"""
            message Zone {
              string zone = 1 {{Required}};
              string v4_cidr = 2 {{Required}};
              string ipv6addr = 3 {{Required}};
              string config_set_7 = 4 {{Required}};
              string types = 5 {{Required}};
              string mixedCase = 6 {{Required}};
              string parser = 7 {{Required}};
              string descriptor = 8 {{Required}};
              string clone = 9 {{Required}};
              string equals = 10 {{Required}};
              string merge_from = 11 {{Required}};
              string _2x = 12 {{Required}};
            }
            """));

        var messages = fixture.Messages()["Demo/V1/Thing.g.cs"];
        var code = new RequiredEmitter(new TypeIndex(fixture.Rewritten())).Emit().Single(f => f.Namespace == "YcSdk.Demo.V1").Code;
        foreach (var property in new[] { "Zone_", "V4Cidr", "Ipv6Addr", "ConfigSet7", "Types_", "MixedCase", "Parser_", "Descriptor_", "Clone_", "Equals_",
            "MergeFrom_", "_2X" })
        {
            Assert.Contains($"public string {property} {{", messages);
            Assert.Contains($"if (m.{property}.Length == 0)", code);
        }
    }

    [ProtocFact]
    public void Messages_of_other_namespaces_and_nested_types_are_referenced_in_full()
    {
        using var fixture = new Fixture(
            ("demo/v1/thing.proto", $$"""
                message Thing { message Part { string id = 1 {{Required}}; } Part part = 1; string b = 2 {{Required}}; }
                """),
            ("demo/v1/sub/other.proto", """
                import "yandex/cloud/demo/v1/thing.proto";
                message Other { yandex.cloud.demo.v1.Thing thing = 1; }
                message Free {}
                """));
        var emitter = new RequiredEmitter(new TypeIndex(fixture.Rewritten()));

        var files = emitter.Emit().ToDictionary(f => f.Namespace, f => f.Code);
        Assert.Contains("Missing(global::YcSdk.Demo.V1.Thing.Types.Part m)", files["YcSdk.Demo.V1"]);
        Assert.Contains("global::YcSdk.Demo.V1.RequiredFields.Missing(v1)", files["YcSdk.Demo.V1.Sub"]);
        Assert.Equal("global::YcSdk.Demo.V1.Sub.RequiredFields.Missing", emitter.Reference(".yandex.cloud.demo.v1.sub.Other"));
        Assert.Null(emitter.Reference(".yandex.cloud.demo.v1.sub.Free"));
        Assert.Equal(
            ["yandex.cloud.demo.v1.Thing.Part.id", "yandex.cloud.demo.v1.Thing.b"],
            emitter.Fields().Where(f => f.Contains(".demo.")));
    }

    private static string Emit(string body)
    {
        using var fixture = new Fixture(("demo/v1/thing.proto", body));
        return new RequiredEmitter(new TypeIndex(fixture.Rewritten())).Emit()
            .Single(f => f.Namespace == "YcSdk.Demo.V1").Code;
    }
}
