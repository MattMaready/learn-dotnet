using System.Diagnostics;
using Microsoft.Extensions.Compliance.Classification;
using Microsoft.Extensions.Compliance.Redaction;

namespace L21.Observability;

public sealed record PlaceOrderRequest(string CustomerEmail, string Channel, decimal Total);

public sealed class PlaceOrderHandler(OrderMetrics metrics, ILogger<PlaceOrderHandler> logger)
{
    public async Task<Guid> HandleAsync(PlaceOrderRequest request, CancellationToken ct)
    {
        using var inProgress = metrics.TrackInProgress();
        using var activity = OrdersTelemetry.Source.StartActivity("PlaceOrder");
        activity?.SetTag("order.channel", request.Channel);
        activity?.SetTag("order.total", (double)request.Total);

        try
        {
            if (request.Total <= 0) throw new ArgumentOutOfRangeException(nameof(request), "Total must be positive");

            await Task.Delay(Random.Shared.Next(5, 30), ct);   // pretend to do work
            var orderId = Guid.CreateVersion7();
            activity?.SetTag("order.id", orderId.ToString());   // IDs are fine on spans (not on metrics)

            metrics.Placed(request.Channel, request.Total);
            // Exercise 5: the email is classified as personal data, so it's redacted in the log output.
            Log.OrderPlaced(logger, orderId, request.CustomerEmail, request.Total);
            return orderId;
        }
        catch (Exception ex)
        {
            metrics.Failed(request.Channel, ex.GetType().Name);
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            throw;
        }
    }
}

// Exercise 5: a data classification taxonomy and redacted logging.
public static class DataTaxonomy
{
    public static DataClassification PersonalData { get; } = new("Contoso", nameof(PersonalData));
}

[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.Field)]
public sealed class PersonalDataAttribute() : DataClassificationAttribute(DataTaxonomy.PersonalData);

// Replaces personal data with a fixed mask. (HMAC redactors let you correlate values without revealing them.)
public sealed class MaskRedactor : Redactor
{
    private const string Mask = "[REDACTED]";
    public override int GetRedactedLength(ReadOnlySpan<char> input) => Mask.Length;
    public override int Redact(ReadOnlySpan<char> source, Span<char> destination)
    {
        Mask.AsSpan().CopyTo(destination);
        return Mask.Length;
    }
}

internal static partial class Log
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} placed by {CustomerEmail} for {Total}")]
    public static partial void OrderPlaced(ILogger logger, Guid orderId, [PersonalData] string customerEmail, decimal total);
}
