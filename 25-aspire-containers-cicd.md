# Lesson 25: Cloud-Native with Aspire, Containers, and CI/CD

**Goal:** Run a multi-service application locally with one command using Aspire, package services as containers, build a CI/CD pipeline with GitHub Actions, and deploy securely to the cloud.

**Prerequisites:** Lesson 24 (Docker Desktop running)
**Time:** about 5 hours

---

## 1. The problem Aspire solves

By now your system has an API, a worker, SQL Server/PostgreSQL, Redis, RabbitMQ, and an OpenTelemetry backend. Running all that locally means docker-compose files, connection strings in five places, and manual port juggling.

**Aspire** (formerly ".NET Aspire") is an opinionated toolkit for building and running distributed apps:

- **AppHost**: describe your whole system in C#; run everything with F5.
- **Service defaults**: one shared project that configures OpenTelemetry, health checks, service discovery, and resilience for every service.
- **Integrations**: NuGet packages that wire up Redis, PostgreSQL, SQL Server, RabbitMQ, Kafka, Azure services, and more, both as containers in the AppHost and as configured clients in your services.
- **Dashboard**: logs, traces, metrics, and resource status in one UI.
- **Deployment**: publish to Azure Container Apps, Kubernetes, or Docker Compose from the same model.

Install the CLI and templates:

```powershell
# See https://aspire.dev for the current install command for your OS
dotnet new install Aspire.ProjectTemplates
```

In Visual Studio, right-click an existing API project > **Add > Aspire Orchestrator Support** to add an AppHost and ServiceDefaults to an existing solution.

---

## 2. The AppHost

```csharp
// Contoso.AppHost/AppHost.cs
var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql")
    .WithDataVolume()                 // persist data across runs
    .AddDatabase("orders");

var cache = builder.AddRedis("cache");
var messaging = builder.AddRabbitMQ("messaging").WithManagementPlugin();

var inventory = builder.AddProject<Projects.Contoso_Inventory_Api>("inventory-api")
    .WithReference(messaging)
    .WaitFor(messaging);

var ordersApi = builder.AddProject<Projects.Contoso_Orders_Api>("orders-api")
    .WithReference(sql).WaitFor(sql)
    .WithReference(cache)
    .WithReference(messaging).WaitFor(messaging)
    .WithReference(inventory)         // service discovery: http://inventory-api resolves automatically
    .WithExternalHttpEndpoints();

builder.AddProject<Projects.Contoso_Orders_Worker>("orders-worker")
    .WithReference(sql).WaitFor(sql)
    .WithReference(messaging).WaitFor(messaging);

builder.Build().Run();
```

Set the AppHost as the startup project and press **F5**. Aspire starts the containers, injects connection strings as configuration (`ConnectionStrings__orders`, etc.), starts your projects, and opens the **dashboard**.

## 3. Service defaults and integrations

Each service calls the shared defaults:

```csharp
// Contoso.Orders.Api/Program.cs
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();                                   // OTel, health checks, service discovery, resilience

builder.AddSqlServerDbContext<OrdersDbContext>("orders");      // Aspire EF Core integration: health check + retries + telemetry
builder.AddRedisDistributedCache("cache");
builder.AddRabbitMQClient("messaging");

builder.Services.AddHttpClient<InventoryClient>(c => c.BaseAddress = new("https+http://inventory-api"));

var app = builder.Build();
app.MapDefaultEndpoints();                                      // /health and /alive (development by default)
// ...
app.Run();
```

Open the generated `ServiceDefaults/Extensions.cs`; it's ordinary code configuring exactly what you built by hand in Lessons 19 and 21. You own it and can change it.

### Testing with Aspire

`Aspire.Hosting.Testing` starts the whole AppHost in a test so you can run true end-to-end tests across services:

```csharp
[Fact]
public async Task OrdersApi_IsHealthy()
{
    var ct = TestContext.Current.CancellationToken;
    var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Contoso_AppHost>(ct);
    await using var app = await appHost.BuildAsync(ct);
    await app.StartAsync(ct);

    var client = app.CreateHttpClient("orders-api");
    await app.ResourceNotifications.WaitForResourceHealthyAsync("orders-api", ct);

    var response = await client.GetAsync("/health", ct);
    response.StatusCode.ShouldBe(HttpStatusCode.OK);
}
```

---

## 4. Containers

### Built-in container publishing (no Dockerfile needed)

The .NET SDK can build OCI images directly:

