using System.Runtime.InteropServices;

namespace Trovolve.iOS;

/// <summary>The memory iOS gives the app, which it ends for taking more.</summary>
public static class AppMemory
{
    /// <summary>How many more bytes the app may take now; nought in a simulator, which has no limit.</summary>
    public static long Left => (long)os_proc_available_memory();

    [DllImport("libSystem")] private static extern nuint os_proc_available_memory();
}
