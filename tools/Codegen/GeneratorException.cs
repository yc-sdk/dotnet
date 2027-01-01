namespace YcSdk.Codegen;

/// <summary>cloudapi has something the rules do not cover: generation stops, and a person decides.</summary>
internal sealed class GeneratorException(string message) : Exception(message);
