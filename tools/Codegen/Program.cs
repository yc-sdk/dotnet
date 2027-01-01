using System.Diagnostics;
using YcSdk.Codegen;

// Usage, from the root of the repository: dotnet run --project tools/Codegen
var time = Stopwatch.StartNew();
try
{
    if (!File.Exists("cloudapi/yandex/cloud/validation.proto"))
    {
        throw new GeneratorException("run it from the root of the repository, after: git submodule update --init");
    }

    Generator.Run(
        ["cloudapi", "cloudapi/third_party/googleapis"], "src/YcSdk", "tools/Codegen/required.txt");
    Console.WriteLine($"src/YcSdk/Generated is up to date, {time.Elapsed.TotalSeconds:F0} s");
    return 0;
}
catch (GeneratorException e)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 1;
}
