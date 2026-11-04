using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;

// CreateSlimBuilder: a smaller default set of features, which keeps the AOT binary small.
var builder = WebApplication.CreateSlimBuilder(args);

// AOT has no runtime reflection, so JSON (de)serialization uses the source-generated context below.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, PricingJsonContext.Default));

var app = builder.Build();

var basePrices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
{
    ["TENT-1"] = 199m,
    ["STOVE-1"] = 49m,
    ["JACKET-1"] = 129m,
};

app.MapGet("/prices/{sku}", Results<Ok<PriceQuote>, NotFound> (string sku, int? quantity) =>
{
    if (!basePrices.TryGetValue(sku, out var unit)) return TypedResults.NotFound();
    var qty = Math.Max(quantity ?? 1, 1);
    var discount = qty >= 10 ? 0.10m : qty >= 5 ? 0.05m : 0m;   // volume discount
    return TypedResults.Ok(new PriceQuote(sku, qty, unit, discount, Math.Round(unit * qty * (1 - discount), 2)));
});

app.MapGet("/health", () => "ok");

app.Run();

public sealed record PriceQuote(string Sku, int Quantity, decimal UnitPrice, decimal Discount, decimal Total);

[JsonSerializable(typeof(PriceQuote))]
internal sealed partial class PricingJsonContext : JsonSerializerContext;
