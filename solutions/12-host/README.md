# Lesson 12 solutions

| Exercise | Where | Try it |
|---|---|---|
| 1. Folder-watch worker with `IOptionsMonitor` | [FolderWatchWorker.cs](L12.Worker/FolderWatchWorker.cs) | `dotnet run --project L12.Worker`, then edit `FolderWatch:Path` in `bin/Debug/net10.0/appsettings.json` while it runs |
| 2. Lifetimes experiment | [Lifetimes.cs](L12.Worker/Lifetimes.cs) | `dotnet run --project L12.Worker -- lifetimes` |
| 3. Captive dependency and fix | [CaptiveDependency.cs](L12.Worker/CaptiveDependency.cs) | `dotnet run --project L12.Worker -- captive` |
| 4. Options validation | [Options.cs](L12.Worker/Options.cs) and [ServiceCollectionExtensions.cs](L12.Worker/ServiceCollectionExtensions.cs) | Remove `Email:From` from `appsettings.json`, then set it with `$env:Email__From="a@b.com"` or `dotnet user-secrets set Email:From a@b.com` |
| 5. `[LoggerMessage]` logging | [Log.cs](L12.Worker/Log.cs) | |
| 6. DI test | `AllServices_Resolve` in [HostTests.cs](L12.Worker.Tests/HostTests.cs) | |

The tests also cover lifetimes, the captive-dependency error, options validation, and structured log fields (using `FakeLogger`).
