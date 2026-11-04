# .NET for Experienced Programmers: From First Project to Enterprise Applications

This course is for people who already program in another language (Java, Python, JavaScript/TypeScript, Go, C++, and so on) and want to become highly productive with **modern C#, .NET, and ASP.NET Core** using **Visual Studio**.

The lessons build on each other. Each one assumes you finished the ones before it. By the end you will have built a production-style enterprise application with a web API, a database, authentication, tests, observability, containers, and a CI/CD pipeline.

## What version this course targets

| Component | Version used | Notes |
|---|---|---|
| .NET | **.NET 10** (LTS, Nov 2025, supported to Nov 2028) | .NET 11 is the next release (STS). Everything here carries forward. |
| C# | **C# 14** | Ships with .NET 10. |
| ASP.NET Core | **10.0** | |
| EF Core | **10.0** | |
| IDE | **Visual Studio 2026** (Community is free) | VS Code + C# Dev Kit or JetBrains Rider also work. |
| Aspire | **Aspire 13** | Cloud-native app orchestration (formerly ".NET Aspire"). |

> **About names.** ".NET Core" was renamed to just ".NET" starting with .NET 5 (2020). When people say ".NET Core" today they mean modern, cross-platform .NET. The old Windows-only **.NET Framework** (4.x) is a different product; this course does not use it. ASP.NET Core kept the "Core" in its name.

## How to use these lessons

Worked, tested solutions for every exercise are in [solutions/](solutions/README.md).

1. Read the lesson top to bottom. Type the code yourself in Visual Studio instead of copying and pasting; it builds muscle memory.
2. Do the **Exercises** at the end of each lesson. Put your work in a `work/` folder next to these files (for example `work/03-types/`).
3. Answer the **Check yourself** questions without looking. If you can't, re-read that section.
4. Each lesson has a **Coming from other languages** box that maps new ideas onto ones you already know.

Time estimates assume an experienced developer: about 2 to 5 hours per lesson including exercises.

## The curriculum

### Part 1: The C# language and the .NET runtime

