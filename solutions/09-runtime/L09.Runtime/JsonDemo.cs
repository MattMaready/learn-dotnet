using System.Text.Json;
using System.Text.Json.Serialization;

namespace L09.Runtime;

// Exercise 5: source-generated System.Text.Json.
// The generator writes serialization code at compile time, so there's no reflection at runtime
// (faster startup, and it works with trimming and Native AOT).
// To see the generated code in Visual Studio: Solution Explorer > Dependencies > Analyzers >
// System.Text.Json.SourceGeneration > ... > AppJsonContext.*.g.cs
public sealed record Product(string Sku, string Name, decimal Price, string[] Tags);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(List<Product>))]
public sealed partial class AppJsonContext : JsonSerializerContext;

public static class JsonDemo
{
    public static string Serialize(List<Product> products) =>
        JsonSerializer.Serialize(products, AppJsonContext.Default.ListProduct);

    public static List<Product> Deserialize(string json) =>
        JsonSerializer.Deserialize(json, AppJsonContext.Default.ListProduct) ?? [];
}
