using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Contoso.AppHost.Tests;

// Exercise 2: start the WHOLE system (PostgreSQL container + both services) exactly as the
// AppHost describes it, then test across it. Needs Docker; skips with a clear message otherwise.
public class EndToEndTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static bool DockerIsRunning()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("docker", "info --format {{.ServerVersion}}")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            return p.WaitForExit(10_000) && p.ExitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;   // docker CLI not installed
        }
    }

    [Fact]
    public async Task PlaceOrder_ThroughTheRunningSystem()
    {
        Assert.SkipUnless(DockerIsRunning(), "Docker is not running; start Docker Desktop to run the Aspire end-to-end test.");

        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Contoso_AppHost>(Ct);
        await using var app = await appHost.BuildAsync(Ct);
        await app.StartAsync(Ct);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));   // first run pulls the postgres image
        await app.ResourceNotifications.WaitForResourceHealthyAsync("ordering-api", timeout.Token);

        var client = app.CreateHttpClient("ordering-api");
        (await client.GetAsync("/alive", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var token = await client.GetStringAsync("/dev/token", Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var placed = await client.PostAsJsonAsync("/orders",
            new { lines = new[] { new { sku = "TENT-1", quantity = 1, unitPrice = 199m, currency = "USD" } } }, Ct);
        placed.StatusCode.ShouldBe(HttpStatusCode.Created);

        // The Dapper read model, on PostgreSQL this time.
        (await client.GetStringAsync("/orders/history", Ct)).ShouldContain("USD");
    }
}
