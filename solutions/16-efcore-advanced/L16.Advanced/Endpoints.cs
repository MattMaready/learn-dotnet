using L16.Advanced.Data;
using L16.Advanced.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace L16.Advanced;

public sealed record ProductDto(Guid Id, string Name, decimal Price);
public sealed record UpsertProduct(string Name, decimal Price);
public sealed record InvoiceDto(Guid Id, string Number, decimal Amount, string? CreatedBy, bool IsDeleted);
public sealed record CreateInvoice(string Number, decimal Amount);

public static class Endpoints
{
    public static void MapAdvancedEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Exercise 1: ETags and If-Match ----------
        var products = app.MapGroup("/products");

        products.MapPost("/", async (UpsertProduct body, AppDbContext db, CancellationToken ct) =>
        {
            var p = new Product { Name = body.Name, Price = body.Price };
            db.Products.Add(p);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/products/{p.Id}", new ProductDto(p.Id, p.Name, p.Price));
        });

        products.MapGet("/{id:guid}", async Task<Results<Ok<ProductDto>, NotFound>> (Guid id, AppDbContext db, HttpResponse response, CancellationToken ct) =>
        {
            var p = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (p is null) return TypedResults.NotFound();
            response.Headers.ETag = $"\"{p.Version}\"";
            return TypedResults.Ok(new ProductDto(p.Id, p.Name, p.Price));
        });

        products.MapPut("/{id:guid}", async Task<IResult> (Guid id, UpsertProduct body, HttpRequest request, HttpResponse response, AppDbContext db, CancellationToken ct) =>
        {
            var ifMatch = request.Headers.IfMatch.FirstOrDefault()?.Trim('"');
            if (!Guid.TryParse(ifMatch, out var expectedVersion))
                return TypedResults.Problem("An If-Match header with the product's ETag is required.", statusCode: StatusCodes.Status428PreconditionRequired);

            var p = await db.Products.FindAsync([id], ct);
            if (p is null) return TypedResults.NotFound();

            // Tell EF which version the CLIENT saw. If someone saved since then, the UPDATE matches no rows.
            db.Entry(p).Property(x => x.Version).OriginalValue = expectedVersion;
            p.Name = body.Name;
            p.Price = body.Price;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return TypedResults.Problem("The product was changed by someone else. Reload it and try again.",
                    statusCode: StatusCodes.Status412PreconditionFailed);
            }

            response.Headers.ETag = $"\"{p.Version}\"";
            return TypedResults.NoContent();
        });

        // ---------- Exercises 2 and 3: audit, soft delete, tenants ----------
        var invoices = app.MapGroup("/invoices");

        invoices.MapPost("/", async (CreateInvoice body, AppDbContext db, ITenantContext tenant, CancellationToken ct) =>
        {
            var invoice = new Invoice { TenantId = tenant.TenantId, Number = body.Number, Amount = body.Amount };
            db.Invoices.Add(invoice);
            await db.SaveChangesAsync(ct);   // AuditInterceptor sets CreatedAt/CreatedBy
            return TypedResults.Created($"/invoices/{invoice.Id}", ToDto(invoice));
        });

        // Both filters apply: only this tenant's, non-deleted invoices.
        invoices.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.Invoices.OrderBy(i => i.Number).Select(i => ToDto(i)).ToListAsync(ct)));

        invoices.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            var invoice = await db.Invoices.FindAsync([id], ct);
            if (invoice is null) return TypedResults.NotFound();
            db.Invoices.Remove(invoice);         // the interceptor turns this into a soft delete
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });

        // The "recycle bin": switch off ONLY the soft-delete filter. Tenant isolation still applies.
        invoices.MapGet("/deleted", async (AppDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.Invoices
                .IgnoreQueryFilters([AppDbContext.SoftDeleteFilter])
                .Where(i => i.IsDeleted)
                .Select(i => ToDto(i))
                .ToListAsync(ct)));

        // ---------- Exercises 5 and 6: reporting and paging ----------
        app.MapGet("/reports/monthly-revenue", async (AppDbContext db, TimeProvider time, bool? dapper, CancellationToken ct) =>
        {
            var since = time.GetUtcNow().AddMonths(-6);
            return TypedResults.Ok(dapper == true
                ? await Reports.MonthlyRevenueDapper(db, since, ct)
                : await Reports.MonthlyRevenueEf(db, since, ct));
        });

        app.MapGet("/orders", async (string? after, int? pageSize, AppDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await Reports.OrdersAfter(db, after, Math.Clamp(pageSize ?? 50, 1, 200), ct)));
    }

    private static InvoiceDto ToDto(Invoice i) => new(i.Id, i.Number, i.Amount, i.CreatedBy, i.IsDeleted);
}
