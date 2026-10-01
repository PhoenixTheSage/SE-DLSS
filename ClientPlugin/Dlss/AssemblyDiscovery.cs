using System;
using System.Reflection;
using System.Threading;

namespace ClientPlugin.Dlss;

/// <summary>One assembly snapshot per load generation, shared by optional integrations.</summary>
internal static class AssemblyDiscovery
{
    private static readonly object Gate = new();
    private static int _generation;
    private static int _snapshotGeneration = -1;
    private static Assembly[] _snapshot;

    static AssemblyDiscovery()
    {
        // Do not inspect types or invoke plugin code from a loader callback.
        AppDomain.CurrentDomain.AssemblyLoad += (_, _) => Interlocked.Increment(ref _generation);
    }

    internal static int Generation => Volatile.Read(ref _generation);

    internal static Assembly[] Snapshot()
    {
        lock (Gate)
        {
            var generation = Generation;
            if (_snapshot == null || _snapshotGeneration != generation)
            {
                _snapshot = AppDomain.CurrentDomain.GetAssemblies();
                // If a load overlaps the snapshot, the next caller refreshes it.
                _snapshotGeneration = generation;
            }
            return _snapshot;
        }
    }
}
