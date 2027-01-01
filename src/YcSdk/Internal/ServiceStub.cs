using Google.Protobuf;

namespace YcSdk.Internal;

/// <summary>
/// The contract between the generated clients and core. <c>missing</c> is the generated check of required fields: it
/// returns the path of the first missing one. Errors in arguments are thrown at once, not through the task.
/// </summary>
internal sealed class ServiceStub(Sdk sdk, string service)
{
    private readonly Sdk _sdk = sdk ?? throw new ArgumentNullException(nameof(sdk));

    public Task<TResponse> UnaryAsync<TRequest, TResponse>(
        string method, TRequest request, Func<TRequest, string?>? missing,
        RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new()
    {
        Check(request, missing);
        throw NotImplemented(method);
    }

    public Task<OperationHandle<TResponse, TMetadata>> OperationAsync<TRequest, TResponse, TMetadata>(
        string method, TRequest request, Func<TRequest, string?>? missing,
        RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new()
        where TMetadata : class, IMessage<TMetadata>, new()
    {
        Check(request, missing);
        throw NotImplemented(method);
    }

    public IAsyncEnumerable<TResponse> ServerStreamingAsync<TRequest, TResponse>(
        string method, TRequest request, Func<TRequest, string?>? missing,
        RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new()
    {
        Check(request, missing);
        throw NotImplemented(method);
    }

    public Task<ClientStream<TRequest, TResponse>> ClientStreamingAsync<TRequest, TResponse>(
        string method, RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new() => throw NotImplemented(method);

    public Task<DuplexStream<TRequest, TResponse>> DuplexStreamingAsync<TRequest, TResponse>(
        string method, RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new() => throw NotImplemented(method);

    public IAsyncEnumerable<TItem> ListAllAsync<TRequest, TResponse, TItem>(
        string method, TRequest request, Func<TRequest, string?>? missing, Paging<TRequest, TResponse, TItem> paging,
        RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new()
    {
        Check(request, missing);
        throw NotImplemented(method);
    }

    public Task<string> ResolveIdAsync<TRequest, TResponse, TItem>(
        string method, TRequest request, string name, Func<TRequest, string?>? missing,
        Paging<TRequest, TResponse, TItem> paging, Naming<TRequest, TItem> naming,
        RequestOptions? options, CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new()
    {
        Check(request, missing);
        ArgumentException.ThrowIfNullOrEmpty(name);
        throw NotImplemented(method);
    }

    private static void Check<TRequest>(TRequest request, Func<TRequest, string?>? missing)
        where TRequest : class, IMessage<TRequest>, new()
    {
        ArgumentNullException.ThrowIfNull(request);
        if (missing?.Invoke(request) is { } path)
        {
            throw new ArgumentException(
                $"{request.Descriptor.FullName}: required field \"{path}\" is not set", nameof(request));
        }
    }

    // Subprojects 3a and 3b replace it with calls. A Method<,> must then be one object per RPC and process: GrpcChannel
    // caches them by reference and never forgets, so a new one per call is a leak.
    private NotImplementedException NotImplemented(string method) => new($"{service}/{method} ({_sdk})");
}

/// <summary>Access to the paging fields of a method.</summary>
internal sealed record Paging<TRequest, TResponse, TItem>(
    Func<TRequest, string> GetPageToken, Action<TRequest, string> SetPageToken,
    Func<TResponse, string> GetNextPageToken, Func<TResponse, IEnumerable<TItem>> GetItems);

/// <summary>Access to the filter of a List method and to the ID and name of its items.</summary>
internal sealed record Naming<TRequest, TItem>(
    Func<TRequest, string> GetFilter, Action<TRequest, string> SetFilter,
    Func<TItem, string> GetId, Func<TItem, string> GetName);
