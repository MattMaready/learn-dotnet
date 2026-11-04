using Contoso.Ordering.Api;

var builder = WebApplication.CreateBuilder(args);
builder.AddOrderingApi();          // all registrations: see OrderingApiSetup.cs

var app = builder.Build();
await app.UseOrderingApiAsync();   // middleware and endpoints
app.MapGet("/health", () => "ok").AllowAnonymous();

app.Run();

public partial class Program;
