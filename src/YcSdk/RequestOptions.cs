namespace YcSdk;

/// <summary>Settings of one call.</summary>
public sealed class RequestOptions
{
    /// <summary>The deadline of the whole call: retries, the token and the address included. No limit by default.</summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>Headers of the call, on top of the headers of the SDK.</summary>
    public IDictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The idempotency key of a unary call; a random one by default.</summary>
    public string? IdempotencyKey { get; init; }
}
