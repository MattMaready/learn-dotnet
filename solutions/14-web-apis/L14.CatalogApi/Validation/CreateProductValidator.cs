using FluentValidation;
using L14.CatalogApi.Catalog;

namespace L14.CatalogApi.Validation;

// Exercise 3: FluentValidation with an async uniqueness rule.
public sealed class CreateProductValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductValidator(IProductService products)
    {
        RuleFor(x => x.Name).NotEmpty().Length(2, 100);
        RuleFor(x => x.Price).GreaterThan(0).LessThanOrEqualTo(1_000_000);
        RuleFor(x => x.Sku)
            .NotEmpty()
            .Matches(@"^[A-Z]{3}-\d{4}$").WithMessage("SKU must look like ABC-1234")
            .MustAsync(async (sku, ct) => !await products.SkuExistsAsync(sku, ct))
            .WithMessage("SKU already exists");
        RuleFor(x => x.Tags).Must(t => t is null || t.Length <= 10).WithMessage("At most 10 tags");
    }
}

// A reusable endpoint filter: finds the argument of type T, validates it, and short-circuits with a 400.
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (context.Arguments.OfType<T>().FirstOrDefault() is { } argument)
        {
            var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
            if (!result.IsValid) return TypedResults.ValidationProblem(result.ToDictionary());
        }
        return await next(context);
    }
}
