using Google.Protobuf.Reflection;

namespace YcSdk.Codegen;

/// <summary>The whole run: protos → src/YcSdk/Generated/ and the list of required fields.</summary>
internal static class Generator
{
    /// <summary>Under obj/, so leftovers of an interrupted run are neither compiled nor committed.</summary>
    internal const string StagingFolder = "obj/codegen";

    /// <param name="roots">Import roots; everything under yandex/ of the first one is generated.</param>
    /// <param name="library">The project folder; its folder Generated is replaced as a whole.</param>
    /// <param name="requiredList">The file for the sorted list of required fields.</param>
    public static void Run(IReadOnlyList<string> roots, string library, string requiredList)
    {
        string[] protos = [.. Directory.GetFiles(Path.Combine(roots[0], "yandex"), "*.proto", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(roots[0], f).Replace('\\', '/')).Order(StringComparer.Ordinal)];
        var set = Protoc.Describe(roots, protos);
        Descriptors.Rewrite(set);

        // protoc puts a file after its imports; the order of our output must not depend on them.
        var files = set.File.Where(f => protos.Contains(f.Name)).OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
        CheckHandwrittenNames(files, library);

        var types = new TypeIndex(set);
        var required = new RequiredEmitter(types);
        var clients = new ClientEmitter(types, required);
        var output = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["Core/StreamingMethods.g.cs"] = EmitStreamingMethods(files),
        };
        foreach (var file in files)
        {
            foreach (var (name, code) in clients.Emit(file))
            {
                Add($"{FolderOf(file)}{name}.g.cs", code);
            }
        }

        foreach (var (ns, code) in required.Emit())
        {
            // The files of YcSdk.Iam.V1 are in both folders, so the check goes to the one of the area.
            if (files.Where(f => TypeIndex.Namespace(f) == ns).MinBy(f => Names.IsCore(f.Name)) is { } file)
            {
                Add($"{FolderOf(file)}RequiredFields.g.cs", code);
            }
        }

        CheckPaths(output.Keys.Concat(files.Select(MessagesPath)));

        var generated = Path.Combine(library, "Generated");
        var work = Path.Combine(library, StagingFolder);
        var staging = Path.Combine(work, "new");
        var old = Path.Combine(work, "old");
        DeleteFolder(work);
        Directory.CreateDirectory(staging);
        Protoc.GenerateMessages(set, [.. protos.Where(Names.IsCore)], Path.Combine(staging, "Core"));
        Protoc.GenerateMessages(set, [.. protos.Where(p => !Names.IsCore(p))], staging);
        foreach (var (path, code) in output)
        {
            var file = Path.Combine(staging, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, code);
        }

        // Two renames: whatever fails, a complete output is in place.
        if (Directory.Exists(generated))
        {
            Directory.Move(generated, old);
        }

        try
        {
            Directory.Move(staging, generated);
        }
        catch (Exception) when (Directory.Exists(old))
        {
            Directory.Move(old, generated);
            throw;
        }

        File.WriteAllText(requiredList, string.Concat(required.Fields().Select(f => f + "\n")));
        DeleteFolder(work);

        void Add(string path, string code)
        {
            if (!output.TryAdd(path, code))
            {
                throw new GeneratorException($"two files {path}");
            }
        }
    }

    private static void DeleteFolder(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static string FolderOf(FileDescriptorProto file)
    {
        var folder = Names.Folder(TypeIndex.Namespace(file));
        return (Names.IsCore(file.Name) ? "Core/" : "") + (folder.Length == 0 ? "" : folder + "/");
    }

    private static string MessagesPath(FileDescriptorProto file) =>
        $"{FolderOf(file)}{Names.Property(Path.GetFileNameWithoutExtension(file.Name), "")}.g.cs";

    // On macOS and Windows the second file would silently replace the first one.
    private static void CheckPaths(IEnumerable<string> paths)
    {
        var clash = paths.GroupBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (clash is not null)
        {
            throw new GeneratorException($"one file for several outputs: {string.Join(", ", clash)}");
        }
    }

    private static void CheckHandwrittenNames(List<FileDescriptorProto> files, string library)
    {
        var handwritten = new DirectoryInfo(library).GetFileSystemInfos()
            .Select(f => Path.GetFileNameWithoutExtension(f.Name)).Where(n => n != "Generated").ToHashSet();
        foreach (var file in files)
        {
            var segments = TypeIndex.Namespace(file).Split('.');
            if (segments.Length > 1 && handwritten.Contains(segments[1]))
            {
                throw new GeneratorException($"{file.Name}: YcSdk.{segments[1]} is taken by the handwritten code");
            }
        }
    }

    private static string EmitStreamingMethods(List<FileDescriptorProto> files)
    {
        var code = new Code("YcSdk.Internal");
        code.Line("/// <summary>Streaming methods as package.Service/Method: they must not be retried.</summary>");
        code.Block("internal static class StreamingMethods", () =>
        {
            code.Line("internal static readonly string[] All =");
            code.Line("[");
            foreach (var method in files.SelectMany(f => f.Service.SelectMany(s => s.Method
                .Where(m => m.ClientStreaming || m.ServerStreaming).Select(m => $"{f.Package}.{s.Name}/{m.Name}")))
                .Order(StringComparer.Ordinal))
            {
                code.Line($"    \"{method}\",");
            }

            code.Line("];");
        });
        return code.ToString();
    }
}
