namespace L12.Worker;

// All registrations in one place, so tests can call exactly what Program.cs calls.
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWorkerServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddOptions<FolderWatchOptions>()
            .BindConfiguration(FolderWatchOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();   // fail at startup, not on first use

        services.AddSingleton<SingletonThing>();
        services.AddScoped<ScopedThing>();
        services.AddTransient<TransientThing>();

        services.AddScoped<CacheStore>();
        services.AddSingleton<CleanupService>();

        services.AddHostedService<FolderWatchWorker>();
        return services;
    }
}
