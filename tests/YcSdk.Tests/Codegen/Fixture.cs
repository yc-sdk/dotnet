using System.Runtime.CompilerServices;
using Google.Protobuf.Reflection;
using YcSdk.Codegen;

namespace YcSdk.Tests.Codegen;

/// <summary>A test that runs protoc.</summary>
internal sealed class ProtocFactAttribute : FactAttribute
{
    public ProtocFactAttribute([CallerFilePath] string? file = null, [CallerLineNumber] int line = -1)
        : base(file, line) => Skip = Protoc.IsSupported ? null : "protoc of Grpc.Tools needs glibc";
}

/// <summary>A parameterized test that runs protoc.</summary>
internal sealed class ProtocTheoryAttribute : TheoryAttribute
{
    public ProtocTheoryAttribute([CallerFilePath] string? file = null, [CallerLineNumber] int line = -1)
        : base(file, line) => Skip = Protoc.IsSupported ? null : "protoc of Grpc.Tools needs glibc";
}

/// <summary>Small protos in a temporary folder; the options come from the real cloudapi.</summary>
internal sealed class Fixture : IDisposable
{
    public static readonly string Repository = FindRepository();

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("yc-sdk-codegen-");

    /// <summary>Each file is a path under yandex/cloud/ and a body; syntax, package and the usual imports are added.</summary>
    public Fixture(params (string Path, string Body)[] files)
    {
        Files = [.. files.Select(f => "yandex/cloud/" + f.Path)];
        foreach (var (path, body) in files)
        {
            var file = Path.Combine(Protos, "yandex/cloud", path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var package = "yandex.cloud." + Path.GetDirectoryName(path)!.Replace('\\', '/').Replace('/', '.');
            File.WriteAllText(file, $"""
                syntax = "proto3";
                package {package};
                import "google/protobuf/any.proto";
                import "google/protobuf/empty.proto";
                import "google/protobuf/field_mask.proto";
                import "google/protobuf/wrappers.proto";
                import "yandex/cloud/api/operation.proto";
                import "yandex/cloud/operation/operation.proto";
                import "yandex/cloud/validation.proto";
                {body}
                """);
        }
    }

    public string[] Files { get; }

    public string Protos => Path.Combine(_folder.FullName, "protos");

    /// <summary>The first root has the protos to generate; the others only resolve imports.</summary>
    public string[] Roots =>
        [Protos, Path.Combine(Repository, "cloudapi"), Path.Combine(Repository, "cloudapi/third_party/googleapis")];

    public FileDescriptorSet Describe() => Protoc.Describe(Roots, Files);

    public FileDescriptorSet Rewritten()
    {
        var set = Describe();
        Descriptors.Rewrite(set);
        return set;
    }

    /// <summary>What protoc generates from the rewritten descriptors: path → text.</summary>
    public Dictionary<string, string> Messages()
    {
        var output = Path.Combine(_folder.FullName, "out");
        Protoc.GenerateMessages(Rewritten(), Files, output);
        return Directory.GetFiles(output, "*", SearchOption.AllDirectories).ToDictionary(
            f => Path.GetRelativePath(output, f).Replace('\\', '/'), File.ReadAllText);
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "YcSdk.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("YcSdk.slnx not found");
        }

        return folder.FullName;
    }
}
