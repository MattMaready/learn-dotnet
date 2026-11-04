using L01.Calc.Core;

// Exercise 2. The CLI commands that build this structure are in ../README.md.
int a = args.Length > 0 && int.TryParse(args[0], out var x) ? x : 2;
int b = args.Length > 1 && int.TryParse(args[1], out var y) ? y : 3;

Console.WriteLine($"{a} + {b} = {Calculator.Add(a, b)}");
