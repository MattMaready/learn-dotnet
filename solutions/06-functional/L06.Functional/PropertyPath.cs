using System.Linq.Expressions;

namespace L06.Functional;

// Exercise 4: read a property path out of an expression tree.
public static class PropertyPath
{
    // First version: just the last member name. c => c.Address.City gives "City".
    public static string PropertyName<T, TProp>(Expression<Func<T, TProp>> selector) =>
        Unwrap(selector.Body) is MemberExpression member
            ? member.Member.Name
            : throw new ArgumentException("Expression must be a property access", nameof(selector));

    // Second version: the full dotted path. c => c.Address.City gives "Address.City".
    public static string FullPath<T, TProp>(Expression<Func<T, TProp>> selector)
    {
        var names = new Stack<string>();
        var current = Unwrap(selector.Body);

        while (current is MemberExpression member)
        {
            names.Push(member.Member.Name);
            current = member.Expression;
        }

        if (current is not ParameterExpression)
            throw new ArgumentException("Expression must be a chain of property accesses", nameof(selector));

        return string.Join('.', names);
    }

    // c => c.Age where Age is int but TProp is object produces a Convert node; skip it.
    private static Expression Unwrap(Expression e) =>
        e is UnaryExpression { NodeType: ExpressionType.Convert } convert ? convert.Operand : e;
}
