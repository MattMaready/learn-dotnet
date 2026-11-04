# Lesson 18: Blazor and Web UI

**Goal:** Build interactive web UIs in C# with Blazor, understand its render modes, and know when to choose Blazor, Razor Pages, or a JavaScript SPA for an enterprise application.

**Prerequisites:** Lesson 17
**Time:** about 4 hours

> This lesson is about UI. If your role is purely backend, skim sections 1–2 and 7 and move on; nothing later depends on Blazor specifically.

---

## 1. .NET web UI options

| Option | What it is | Good for |
|---|---|---|
| **Blazor** | Component-based UI written in C# and Razor. Runs on the server, in the browser via WebAssembly, or both. | Line-of-business apps, internal tools, dashboards, teams that are mostly C# |
| **Razor Pages** | Page-focused server-rendered HTML | Simple sites, forms, content pages |
| **MVC** (controllers + views) | Classic server-rendered pattern | Existing apps |
| **JS SPA** (React, Angular, Vue) + ASP.NET Core API | Separate front end | Teams with strong front-end skills, very rich client UX, public consumer apps |
| **.NET MAUI / MAUI Blazor Hybrid** | Native desktop/mobile apps (optionally with Blazor UI) | Cross-platform client apps |

---

## 2. Blazor Web App and render modes

Create: Visual Studio **New Project > Blazor Web App**, or `dotnet new blazor -n Contoso.Portal --interactivity Auto`.

A component can render in one of these modes:

| Render mode | How it works | Trade-offs |
|---|---|---|
| **Static SSR** (default) | HTML rendered on the server per request; no interactivity beyond forms and links | Fastest, SEO-friendly, no persistent connection |
| **Interactive Server** | Runs on the server; UI updates over a SignalR (WebSocket) connection | Full .NET on server, tiny download; needs a connection per user, latency-sensitive |
| **Interactive WebAssembly** | .NET runtime + your code downloaded and run in the browser | Works offline, scales like a static site; bigger initial download, code is visible to the client |
| **Interactive Auto** | Starts as Server, switches to WebAssembly once downloaded | Best of both, more complexity |

```razor
@page "/counter"
@rendermode InteractiveServer

<h1>Counter</h1>
<p role="status">Current count: @currentCount</p>
<button class="btn btn-primary" @onclick="IncrementCount">Click me</button>

@code {
    private int currentCount = 0;
    private void IncrementCount() => currentCount++;
}
```

**Streaming rendering** (`@attribute [StreamRendering]`) lets static SSR pages show a loading state and then stream in the content when async data arrives.

**Enterprise tip:** start with static SSR for most pages and add interactivity only to the components that need it.

---

## 3. Components

Components are `.razor` files: markup + C#. They're classes with parameters, events, and lifecycle methods.

`OrderList.razor`:

```razor
@inject IOrderQueries Orders

<h3>@Title</h3>

@if (orders is null)
{
    <p>Loading…</p>
}
else if (orders.Count == 0)
{
    <p>No orders.</p>
}
else
{
    <table class="table">
        <thead><tr><th>Placed</th><th>Customer</th><th class="text-end">Total</th><th></th></tr></thead>
        <tbody>
        @foreach (var o in orders)
        {
            <tr @key="o.Id">
                <td>@o.PlacedAt.ToString("d")</td>
                <td>@o.CustomerName</td>
                <td class="text-end">@o.Total.ToString("C")</td>
                <td><button class="btn btn-sm btn-outline-primary" @onclick="() => OnSelected.InvokeAsync(o.Id)">View</button></td>
            </tr>
        }
        </tbody>
    </table>
}

@code {
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter] public EventCallback<Guid> OnSelected { get; set; }

    private IReadOnlyList<OrderSummaryDto>? orders;

    protected override async Task OnInitializedAsync() =>
        orders = await Orders.RecentAsync(take: 20);
}
```

Use it from another component:

```razor
<OrderList Title="Recent orders" OnSelected="ShowDetails" />
```

Key concepts:
- **Parameters** (`[Parameter]`) pass data down. **`EventCallback`** passes events up.
- **Lifecycle**: `OnInitialized{Async}`, `OnParametersSet{Async}`, `OnAfterRender{Async}`, `Dispose`.
- **`@key`** helps the diffing algorithm keep list items stable.
- **Code-behind**: put C# in a `OrderList.razor.cs` `partial class` for larger components.
- **CSS isolation**: `OrderList.razor.css` styles apply only to that component.
- **`RenderFragment`** parameters (child content) let you build templated components like cards, modals, and grids.

---

## 4. Forms and validation

