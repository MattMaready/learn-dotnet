// Exercise 3: debugger drill.
// 1. Put a breakpoint on the "total += Square(n);" line.
// 2. Right-click it > Conditions > Conditional Expression: total > 50
// 3. Put a breakpoint on "return result;", right-click > Actions >
//    log message: "result={result}" and tick "Continue code execution" (a tracepoint).
// 4. Press F5 and watch the Output window.
var numbers = new List<int> { 5, 3, 8, 1, 9, 2 };
var total = 0;

foreach (var n in numbers)
{
    total += Square(n);
}

Console.WriteLine($"Sum of squares: {total}");

static int Square(int x)
{
    var result = x * x;
    return result;
}
