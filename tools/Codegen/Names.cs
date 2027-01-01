using System.Text;

namespace YcSdk.Codegen;

/// <summary>From proto names and paths to C# ones.</summary>
internal static class Names
{
    private const string Root = "yandex/cloud/";

    // reserved_member_names in csharp_helpers.cc of protoc.
    private static readonly string[] ReservedProperties =
    [
        "Types", "Descriptor", "Equals", "ToString", "GetHashCode", "WriteTo", "Clone", "CalculateSize", "MergeFrom",
        "OnConstruction", "Parser",
    ];

    private static readonly string[] CoreFolders = ["api", "operation", "endpoint"];

    public static bool IsOurs(string protoPath) => protoPath.StartsWith("yandex/", StringComparison.Ordinal);

    /// <summary>The namespace repeats the folder, not the proto package.</summary>
    public static string Namespace(string protoPath)
    {
        if (!protoPath.StartsWith(Root, StringComparison.Ordinal))
        {
            throw new GeneratorException($"{protoPath}: expected a file under {Root}");
        }

        var folders = protoPath[Root.Length..].Split('/')[..^1];
        return string.Join('.', folders.Select(Segment).Prepend("YcSdk"));
    }

    /// <summary>The folder of a namespace inside Generated/ or Generated/Core/: the one protoc uses.</summary>
    public static string Folder(string ns) => ns == "YcSdk" ? "" : ns["YcSdk.".Length..].Replace('.', '/');

    public static bool IsCore(string protoPath)
    {
        var path = protoPath[Root.Length..];
        return path == "iam/v1/iam_token_service.proto" || !path.Contains('/')
            || CoreFolders.Contains(path[..path.IndexOf('/')]);
    }

    /// <summary>The property protoc generates for a field of a message (UnderscoresToPascalCase, GetPropertyName).</summary>
    public static string Property(string field, string message)
    {
        var name = new StringBuilder();
        var upper = true;
        foreach (var c in field)
        {
            if (char.IsAsciiLetter(c))
            {
                name.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }
            else
            {
                if (char.IsAsciiDigit(c))
                {
                    name.Append(c);
                }

                upper = true;
            }
        }

        var property = name.ToString();
        if (char.IsAsciiDigit(property[0]))
        {
            property = "_" + property;
        }

        return property == message || ReservedProperties.Contains(property) ? property + "_" : property;
    }

    private static string Segment(string folder) =>
        string.Concat(folder.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