| # | Lesson | You will learn |
|---|---|---|
| 01 | [Setup, tooling, and your first programs](01-setup-and-tooling.md) | SDK, Visual Studio 2026, `dotnet` CLI, solutions and projects, debugging, file-based apps |
| 02 | [C# fundamentals](02-csharp-fundamentals.md) | Types, variables, control flow, methods, strings, value vs reference semantics |
| 03 | [Classes, structs, records, and interfaces](03-types-and-oop.md) | OOP in C#, properties, constructors, records, structs, interfaces, inheritance |
| 04 | [Generics, collections, and LINQ](04-generics-collections-linq.md) | `List<T>`, `Dictionary<K,V>`, generic constraints, LINQ query and method syntax |
| 05 | [Modern C#: nullability, pattern matching, and C# 12 to 14](05-modern-csharp.md) | Nullable reference types, patterns, primary constructors, collection expressions, extension members, `field` |
| 06 | [Delegates, events, lambdas, and functional style](06-delegates-lambdas-functional.md) | `Func`/`Action`, events, closures, immutability, the Result pattern |
| 07 | [Exceptions and resource management](07-exceptions-and-resources.md) | Exception design, `using`, `IDisposable`, `IAsyncDisposable`, guard clauses |
| 08 | [Async, await, and concurrency](08-async-and-concurrency.md) | `Task`, `async`/`await`, cancellation, `Parallel`, channels, thread safety |
| 09 | [Under the hood: the runtime, memory, and Span](09-runtime-memory-span.md) | CLR, JIT, GC, stack vs heap, `Span<T>`, `Memory<T>`, pooling, Native AOT |

### Part 2: Building real software

| # | Lesson | You will learn |
|---|---|---|
| 10 | [Projects, solutions, NuGet, and MSBuild](10-projects-nuget-msbuild.md) | `.csproj`, `.slnx`, central package management, `Directory.Build.props`, analyzers |
| 11 | [Unit testing](11-unit-testing.md) | xUnit, assertions, test doubles with NSubstitute, test design, code coverage |
| 12 | [The Generic Host: DI, configuration, logging, and options](12-host-di-config-logging.md) | Dependency injection lifetimes, `IConfiguration`, Options pattern, `ILogger`, secrets |

### Part 3: Web applications and data

| # | Lesson | You will learn |
|---|---|---|
| 13 | [ASP.NET Core fundamentals and Minimal APIs](13-aspnetcore-minimal-apis.md) | Request pipeline, middleware, routing, endpoints, `TypedResults`, route groups |
| 14 | [Web APIs in depth: controllers, validation, OpenAPI, errors](14-web-apis-in-depth.md) | Controllers vs Minimal APIs, model binding, validation, ProblemDetails, OpenAPI, versioning |
| 15 | [Entity Framework Core fundamentals](15-efcore-fundamentals.md) | DbContext, entities, migrations, querying, tracking, relationships |
| 16 | [Entity Framework Core advanced](16-efcore-advanced.md) | Performance, concurrency, transactions, interceptors, query filters, raw SQL, Dapper |
| 17 | [Authentication and authorization](17-auth.md) | Cookies, JWT bearer, OpenID Connect, Identity, policies, resource-based authorization |
| 18 | [Blazor and web UI](18-blazor-and-ui.md) | Razor components, render modes, forms, state, when to choose Blazor vs a JS SPA |

### Part 4: Enterprise engineering

| # | Lesson | You will learn |
|---|---|---|
| 19 | [HTTP clients, resilience, and caching](19-http-resilience-caching.md) | `IHttpClientFactory`, typed clients, Polly via `Microsoft.Extensions.Resilience`, `HybridCache`, Redis |
| 20 | [Background work and messaging](20-background-work-messaging.md) | `BackgroundService`, queues, outbox pattern, message brokers, idempotency |
| 21 | [Observability: logging, tracing, metrics, health](21-observability.md) | Structured logging, OpenTelemetry, `ActivitySource`, `Meter`, health checks |
| 22 | [Application architecture](22-architecture.md) | Layered vs Clean vs Vertical Slice, DDD building blocks, CQRS, modular monoliths |
| 23 | [Integration and end-to-end testing](23-integration-testing.md) | `WebApplicationFactory`, Testcontainers, test data, contract tests, architecture tests |
| 24 | [Performance and scalability](24-performance.md) | BenchmarkDotNet, profiling in Visual Studio, allocations, rate limiting, output caching, AOT |
| 25 | [Cloud-native with Aspire, containers, and CI/CD](25-aspire-containers-cicd.md) | Aspire AppHost, `dotnet publish` containers, GitHub Actions, deployment, security hardening |

### Part 5: Capstone

| # | Lesson | You will build |
|---|---|---|
| 26 | [Capstone: an enterprise order management system](26-capstone.md) | A modular, tested, observable, containerized system that uses everything above |

## Prerequisites

- Comfortable programming in at least one language (variables, functions, classes, HTTP, SQL basics).
- Windows 10/11 for Visual Studio. (macOS/Linux users: use VS Code with C# Dev Kit or Rider; every CLI command works the same.)
- Docker Desktop (needed from Lesson 23 onward).
- About 20 GB of free disk space.

## Reference links you'll use constantly

- C# docs: https://learn.microsoft.com/dotnet/csharp/
- .NET API browser: https://learn.microsoft.com/dotnet/api/
- ASP.NET Core docs: https://learn.microsoft.com/aspnet/core/
- EF Core docs: https://learn.microsoft.com/ef/core/
- What's new in .NET 10: https://learn.microsoft.com/dotnet/core/whats-new/dotnet-10/overview
- What's new in C# 14: https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-14
- Source code of .NET itself (great for learning): https://source.dot.net/
