# Lesson 18 solutions

Run with `dotnet run --project L18.Portal` (or F5) and open http://localhost:5194. It creates and seeds a SQLite database with 500 orders.

| Exercise | Where |
|---|---|
| 1. Paged, sortable QuickGrid with `IDbContextFactory` | [Orders.razor](L18.Portal/Components/Pages/Orders.razor) uses an `ItemsProvider`, so paging and sorting run in the database; data access is in [OrderService.cs](L18.Portal/Data/OrderService.cs) |
| 2. New-order form with dynamic lines, validation and a running total | [NewOrder.razor](L18.Portal/Components/Pages/NewOrder.razor) |
| 3. Reusable `<ConfirmDialog>` | [ConfirmDialog.razor](L18.Portal/Components/Shared/ConfirmDialog.razor), used before cancelling an order |
| 4. Cancel button only for `OrderAdmin`, and the same rule enforced in the service | `<AuthorizeView>` in Orders.razor; `OrderService.CancelAsync` checks the role itself. A test proves a viewer can't cancel even by calling the service directly. |
| 5. Switch a page to WebAssembly | See below |

## About the sign-in

Real sign-in (OIDC or Identity, Lesson 17) needs an identity provider. To keep this runnable, [DemoAuthenticationStateProvider.cs](L18.Portal/Auth/DemoAuthenticationStateProvider.cs) lets you switch between **Viewer** and **Admin** with the buttons in the menu. The choice lives in the current Blazor circuit, so a full page reload resets you to Viewer. Delete it once you add real authentication.

## Exercise 5: what changes with Interactive WebAssembly?

Code running in the browser can't reach your database, and anything in it can be read and modified by the user. To move the Orders page to WebAssembly:

1. Create the app with `--interactivity Auto` or `WebAssembly`, which adds a `.Client` project for components that run in the browser.
2. Move `Orders.razor` into the `.Client` project and change it to `@rendermode InteractiveWebAssembly`.
3. Replace `OrderService` (which uses EF Core directly) with an `HttpClient` that calls API endpoints on the server, for example `GET /api/orders?skip=&take=&sort=` and `POST /api/orders/{id}/cancel`.
4. Put authorization on those API endpoints. The `<AuthorizeView>` in the browser is just UI; the API is the security boundary.

## Tests

[PortalTests.cs](L18.Portal.Tests/PortalTests.cs) covers the service (database sorting by total, filtering, the cancel rules) and checks that each page renders on the server. Clicking through the UI (the grid, role switch, dialog and form) was also checked by hand in a browser.
