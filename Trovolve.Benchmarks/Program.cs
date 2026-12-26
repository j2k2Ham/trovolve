using BenchmarkDotNet.Running;

namespace Trovolve.Benchmarks;

/// <summary>Runs the benchmarks.</summary>
public static class Program
{
    /// <summary>Runs every benchmark, or those <c>--filter</c> names, and prints how long each took.</summary>
    // In this process: BenchmarkDotNet builds a program for each benchmark otherwise, and 0.15.8 does not know .NET 11.
    public static void Main(string[] args) => BenchmarkRunner.Run(typeof(Program).Assembly, args: ["--inProcess", .. args]);
}