```powershell
dotnet publish src/Contoso.Orders.Api -c Release /t:PublishContainer `
  -p ContainerRepository=contoso/orders-api -p ContainerImageTag=1.0.0
```

Configure in the `.csproj`:

```xml
<PropertyGroup>
  <ContainerRepository>contoso/orders-api</ContainerRepository>
  <ContainerFamily>noble-chiseled</ContainerFamily>   <!-- minimal Ubuntu image: no shell, no package manager -->
  <ContainerUser>app</ContainerUser>                   <!-- non-root (the default for .NET 8+ images) -->
</PropertyGroup>
```

### Or a Dockerfile (multi-stage)

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/ src/
RUN dotnet restore src/Contoso.Orders.Api/Contoso.Orders.Api.csproj
RUN dotnet publish src/Contoso.Orders.Api/Contoso.Orders.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS final
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Contoso.Orders.Api.dll"]
```

Visual Studio can generate this: right-click the project > **Add > Docker Support**, and debug inside the container with F5.

### Container best practices

- **Chiseled / distroless** base images: smaller attack surface, fewer CVEs.
- **Non-root user** (default `app` user, port 8080).
- **One process per container**; configuration through environment variables; logs to stdout (OTel).
- **Health checks** wired to the orchestrator's liveness/readiness probes (Lesson 21).
- **Graceful shutdown**: handle SIGTERM (the Generic Host does), and set the orchestrator's termination grace period above your `ShutdownTimeout`.
- **Scan images** for vulnerabilities (Trivy, Grype, Microsoft Defender, GitHub Advanced Security).
- **Never bake secrets into images.**

---

## 5. CI/CD with GitHub Actions

`.github/workflows/ci.yml`:

```yaml
name: ci

on:
  push:
    branches: [main]
  pull_request:

permissions:
  contents: read

jobs:
  build-test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - uses: actions/setup-dotnet@v4
        with:
          global-json-file: global.json

      - name: Restore
        run: dotnet restore --locked-mode

      - name: Check formatting
        run: dotnet format --verify-no-changes --no-restore

      - name: Build
        run: dotnet build --no-restore -c Release

      - name: Test (unit + integration; Testcontainers uses the runner's Docker)
        run: dotnet test --solution Contoso.Orders.slnx --no-build -c Release --report-xunit-trx --results-directory TestResults   # needs the global.json test runner opt-in (Lesson 10)

      - name: Vulnerable packages
        run: dotnet list package --vulnerable --include-transitive 2>&1 | tee vuln.txt; ! grep -q "has the following vulnerable packages" vuln.txt

      - uses: actions/upload-artifact@v4
        if: always()
        with:
          name: test-results
          path: TestResults

  publish-image:
    needs: build-test
    if: github.ref == 'refs/heads/main'
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write
      id-token: write   # for OIDC login to the cloud (no stored secrets)
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          global-json-file: global.json
      - name: Log in to GHCR
        run: echo "${{ secrets.GITHUB_TOKEN }}" | docker login ghcr.io -u ${{ github.actor }} --password-stdin
      - name: Build and push image
        run: >
          dotnet publish src/Contoso.Orders.Api -c Release /t:PublishContainer
          -p ContainerRegistry=ghcr.io
          -p ContainerRepository=${{ github.repository_owner }}/orders-api
          -p ContainerImageTags='"${{ github.sha }};latest"'
```

(Pin action versions to the latest releases when you set this up. Azure DevOps Pipelines works the same way with `DotNetCoreCLI@2` tasks or plain `dotnet` script steps.)

### Deployment pipeline stages

```
PR:     build → format → unit tests → integration tests → vulnerability scan → code review
main:   all of the above → build image → scan image → push to registry
        → deploy to staging (run migrations bundle/script) → smoke tests / E2E
        → manual approval → deploy to production → monitor SLOs → automatic rollback on failure
```

### Database migrations in the pipeline

Generate an **idempotent script** or **migrations bundle** (Lesson 15) as a build artifact. Apply it in a deployment step **before** the new app version receives traffic. Make schema changes **backward compatible** (expand → migrate → contract) so old and new app versions can run side by side during rolling deployments:

1. **Expand**: add the new column (nullable); deploy code that writes both old and new.
2. **Migrate**: backfill data.
3. **Contract**: deploy code that uses only the new column; later drop the old one.

---

## 6. Deploying

Common targets for .NET services:

