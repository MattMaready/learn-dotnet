namespace L02.Fundamentals;

// Exercise 4: value vs reference semantics for parameters.
public static class ValueVsReference
{
    // The parameter is a COPY of the caller's reference. Re-pointing the copy
    // at a new array doesn't affect the caller's variable.
    public static void ResetByAssigning(int[] arr) => arr = new int[3];

    // Both references point at the same array, so changing an element IS visible to the caller.
    public static void ResetFirstElement(int[] arr) => arr[0] = 0;

    // With ref, the parameter is an alias for the caller's variable itself,
    // so assigning a new array replaces the caller's array.
    public static void ResetByRef(ref int[] arr) => arr = new int[3];

    public static void Demo()
    {
        int[] a = [7, 8, 9];
        ResetByAssigning(a);
        Console.WriteLine($"After ResetByAssigning:  [{string.Join(", ", a)}]   (unchanged)");

        ResetFirstElement(a);
        Console.WriteLine($"After ResetFirstElement: [{string.Join(", ", a)}]   (first element changed)");

        ResetByRef(ref a);
        Console.WriteLine($"After ResetByRef:        [{string.Join(", ", a)}]   (a new array of zeros)");
    }
}
