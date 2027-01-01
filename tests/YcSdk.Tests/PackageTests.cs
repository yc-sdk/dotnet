using System.Diagnostics;
using System.IO.Compression;
using System.Xml.Linq;

namespace YcSdk.Tests;

/// <summary>Tests of what tests/aot.sh builds: the nupkg and the Native AOT application published from it.</summary>
public class PackageTests
{
    private const long MaxBinarySize = 10 * 1024 * 1024;

    private static readonly string? Artifacts = Environment.GetEnvironmentVariable("YCSDK_ARTIFACTS");

    public static bool IsBuilt => Artifacts is not null;

    [Fact(Skip = "run tests/aot.sh", SkipUnless = nameof(IsBuilt))]
    public void Package_has_only_expected_files_and_dependencies()
    {
        using var package = ZipFile.OpenRead(Directory.GetFiles(Path.Combine(Artifacts!, "feed"), "*.nupkg").Single());
        using var nuspec = package.GetEntry("YcSdk.nuspec")!.Open();
        var dependencies = XDocument.Load(nuspec).Descendants()
            .Where(e => e.Name.LocalName == "dependency")
            .Select(e => (string)e.Attribute("id")!);

        // The NuGet client adds these three to every package.
        var files = package.Entries.Select(e => e.FullName)
            .Where(f => f != "[Content_Types].xml" && !f.StartsWith("_rels/") && !f.StartsWith("package/"));

        Assert.Equal(
            ["Google.Api.CommonProtos", "Google.Protobuf", "Grpc.Net.Client", "Microsoft.Extensions.Logging.Abstractions"],
            dependencies.Order(StringComparer.Ordinal));
        Assert.Equal(
            ["LICENSE", "NOTICE", "README.md", "YcSdk.nuspec", "lib/net10.0/YcSdk.dll", "lib/net10.0/YcSdk.xml"],
            files.Order(StringComparer.Ordinal));
    }

    [Fact(Skip = "run tests/aot.sh", SkipUnless = nameof(IsBuilt))]
    public async Task Aot_binary_passes_checks()
    {
        var binary = Path.Combine(Artifacts!, "app", OperatingSystem.IsWindows() ? "YcSdk.AotApp.exe" : "YcSdk.AotApp");
        await using var server = await FakeServer.StartAsync();
        var ca = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(ca, server.Ca.ExportCertificatePem(), TestContext.Current.CancellationToken);
            var start = new ProcessStartInfo(binary, [server.Address.ToString(), ca])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(start)!;
            var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);

            Assert.True(process.ExitCode == 0, $"exit code {process.ExitCode}\n{output}{await error}");
            Assert.Contains("dynamic code: False", output);
            Assert.InRange(new FileInfo(binary).Length, 1, MaxBinarySize);
        }
        finally
        {
            File.Delete(ca);
        }
    }
}
