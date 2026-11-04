using Microsoft.Extensions.DependencyInjection.Extensions;
using L12.Worker;

// dotnet run                 -> runs the folder-watch worker (exercise 1)
// dotnet run -- lifetimes    -> prints the lifetimes experiment (exercise 2)
// dotnet run -- captive      -> shows the captive dependency error (exercise 3)
var mode = args.FirstOrDefault();

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWorkerServices();

// Catch lifetime mistakes and missing registrations at startup in every environment.
builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
{
    ValidateScopes = true,
    ValidateOnBuild = true,
}));

if (mode == "captive")
{
    builder.Services.TryAddSingleton<BrokenCleanupService>();
    try
    {
        builder.Build();
    }
    catch (AggregateException ex)
    {
        Console.WriteLine("Startup failed as expected:");
        foreach (var inner in ex.InnerExceptions) Console.WriteLine($"  {inner.Message}");
    }
    return;
}

var host = builder.Build();

if (mode == "lifetimes")
{
    LifetimesDemo.Run(host.Services);
    return;
}

host.Run();
