namespace L03.Types.Shapes;

// Exercise 2: shapes.
public interface IShape
{
    string Name { get; }
    double Area();
    double Perimeter();
    string Describe() => $"{Name}: area {Area():F2}, perimeter {Perimeter():F2}";
}

public sealed class Circle(double radius) : IShape
{
    public string Name => "Circle";
    public double Radius { get; } = radius;
    public double Area() => Math.PI * Radius * Radius;
    public double Perimeter() => 2 * Math.PI * Radius;
}

public sealed class Rectangle(double width, double height) : IShape
{
    public string Name => "Rectangle";
    public double Width { get; } = width;
    public double Height { get; } = height;
    public double Area() => Width * Height;
    public double Perimeter() => 2 * (Width + Height);
}

// Should Square inherit from Rectangle? No.
// If Rectangle had settable Width and Height, a Square "is-a" Rectangle would break the
// expectation that you can change the width without changing the height (the Liskov
// substitution principle). Even with immutable types, inheritance adds coupling for no benefit.
public sealed class Square(double side) : IShape
{
    public string Name => "Square";
    public double Side { get; } = side;
    public double Area() => Side * Side;
    public double Perimeter() => 4 * Side;
}

public sealed class Triangle : IShape
{
    public Triangle(double a, double b, double c)
    {
        if (a <= 0 || b <= 0 || c <= 0 || a + b <= c || a + c <= b || b + c <= a)
            throw new ArgumentException("Sides don't form a valid triangle.");
        (A, B, C) = (a, b, c);
    }

    public string Name => "Triangle";
    public double A { get; }
    public double B { get; }
    public double C { get; }
    public double Perimeter() => A + B + C;

    public double Area()   // Heron's formula
    {
        double s = Perimeter() / 2;
        return Math.Sqrt(s * (s - A) * (s - B) * (s - C));
    }
}
