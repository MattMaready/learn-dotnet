# Contoso.SharedKernel

Shared building blocks: `Result<T>`, `Error`, and `Unit`.

```csharp
Result<decimal> r = decimal.TryParse(text, out var v) ? v : new Error("amount.invalid", "Not a number");
```
