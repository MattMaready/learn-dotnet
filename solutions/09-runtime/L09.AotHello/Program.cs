using System.Diagnostics;

// Compare this program's startup time and size:
//   JIT:  dotnet publish -c Release -r win-x64 -p:PublishAot=false -o out-jit
//   AOT:  dotnet publish -c Release -r win-x64 -o out-aot
// Then run each with Measure-Command { .\out-aot\L09.AotHello.exe } in PowerShell.
var startup = DateTime.Now - Process.GetCurrentProcess().StartTime;
Console.WriteLine($"Hello from {(System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported ? "JIT" : "Native AOT")}!");
Console.WriteLine($"Time since process start: {startup.TotalMilliseconds:F0} ms");
