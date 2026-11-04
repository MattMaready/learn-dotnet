using System.Collections.Concurrent;
using System.Text.Json;

namespace L20.Messaging.Messaging;

// A message on the wire: an ID (for idempotency), a type name, and a JSON payload.
public sealed record Envelope(Guid MessageId, string Type, string Payload)
{
    public static Envelope For<T>(T message, Guid? id = null) where T : notnull =>
        new(id ?? Guid.CreateVersion7(), typeof(T).Name, JsonSerializer.Serialize(message));

    public T Read<T>() => JsonSerializer.Deserialize<T>(Payload)!;
}

public interface IMessageBus
{
    Task PublishAsync(Envelope envelope, CancellationToken ct);
}

// Stands in for RabbitMQ / Azure Service Bus / Kafka so the solution runs without Docker.
// Like a real broker, it delivers each message to every subscriber of its type, and it gives
// AT-LEAST-ONCE delivery: publishing the same envelope twice delivers it twice.
public sealed class InMemoryMessageBus : IMessageBus
{
    private readonly ConcurrentDictionary<string, List<Func<Envelope, CancellationToken, Task>>> _subscribers = new();
    private readonly ConcurrentQueue<Envelope> _published = new();

    public IReadOnlyCollection<Envelope> Published => _published;

    // Lets tests make the "broker" fail, to simulate an outage.
    public Func<Envelope, bool>? FailWhen { get; set; }

    public void Subscribe(string type, Func<Envelope, CancellationToken, Task> handler) =>
        _subscribers.GetOrAdd(type, _ => []).Add(handler);

    public async Task PublishAsync(Envelope envelope, CancellationToken ct)
    {
        if (FailWhen?.Invoke(envelope) == true) throw new IOException("Broker unavailable");
        _published.Enqueue(envelope);
        if (_subscribers.TryGetValue(envelope.Type, out var handlers))
        {
            foreach (var handler in handlers.ToArray()) await handler(envelope, ct);
        }
    }
}

// The messages in this lesson.
public sealed record OrderPlaced(Guid OrderId, string Sku, int Quantity, decimal Total);
public sealed record StockReserved(Guid OrderId);
public sealed record StockReservationFailed(Guid OrderId, string Reason);
public sealed record PaymentSucceeded(Guid OrderId);
public sealed record PaymentFailed(Guid OrderId, string Reason);
public sealed record ReleaseStock(Guid OrderId);
public sealed record OrderConfirmed(Guid OrderId);
