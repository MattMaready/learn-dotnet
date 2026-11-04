using System.Runtime.CompilerServices;

namespace L07.Exceptions;

// Exercise 4: compare stack traces from "throw;" and "throw ex;".
// NoInlining keeps each method as its own stack frame so the traces are easy to read.
internal static class RethrowDemo
{
    public static string StackTraceWithThrow()
    {
        try { MiddleRethrow(); }
        catch (InvalidOperationException ex) { return ex.StackTrace ?? ""; }
        return "";
    }

    public static string StackTraceWithThrowEx()
    {
        try { MiddleThrowEx(); }
        catch (InvalidOperationException ex) { return ex.StackTrace ?? ""; }
        return "";
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Bottom() => throw new InvalidOperationException("boom");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MiddleRethrow()
    {
        try { Bottom(); }
        catch (InvalidOperationException) { throw; }       // keeps "Bottom" in the trace
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MiddleThrowEx()
    {
        try { Bottom(); }
#pragma warning disable CA2200 // Deliberately demonstrating the mistake this rule warns about.
        catch (InvalidOperationException ex) { throw ex; } // trace now starts HERE; "Bottom" is lost
#pragma warning restore CA2200
    }
}
