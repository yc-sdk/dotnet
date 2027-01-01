using Google.Protobuf;

namespace YcSdk;

/// <summary>A call that sends a stream of messages and gets one response.</summary>
/// <typeparam name="TRequest">A message to send.</typeparam>
/// <typeparam name="TResponse">The response.</typeparam>
public class ClientStream<TRequest, TResponse>
    where TRequest : class, IMessage<TRequest>, new()
    where TResponse : class, IMessage<TResponse>, new()
{
    /// <summary>For mocks.</summary>
    protected ClientStream()
    {
    }
}
