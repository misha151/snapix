using System.Diagnostics;
using System.Runtime;

namespace Snapix.Platform;

/// <summary>Отдаёт память системе после снимка, чтобы в фоне Snapix почти ничего не занимал.</summary>
internal static class MemoryTrim
{
    public static void Run()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        using var self = Process.GetCurrentProcess();
        Native.SetProcessWorkingSetSize(self.Handle, -1, -1);
    }
}
