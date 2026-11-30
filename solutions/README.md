# Worked solutions

Working, tested code for the exercises in every lesson. One folder per lesson, each with a README that maps exercises to files.

```powershell
dotnet tool restore                         # dotnet-ef, used in Lesson 15
dotnet build Solutions.slnx                 # 60 projects, 0 warnings
dotnet test --solution Solutions.slnx       # 238 tests
```

- Everything runs without Docker: databases are SQLite and the message broker is in-memory.
- With Docker Desktop running, the PostgreSQL integration tests (Lesson 23) and the Aspire end-to-end test (Lesson 25) also run. Without it, those 11 tests skip with a message.
- The projects target .NET 10. `global.json` asks for SDK 10.0.100 but rolls forward to newer SDKs (`"rollForward": "latestMajor"`), so a machine with only the .NET 11 SDK (plus the .NET 10 runtime) still builds and runs them.
- Shared build settings live in `global.json`, `Directory.Build.props`, `Directory.Packages.props` and `.editorconfig` (see Lesson 10).

Try each exercise yourself first, then compare.
