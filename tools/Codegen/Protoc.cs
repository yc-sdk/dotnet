using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace YcSdk.Codegen;

/// <summary>Runs protoc from the Grpc.Tools package.</summary>
internal static class Protoc
{
    private static readonly string Package = typeof(Protoc).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "GrpcTools").Value!;

    /// <summary>The Linux binary needs glibc.</summary>
    public static bool IsSupported => !RuntimeInformation.RuntimeIdentifier.StartsWith("linux-musl", StringComparison.Ordinal);

    /// <summary>Descriptors of the files and their imports, with comments. Files are relative to one of the roots.</summary>
    public static FileDescriptorSet Describe(IReadOnlyList<string> roots, IEnumerable<string> files)
    {
        var output = Path.GetTempFileName();
        try
        {
            Run([
                .. roots.Append(Path.Combine(Package, "build", "native", "include")).Select(r => "-I" + r),
                "--include_imports", "--include_source_info", "--descriptor_set_out=" + output,
                .. files,
            ]);
            return Descriptors.Parse(File.ReadAllBytes(output));
        }
        finally
        {
            File.Delete(output);
        }
    }

    /// <summary>Writes the messages and enums of the files; the folders repeat the namespaces.</summary>
    public static void GenerateMessages(FileDescriptorSet set, IReadOnlyCollection<string> files, string outDir)
    {
        if (files.Count == 0)
        {
            return;
        }

        var input = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(input, set.ToByteArray());
            Directory.CreateDirectory(outDir);
            Run([
                "--descriptor_set_in=" + input, "--csharp_out=" + outDir,
                "--csharp_opt=base_namespace=YcSdk,file_extension=.g.cs",
                .. files,
            ]);
        }
        finally
        {
            File.Delete(input);
        }
    }

    private static void Run(string[] arguments)
    {
        if (!IsSupported)
        {
            throw new GeneratorException("protoc of Grpc.Tools needs glibc: run the generator on another system");
        }

        var folder = OperatingSystem.IsWindows() ? "windows_x64"
            : OperatingSystem.IsMacOS() ? "macosx_universal"
            : RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "linux_arm64" : "linux_x64";
        var protoc = Path.Combine(Package, "tools", folder, OperatingSystem.IsWindows() ? "protoc.exe" : "protoc");

        // A thousand paths do not fit into a Windows command line.
        var argumentFile = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(argumentFile, arguments);
            using var process = Process.Start(new ProcessStartInfo(protoc, ["@" + argumentFile])
            {
                RedirectStandardError = true,
            })!;
            var errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new GeneratorException($"protoc failed with exit code {process.ExitCode}:\n{errors}");
            }
        }
        finally
        {
            File.Delete(argumentFile);
        }
    }
}
