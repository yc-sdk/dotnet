using Google.Protobuf;

namespace YcSdk;

/// <summary>A long-running operation with a typed result and typed metadata.</summary>
/// <typeparam name="TResponse">The result of the operation.</typeparam>
/// <typeparam name="TMetadata">The metadata of the operation.</typeparam>
public class OperationHandle<TResponse, TMetadata>
    where TResponse : class, IMessage<TResponse>, new()
    where TMetadata : class, IMessage<TMetadata>, new()
{
    /// <summary>For mocks.</summary>
    protected OperationHandle()
    {
    }
}
