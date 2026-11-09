using BenchmarkDotNet.Running;
using Hasseware.AspNetCore.Components.Dmn.Benchmarks;

// dotnet run -c Release --project tests/Dmn.Benchmarks -- --filter "*" --inProcess   time and allocation per call
// (the out-of-process toolchain cannot detect the net11 runtime yet, so run in process)
// dotnet run -c Release --project tests/Dmn.Benchmarks -- payload           view payload size per diagram size
if (args.Length > 0 && args[0] == "payload")
{
    DiagramBenchmarks.Report();
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(DiagramBenchmarks).Assembly).Run(args);
