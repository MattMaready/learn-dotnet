using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace L12.Worker.Tests;

public class DependencyInjectionTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings, Action<IServiceCollection>? extra = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddWorkerServices();
        extra?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static readonly Dictionary<string, string?> ValidSettings = new()
    {
        ["Email:SmtpHost"] = "smtp.test",
        ["Email:From"] = "noreply@test.com",
        ["FolderWatch:Path"] = ".",
    };

    // Exercise 6: every registration resolves. Catches broken registrations in CI.
    [Fact]
    public void AllServices_Resolve()
    {
        using var provider = BuildProvider(ValidSettings);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<CleanupService>().ShouldNotBeNull();
        scope.ServiceProvider.GetRequiredService<ScopedThing>().ShouldNotBeNull();
        provider.GetServices<IHostedService>().ShouldHaveSingleItem();
    }

    // Exercise 2, as a test.
    [Fact]
    public void Lifetimes_BehaveAsDocumented()
    {
        using var provider = BuildProvider(ValidSettings);
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        scope1.ServiceProvider.GetRequiredService<SingletonThing>().Id
            .ShouldBe(scope2.ServiceProvider.GetRequiredService<SingletonThing>().Id);

        scope1.ServiceProvider.GetRequiredService<ScopedThing>().Id
            .ShouldBe(scope1.ServiceProvider.GetRequiredService<ScopedThing>().Id);
        scope1.ServiceProvider.GetRequiredService<ScopedThing>().Id
            .ShouldNotBe(scope2.ServiceProvider.GetRequiredService<ScopedThing>().Id);

        scope1.ServiceProvider.GetRequiredService<TransientThing>().Id
            .ShouldNotBe(scope1.ServiceProvider.GetRequiredService<TransientThing>().Id);
    }

    // Exercise 3: the captive dependency is detected when the provider is built.
    [Fact]
    public void CaptiveDependency_IsRejected()
    {
        var ex = Should.Throw<AggregateException>(() =>
            BuildProvider(ValidSettings, s => s.TryAddSingleton<BrokenCleanupService>()));

        ex.InnerExceptions.ShouldContain(e => e.Message.Contains("Cannot consume scoped service"));
    }

    // Exercise 4: invalid options fail validation.
    [Fact]
    public void MissingEmailFrom_FailsValidation()
    {
        var settings = new Dictionary<string, string?>(ValidSettings) { ["Email:From"] = null };
        using var provider = BuildProvider(settings);

        var ex = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<EmailOptions>>().Value);
        ex.Message.ShouldContain("From");
    }
}

public class WorkerTests
{
    [Fact]
    public void CleanupService_UsesAFreshScope()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddLogging();
        services.AddScoped<CacheStore>();
        services.AddSingleton<CleanupService>();
        using var provider = services.BuildServiceProvider(validateScopes: true);

        provider.GetRequiredService<CleanupService>().Run().ShouldBe(0);
    }

    [Fact]
    public void CountOnce_LogsFileCount_WithStructuredFields()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "a.txt"), "x");
            File.WriteAllText(Path.Combine(dir.FullName, "b.txt"), "x");
            var logger = new FakeLogger<FolderWatchWorker>();
            var options = Substitute.For<IOptionsMonitor<FolderWatchOptions>>();
            var worker = new FolderWatchWorker(options, TimeProvider.System, logger);

            worker.CountOnce(dir.FullName);

            var record = logger.Collector.LatestRecord;
            record.Level.ShouldBe(LogLevel.Information);
            record.StructuredState!.ShouldContain(kv => kv.Key == "FileCount" && kv.Value == "2");
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
