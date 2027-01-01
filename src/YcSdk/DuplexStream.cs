using Google.Protobuf;

namespace YcSdk;

/// <summary>A call that sends and receives streams of messages.</summary>
/// <typeparam name="TRequest">A message to send.</typeparam>
/// <typeparam name="TResponse">A message to receive.</typeparam>
public class DuplexStream<TRequest, TResponse>
    where TRequest : class, IMessage<TRequest>, new()
    where TResponse : class, IMessage<TResponse>, new()
{
    /// <summary>For mocks.</summary>
    protected DuplexStream()
    {
    }
}
