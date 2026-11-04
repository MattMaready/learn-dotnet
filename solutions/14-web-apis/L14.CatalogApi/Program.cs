using System.Diagnostics;
using System.Text.Json.Serialization;
using Asp.Versioning;
using FluentValidation;
using L14.CatalogApi.Catalog;
using L14.CatalogApi.Errors;
using L14.CatalogApi.Validation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer((doc, _, _) =>
    {
        doc.Info.Title = "Contoso Catalog API";
        doc.Info.Version = "v1";
        return Task.CompletedTask;
    });
});

// Exercise 2: consistent ProblemDetails, with a traceId on every error.
builder.Services.AddProblemDetails(o =>
{
    o.CustomizeProblemDetails = ctx =>
        ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

// Exercise 5: API versioning (URL segment: /api/v1/..., /api/v2/...)
builder.Services.AddApiVersioning(o =>
{
    o.DefaultApiVersion = new ApiVersion(1);
    o.ReportApiVersions = true;
    o.ApiVersionReader = new UrlSegmentApiVersionReader();
});

builder.Services.AddSingleton<IProductService, InMemoryProductService>();
builder.Services.AddScoped<IValidator<CreateProductRequest>, CreateProductValidator>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // Exercise 4: OpenAPI document at /openapi/v1.json, interactive docs at /scalar
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapControllers();
app.MapProductEndpoints();

// For exercise 2: an unexpected error. In Production you get a 500 with no internal details.
app.MapGet("/api/crash", () => { throw new InvalidOperationException("Secret internal detail"); })
    .ExcludeFromDescription();

app.Run();

public partial class Program;
