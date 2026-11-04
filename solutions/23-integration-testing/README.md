# Lesson 23 solutions

These integration tests run against the **Lesson 22 Ordering API**. They boot the real app with `WebApplicationFactory`, replace only authentication (with [TestAuthHandler](Contoso.Ordering.IntegrationTests/Infrastructure/TestAuthHandler.cs)), and go through real HTTP, validation, EF Core and SQL.

```powershell
dotnet test --project Contoso.Ordering.IntegrationTests
```

## One suite, two databases

[OrderingApiContract.cs](Contoso.Ordering.IntegrationTests/OrderingApiContract.cs) holds the tests once. Two small classes at the bottom run them against each provider ([Factories.cs](Contoso.Ordering.IntegrationTests/Infrastructure/Factories.cs)):

| Run | Database | Isolation between tests | Needs Docker? |
|---|---|---|---|
| `SqliteOrderingApiTests` | SQLite file | Each test uses a fresh customer ID | No |
| `PostgresOrderingApiTests` | PostgreSQL 17 in a Testcontainer | Respawn wipes the data before each test | **Yes**: the tests skip with a clear reason if Docker isn't running |

Running the same tests on both is what caught the provider differences in the hand-written Dapper SQL while building Lesson 22.

## Exercises

| Exercise | Where |
|---|---|
| 1. Integration tests for every endpoint: success, validation, not found, forbidden/IDOR, conflict | [OrderingApiContract.cs](Contoso.Ordering.IntegrationTests/OrderingApiContract.cs) |
| 2. Swap a dependency | Authentication is swapped in `OrderingApiFactory.ConfigureWebHost`. Swap any other service the same way: `services.RemoveAll<IPaymentGateway>(); services.AddSingleton<IPaymentGateway, FakePaymentGateway>();` inside `ConfigureTestServices`. |
| 3. DI smoke test | `AllHandlersAndPorts_Resolve` in [SmokeAndContractTests.cs](Contoso.Ordering.IntegrationTests/SmokeAndContractTests.cs) |
| 4. Messaging test | The outbox side is `PlaceOrder_WritesOrderPlacedToTheOutbox`. The consumer side (stock reserved exactly once, even when delivered twice) is tested in Lesson 20. |
| 5. OpenAPI snapshot | `OpenApi_Document_HasNotChanged`, with the approved file in [Snapshots/](Contoso.Ordering.IntegrationTests/Snapshots) |
| 6. CI timing | See below |

### About the snapshot test and Verify

The lesson suggests the **Verify** library. Its recent versions fail the build until you add a licensing/sponsorship property to your project, which is a decision for you or your organization, not something these samples should declare on your behalf. So the snapshot test here is about 20 lines of hand-written code doing the same thing: compare to an approved file, and on a mismatch write a `.received` file and fail. To use Verify instead, add the property it asks for and replace the method body with `await VerifyJson(json);`.

To accept an intended API change: run the tests, review `openapi.received.json`, then rename it over `openapi.approved.json`.

### Exercise 6: timing

On a laptop, the SQLite run of this suite takes about 2 seconds. With Docker running, the PostgreSQL run adds roughly 3-5 seconds for the container to start, once per run (the collection fixture shares it across all test classes). Respawn's reset between tests takes milliseconds. Starting one container per **test** instead would add minutes.

## End-to-end tests with Playwright

The UI journey tests from section 6 of the lesson need a UI to drive. To try them against the Lesson 18 portal:

```powershell
dotnet new xunit -n Portal.E2E
cd Portal.E2E
dotnet add package Microsoft.Playwright.Xunit
dotnet build
pwsh bin/Debug/net10.0/playwright.ps1 install
```

Start the portal (`dotnet run --project ../18-blazor/L18.Portal`) and write tests that open `http://localhost:5194/orders/new`, fill the form, and expect the new order in the grid.
