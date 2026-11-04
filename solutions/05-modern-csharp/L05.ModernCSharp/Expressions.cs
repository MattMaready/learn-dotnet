namespace L05.ModernCSharp;

// Exercise 2: an expression tree modeled with records, evaluated and simplified
// with switch expressions only.
public abstract record Expr;
public sealed record Num(double Value) : Expr;
public sealed record Var(string Name) : Expr;
public sealed record Add(Expr Left, Expr Right) : Expr;
public sealed record Mul(Expr Left, Expr Right) : Expr;
public sealed record Neg(Expr Operand) : Expr;

public static class ExprOps
{
    public static double Evaluate(Expr expr, IReadOnlyDictionary<string, double> vars) => expr switch
    {
        Num(var v) => v,
        Var(var name) => vars.TryGetValue(name, out var v)
            ? v
            : throw new KeyNotFoundException($"Variable '{name}' has no value"),
        Add(var l, var r) => Evaluate(l, vars) + Evaluate(r, vars),
        Mul(var l, var r) => Evaluate(l, vars) * Evaluate(r, vars),
        Neg(var e) => -Evaluate(e, vars),
        _ => throw new NotSupportedException(expr.GetType().Name)
    };

    // Simplify children first, then apply rules to the result.
    public static Expr Simplify(Expr expr) => expr switch
    {
        Add(var l, var r) => SimplifyAdd(Simplify(l), Simplify(r)),
        Mul(var l, var r) => SimplifyMul(Simplify(l), Simplify(r)),
        Neg(var e) => Simplify(e) switch
        {
            Num(var v) => new Num(-v),
            Neg(var inner) => inner,          // --x => x
            var s => new Neg(s)
        },
        _ => expr
    };

    private static Expr SimplifyAdd(Expr l, Expr r) => (l, r) switch
    {
        (Num(0), var x) => x,
        (var x, Num(0)) => x,
        (Num(var a), Num(var b)) => new Num(a + b),
        _ => new Add(l, r)
    };

    private static Expr SimplifyMul(Expr l, Expr r) => (l, r) switch
    {
        (Num(0), _) or (_, Num(0)) => new Num(0),
        (Num(1), var x) => x,
        (var x, Num(1)) => x,
        (Num(var a), Num(var b)) => new Num(a * b),
        _ => new Mul(l, r)
    };

    public static string Format(Expr expr) => expr switch
    {
        Num(var v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Var(var n) => n,
        Add(var l, var r) => $"({Format(l)} + {Format(r)})",
        Mul(var l, var r) => $"{Format(l)} * {Format(r)}",
        Neg(var e) => $"-{Format(e)}",
        _ => "?"
    };
}
