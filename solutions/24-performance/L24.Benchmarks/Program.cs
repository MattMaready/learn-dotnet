using BenchmarkDotNet.Running;

// dotnet run -c Release                      -> pick which benchmark to run from a menu
// dotnet run -c Release -- --filter *Lookup* -> run one class
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
