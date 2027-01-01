using System.Runtime.Versioning;
using YcSdk.Codegen;

namespace YcSdk.Tests.Codegen;

public class GeneratorTests
{
    private const string Good = """
        message Req { string id = 1 [(yandex.cloud.required) = true]; }
        message Res {}
        service ThingService { rpc Get(Req) returns (Res); rpc Watch(Req) returns (stream Res); }
        """;

    [ProtocFact]
    public void Writes_messages_clients_checks_and_lists()
    {
        using var fixture = new Fixture(("demo/v1/thing_service.proto", Good), ("iam/v1/iam_token_service.proto", """
            message CreateReq { string jwt = 1 [(yandex.cloud.required) = true]; }
            service IamTokenService { rpc Create(CreateReq) returns (CreateReq); }
            """));
        using var library = new Library();

        library.Generate(fixture);

        Assert.Equal(
            [
                "Core/Iam/V1/IamTokenClient.g.cs", "Core/Iam/V1/IamTokenService.g.cs", "Core/Iam/V1/RequiredFields.g.cs",
                "Core/StreamingMethods.g.cs",
                "Demo/V1/RequiredFields.g.cs", "Demo/V1/ThingClient.g.cs", "Demo/V1/ThingService.g.cs",
            ],
            library.Files.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("\"yandex.cloud.demo.v1.ThingService/Watch\",", library.Files["Core/StreamingMethods.g.cs"]);
        Assert.DoesNotContain("ThingService/Get", library.Files["Core/StreamingMethods.g.cs"]);
        Assert.Equal(
            "yandex.cloud.demo.v1.Req.id\nyandex.cloud.iam.v1.CreateReq.jwt\n", File.ReadAllText(library.RequiredList));
    }

    [ProtocFact]
    public void Second_run_gives_the_same_files_and_removes_the_old_ones()
    {
        using var fixture = new Fixture(("demo/v1/thing_service.proto", Good));
        using var library = new Library();
        library.Generate(fixture);
        var first = library.Files;
        library.Write("Generated/Gone/V1/Old.g.cs", "old");

        library.Generate(fixture);

        Assert.Equal(first, library.Files);
        Assert.DoesNotContain(library.Files.Values, text => text.Contains('\r') || text.StartsWith('\uFEFF'));
    }

    [ProtocFact]
    public void Failure_keeps_the_previous_output()
    {
        using var good = new Fixture(("demo/v1/thing_service.proto", Good));
        using var bad = new Fixture(("demo/v1/thing_service.proto", """
            message Req {}
            service ThingService { rpc Create(Req) returns (yandex.cloud.operation.Operation) {
              option (yandex.cloud.api.operation) = { response: "Missing" }; } }
            """));
        using var library = new Library();
        library.Generate(good);
        var before = library.Files;

        Assert.Throws<GeneratorException>(() => library.Generate(bad));

        Assert.Equal(before, library.Files);
    }

    [ProtocFact]
    [UnsupportedOSPlatform("windows")]
    public void Output_that_cannot_be_deleted_does_not_damage_the_new_one()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "uses Unix permissions");
        using var fixture = new Fixture(("demo/v1/thing_service.proto", Good));
        using var library = new Library();
        library.Generate(fixture);
        var complete = library.Files;
        library.Write("Generated/Old/Locked.g.cs", "old");
        var locked = library.Path("Generated/Old");
        File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        Assert.ThrowsAny<SystemException>(() => library.Generate(fixture));

        Assert.Equal(complete, library.Files);
        File.SetUnixFileMode(library.Path(Generator.StagingFolder + "/old/Old"),
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    [ProtocFact]
    public void Leftovers_of_an_interrupted_run_are_dropped()
    {
        using var fixture = new Fixture(("demo/v1/thing_service.proto", Good));
        using var library = new Library();
        library.Write(Generator.StagingFolder + "/new/Ghost/V1/Ghost.g.cs", "ghost");

        library.Generate(fixture);

        Assert.DoesNotContain(library.Files.Keys, path => path.Contains("Ghost"));
        Assert.False(Directory.Exists(library.Path(Generator.StagingFolder)));
    }

    [ProtocTheory]
    [InlineData("Internal/Stub.cs", "internal/v1/thing.proto", "Internal")]
    [InlineData("Sdk.cs", "sdk/v1/thing.proto", "Sdk")]
    public void Area_named_like_handwritten_code_is_an_error(string file, string proto, string name)
    {
        using var fixture = new Fixture((proto, "message M {}"));
        using var library = new Library();
        library.Write(file, "");

        var error = Assert.Throws<GeneratorException>(() => library.Generate(fixture));
        Assert.Contains($"YcSdk.{name}", error.Message);
    }

    [ProtocFact]
    public void Files_that_differ_only_in_case_are_an_error()
    {
        using var fixture = new Fixture(
            ("demo/v1/thing_client.proto", "message M {}"),
            ("demo/v1/things.proto", "message N {} service THINGService { rpc Get(N) returns (N); }"));
        using var library = new Library();

        var error = Assert.Throws<GeneratorException>(() => library.Generate(fixture));
        Assert.Contains("Demo/V1/THINGClient.g.cs", error.Message);
    }

    private sealed class Library : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("yc-sdk-library-");

        public string RequiredList => Path("required.txt");

        public string Path(string path) => System.IO.Path.Combine(_folder.FullName, path);

        public Dictionary<string, string> Files
        {
            get
            {
                var generated = Path("Generated");
                return Directory.GetFiles(generated, "*", SearchOption.AllDirectories).ToDictionary(
                    f => System.IO.Path.GetRelativePath(generated, f).Replace('\\', '/'), File.ReadAllText);
            }
        }

        public void Generate(Fixture fixture) => Generator.Run(fixture.Roots, _folder.FullName, RequiredList);

        public void Write(string path, string text)
        {
            var file = Path(path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }

        public void Dispose() => _folder.Delete(recursive: true);
    }
}
