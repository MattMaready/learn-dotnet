using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Contoso.Ordering.Application;
using Contoso.Ordering.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Contoso.Ordering.IntegrationTests;

[Collection(nameof(SqliteCollection))]
public sealed class SmokeAndContractTests(SqliteOrderingApiFactory factory)
{
    // Exercise 3: resolve every important service from the real container, to catch
    // registration mistakes before they become runtime 500s.
    [Fact]
    public void AllHandlersAndPorts_Resolve()
    {
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<PlaceOrderHandler>().ShouldNotBeNull();
        sp.GetRequiredService<CancelOrderHandler>().ShouldNotBeNull();
        sp.GetRequiredService<GetOrderHandler>().ShouldNotBeNull();
        sp.GetRequiredService<IOrderRepository>().ShouldNotBeNull();
        sp.GetRequiredService<IOrderHistoryQuery>().ShouldNotBeNull();
    }

    // Exercise 5: snapshot the OpenAPI document. Any change to the API's public contract fails this
    // test and writes openapi.received.json next to openapi.approved.json. Review the diff; if the
    // change is intended, copy received over approved and commit it. (This is what the Verify
    // library automates; see the README for why it isn't used here.)
    [Fact]
    public async Task OpenApi_Document_HasNotChanged()
    {
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        var actual = Normalize(json);

        var folder = Path.Combine(ThisFolder(), "Snapshots");
        var approvedPath = Path.Combine(folder, "openapi.approved.json");
        var receivedPath = Path.Combine(folder, "openapi.received.json");

        var approved = File.Exists(approvedPath) ? await File.ReadAllTextAsync(approvedPath, TestContext.Current.CancellationToken) : null;
        if (approved == actual)
        {
            File.Delete(receivedPath);
            return;
        }

        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(receivedPath, actual, TestContext.Current.CancellationToken);
        Assert.Fail(approved is null
            ? $"No approved snapshot yet. Review {receivedPath} and rename it to openapi.approved.json."
            : $"The OpenAPI document changed. Compare {receivedPath} with {approvedPath}.");
    }

    // Stable formatting, so the snapshot only changes when the API does.
    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n";

    private static string ThisFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
