using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace L21.Observability;

public static class OrdersTelemetry
{
    public const string SourceName = "Contoso.Orders";
    public const string MeterName = "Contoso.Orders";

    // Exercise 1: our own spans. StartActivity returns null when nobody is listening,
    // which is why callers use "activity?.".
    public static readonly ActivitySource Source = new(SourceName);
}

// Exercise 3: business metrics. Created through IMeterFactory so they're DI-friendly and testable.
public sealed class OrderMetrics
{
    private readonly Counter<long> _ordersPlaced;
    private readonly Counter<long> _ordersFailed;
    private readonly Histogram<double> _orderValue;
    private readonly UpDownCounter<int> _inProgress;

    public OrderMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(OrdersTelemetry.MeterName);
        _ordersPlaced = meter.CreateCounter<long>("contoso.orders.placed", unit: "{order}", description: "Orders placed");
        _ordersFailed = meter.CreateCounter<long>("contoso.orders.failed", unit: "{order}", description: "Orders that failed");
        _orderValue = meter.CreateHistogram<double>("contoso.orders.value", unit: "USD", description: "Order value");
        _inProgress = meter.CreateUpDownCounter<int>("contoso.orders.in_progress", unit: "{order}");
    }

    // Tags are LOW-cardinality values only (a handful of channels), never IDs.
    public void Placed(string channel, decimal total)
    {
        var tags = new TagList { { "channel", channel } };
        _ordersPlaced.Add(1, tags);
        _orderValue.Record((double)total, tags);
    }

    public void Failed(string channel, string reason) =>
        _ordersFailed.Add(1, new TagList { { "channel", channel }, { "reason", reason } });

    public IDisposable TrackInProgress()
    {
        _inProgress.Add(1);
        return new Decrement(_inProgress);
    }

    private sealed class Decrement(UpDownCounter<int> counter) : IDisposable
    {
        public void Dispose() => counter.Add(-1);
    }
}