| Target | Notes |
|---|---|
| **Azure Container Apps** | Serverless containers with scale-to-zero, Dapr, revisions. Aspire deploys here directly (`aspire deploy` or `azd up`). |
| **Azure App Service** | PaaS for web apps; simple; deployment slots for zero-downtime swaps |
| **Kubernetes** (AKS, EKS, GKE) | Maximum control; more operational work. Aspire can generate manifests / Helm charts. |
| **AWS** (ECS/Fargate, Lambda), **Google Cloud Run** | All run .NET containers well |
| Serverless functions (Azure Functions isolated worker, AWS Lambda) | Event-driven pieces |

### Infrastructure as code

Define cloud resources in code, reviewed and versioned like application code: **Bicep**, **Terraform**, **Pulumi** (which you can write in C#), or Aspire's own publishers/`azd`.

### Production configuration and secrets

- Use **managed identities / workload identity** so your app authenticates to the database, Key Vault, storage, and Service Bus **without any password**:
  ```csharp
  builder.Configuration.AddAzureKeyVault(new Uri(vaultUri), new DefaultAzureCredential());
  ```
  and connection strings like `Server=...;Authentication=Active Directory Default;` for Azure SQL.
- **Feature flags** (`Microsoft.FeatureManagement`, Azure App Configuration, LaunchDarkly) to decouple deploying code from releasing features, and to roll out gradually.

---

## 7. Production readiness checklist

- [ ] Health checks (live/ready) wired to the orchestrator
- [ ] OpenTelemetry exporting logs, traces, metrics; dashboards and alerts on SLOs
- [ ] Structured logs with no secrets/PII
- [ ] Secrets in a vault or managed identity; nothing sensitive in config files or images
- [ ] HTTPS, HSTS, authentication by default, authorization on every resource
- [ ] Resilience (timeouts, retries, circuit breakers) on all outgoing calls
- [ ] Rate limiting and request size limits
- [ ] Database migrations automated and backward compatible; backups and restore tested
- [ ] Graceful shutdown tested
- [ ] Load tested to known capacity; autoscaling configured
- [ ] Container images minimal, non-root, and scanned; dependencies scanned
- [ ] CI blocks merges on failing tests, formatting, and vulnerabilities
- [ ] Rollback plan (previous image tag, slot swap, or revision) practiced
- [ ] Runbooks for common incidents

> **Coming from Java/Spring:** Aspire ≈ Spring Boot Docker Compose support + Spring Cloud + Testcontainers dev services, in one model; SDK container publishing ≈ Jib.
>
> **Coming from Node:** Aspire's AppHost ≈ a typed, debuggable docker-compose with built-in observability.

---

## Exercises

> **Worked solutions:** [solutions/25-cloud-native](solutions/25-cloud-native/README.md). Try each exercise yourself before you look.

1. **Aspire-ify:** Add an AppHost and ServiceDefaults to your Order system (API, worker, inventory service, SQL, Redis, RabbitMQ). Remove every hard-coded connection string. Run everything with F5 and explore a cross-service trace in the dashboard.
2. **Aspire test:** Write an end-to-end test with `Aspire.Hosting.Testing` that places an order through the API and waits until the inventory service has reserved stock.
3. **Containers:** Publish the API as a chiseled, non-root container with `dotnet publish /t:PublishContainer`. Run it with Docker and the right environment variables. Scan it with Trivy and compare the CVE count with an image built from `aspnet:10.0` (non-chiseled).
4. **Pipeline:** Push your solution to a GitHub repo. Add the CI workflow; make it fail on a formatting violation and on a failing integration test. Add the image publishing job.
5. **Deploy:** Deploy to Azure Container Apps with `aspire deploy` / `azd up` (free credits are available), or to a local Kubernetes cluster (Docker Desktop's built-in Kubernetes) using Aspire-generated manifests. Configure managed identity for the database if using Azure.
6. **Expand/contract:** Rename a column used in production-like data using the expand/migrate/contract approach across three deployments without downtime.

## Check yourself

1. What are the AppHost and ServiceDefaults projects for?
2. How does a service get a connection string for a resource declared in the AppHost?
3. Why use chiseled, non-root container images?
4. What stages should a CI pipeline run on every pull request?
5. Explain expand → migrate → contract and why rolling deployments require it.

## Further reading

- Aspire: https://aspire.dev/
- Containerize a .NET app with `dotnet publish`: https://learn.microsoft.com/dotnet/core/containers/sdk-publish
- .NET container images: https://learn.microsoft.com/dotnet/core/docker/container-images
- GitHub Actions for .NET: https://learn.microsoft.com/dotnet/devops/github-actions-overview
- Azure Container Apps: https://learn.microsoft.com/azure/container-apps/