```razor
@page "/customers/new"
@inject ICustomerService Customers
@inject NavigationManager Nav

<EditForm Model="model" OnValidSubmit="SaveAsync" FormName="new-customer">
    <DataAnnotationsValidator />
    <ValidationSummary />

    <div class="mb-3">
        <label class="form-label">Name</label>
        <InputText class="form-control" @bind-Value="model.Name" />
        <ValidationMessage For="() => model.Name" />
    </div>
    <div class="mb-3">
        <label class="form-label">Email</label>
        <InputText type="email" class="form-control" @bind-Value="model.Email" />
        <ValidationMessage For="() => model.Email" />
    </div>

    <button type="submit" class="btn btn-primary">Save</button>
</EditForm>

@code {
    [SupplyParameterFromForm] private CustomerForm model { get; set; } = new();

    private async Task SaveAsync()
    {
        var id = await Customers.CreateAsync(model.Name!, model.Email!);
        Nav.NavigateTo($"/customers/{id}");
    }

    public sealed class CustomerForm
    {
        [Required, StringLength(200)] public string? Name { get; set; }
        [Required, EmailAddress] public string? Email { get; set; }
    }
}
```

This works in static SSR (a normal form post, with antiforgery) and in interactive modes.

---

## 5. State, services, and data access

- **Interactive Server**: components can inject services directly (including EF Core via `IDbContextFactory<T>`, because a circuit lives longer than a request; create a short-lived context per operation).
- **WebAssembly**: code runs in the browser, so it **can't** access your database. It calls your API with `HttpClient`. Treat it like any SPA: all security checks happen on the server.
- **Cascading values** share state down the tree (e.g., the current user via `AuthenticationState`).
- **App state**: a scoped service (per circuit / per browser tab) holding state, with an event to notify subscribers.
- **Persisting prerendered state** avoids loading data twice when a component prerenders then becomes interactive. In .NET 10, use `[PersistentState]` on a property.

```razor
@code {
    [PersistentState] public List<ProductDto>? Products { get; set; }

    protected override async Task OnInitializedAsync() =>
        Products ??= await Catalog.GetProductsAsync();
}
```

### Auth in Blazor

```razor
<AuthorizeView Policy="CanManageOrders">
    <Authorized><button @onclick="Cancel">Cancel order</button></Authorized>
    <NotAuthorized><p>You can view but not change orders.</p></NotAuthorized>
</AuthorizeView>
```

Pages: `@attribute [Authorize(Policy = "CanManageOrders")]`. **Hiding UI is not security**; the server-side operation must enforce the same policy.

---

## 6. Component libraries and JavaScript interop

- Built-in **QuickGrid** for data grids with sorting, paging, and virtualization.
- Popular libraries: **MudBlazor**, **Fluent UI Blazor** (Microsoft), Radzen, Telerik, Syncfusion, DevExpress.
- JS interop when you need a browser API or existing JS library:
  ```csharp
  @inject IJSRuntime JS
  await JS.InvokeVoidAsync("navigator.clipboard.writeText", text);
  ```

---

## 7. Choosing a UI approach for an enterprise app

| Factor | Leans Blazor | Leans JS SPA |
|---|---|---|
| Team skills | Mostly C# | Strong React/Angular skills |
| App type | Internal/LOB apps, admin portals, forms + grids | Highly interactive consumer apps, big existing JS ecosystem needs |
| Code sharing | Share validation, DTOs, logic between client and server | Share via generated API clients (OpenAPI) |
| Hiring | Smaller talent pool | Larger talent pool |

Both are legitimate. Whatever you choose, keep the **API and business logic independent of the UI** so the decision can change later.

> **Coming from React:** components ≈ function components; `[Parameter]` ≈ props; `EventCallback` ≈ callback props; `StateHasChanged()` ≈ triggering a re-render; `@key` ≈ `key`. Blazor Server has no client-side state store; the server holds it.
>
> **Coming from Angular:** components, DI, and forms will feel familiar; `.razor` replaces templates + TypeScript.

---

## Exercises

> **Worked solutions:** [solutions/18-blazor](solutions/18-blazor/README.md). Try each exercise yourself before you look.

1. **Order portal:** Create a Blazor Web App that shows a paged, sortable `QuickGrid` of orders from the database built in Lessons 15–16 (Interactive Server, `IDbContextFactory`).
2. **Form:** Build a "new order" form with a dynamic list of lines (add/remove rows), validation, and a running total.
3. **Reusable component:** Build a `<ConfirmDialog>` component with `RenderFragment` content and an `EventCallback<bool>` result. Use it before cancelling an order.
4. **Security:** Protect the portal with OIDC (or Identity). Show the cancel button only to users with the `OrderAdmin` role, **and** enforce the same rule in the service. Prove that bypassing the UI (calling the service another way) fails.
5. **Render modes:** Convert one page to Interactive WebAssembly. What had to change about data access? Why?

## Check yourself

1. What are the four render modes, and what's the main trade-off of each?
2. Why must Blazor Server apps use `IDbContextFactory` instead of injecting a `DbContext` directly?
3. How do parent and child components communicate?
4. Why is `<AuthorizeView>` not enough to secure an operation?
5. Name two situations where you'd pick React or Angular over Blazor.

## Further reading

- Blazor overview: https://learn.microsoft.com/aspnet/core/blazor/
- Render modes: https://learn.microsoft.com/aspnet/core/blazor/components/render-modes
- QuickGrid: https://learn.microsoft.com/aspnet/core/blazor/components/quickgrid
- Blazor + EF Core: https://learn.microsoft.com/aspnet/core/blazor/blazor-ef-core
