# Lesson 25 solutions

| Exercise | Where |
|---|---|
| 1. Aspire AppHost + ServiceDefaults for the order system | [Contoso.AppHost/AppHost.cs](Contoso.AppHost/AppHost.cs) runs PostgreSQL, the Lesson 22 Ordering API (via [Contoso.Ordering.Host](Contoso.Ordering.Host/OrderingHost.cs)) and the Lesson 19 inventory service. [Contoso.ServiceDefaults](Contoso.ServiceDefaults/Extensions.cs) adds OpenTelemetry, health checks, service discovery and resilience. |
| 2. End-to-end test with `Aspire.Hosting.Testing` | [EndToEndTests.cs](Contoso.AppHost.Tests/EndToEndTests.cs) |
| 3. Chiseled, non-root container | SDK-built: the `Container*` properties in [Contoso.Ordering.Host.csproj](Contoso.Ordering.Host/Contoso.Ordering.Host.csproj). Dockerfile-built: [Dockerfile](Dockerfile). |
| 4. CI pipeline | [ci/github-actions-ci.yml](ci/github-actions-ci.yml) |
| 5. Deploy | See below |
| 6. Expand / migrate / contract | See below |

**Everything here except the container image build needs Docker Desktop running.** Without Docker, the end-to-end test skips with a message saying so.

## Exercise 1: run it

Set **Contoso.AppHost** as the startup project and press F5, or:

```powershell
dotnet run --project Contoso.AppHost
```

The dashboard opens (its URL and login token are printed in the console). You'll see `postgres`, `pgadmin`, `inventory-api` and `ordering-api`, with their logs, traces and metrics. No connection string is written anywhere: Aspire passes it to the ordering API as `ConnectionStrings__ordering`.

Why a separate host project? The Lesson 22 API shouldn't depend on Lesson 25 code. So Lesson 22 exposes its setup as `AddOrderingApi()` / `UseOrderingApiAsync()`, and [OrderingHost.cs](Contoso.Ordering.Host/OrderingHost.cs) calls those plus `AddServiceDefaults()`. In your own project you'd just add the two ServiceDefaults lines to the API's `Program.cs`.

## Exercise 3: build the image

Without a Dockerfile (works even without Docker, writing to a file):

```powershell
dotnet publish Contoso.Ordering.Host -c Release -t:PublishContainer -p ContainerArchiveOutputPath=ordering-api.tar.gz
```

With Docker running, leave off `ContainerArchiveOutputPath` to load it straight into Docker, then:

```powershell
docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Development contoso/ordering-api:latest
```

With the Dockerfile (run from the `solutions` folder, since the host references Lessons 10 and 22):

```powershell
docker build -f 25-cloud-native/Dockerfile -t contoso/ordering-api:dev .
```

Scan both images and compare:

```powershell
trivy image contoso/ordering-api:latest
```

## Exercise 5: deploy

The quickest route is the Azure Developer CLI, which understands the AppHost:

```powershell
winget install Microsoft.Azd
azd init      # in the 25-cloud-native folder; choose "Use code in the current directory"
azd up        # provisions Azure Container Apps + PostgreSQL and deploys
```

For Kubernetes, the Aspire CLI can generate manifests from the same AppHost (`aspire publish`); see https://aspire.dev for the current publisher options.

## Exercise 6: expand / migrate / contract

To rename `Orders.CancellationReason` to `Orders.CancelReason` with zero downtime:

1. **Expand** (deploy 1): add a nullable `CancelReason` column. The code writes **both** columns and reads `CancelReason ?? CancellationReason`.
2. **Migrate** (between deploys): `UPDATE "Orders" SET "CancelReason" = "CancellationReason" WHERE "CancelReason" IS NULL;`
3. **Contract** (deploy 2): the code reads and writes only `CancelReason`. Deploy 3 drops the old column, once no running version uses it.

At every step, the old and new versions of the app can run side by side during a rolling deployment.
