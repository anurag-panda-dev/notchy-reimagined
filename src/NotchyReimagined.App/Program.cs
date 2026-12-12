using System;
using System.Threading;

namespace NotchyReimagined;

/// <summary>
/// Custom entry point (the project disables the default WPF ApplicationDefinition).
/// A named mutex makes the app single-instance: launching again just signals the
/// running copy to expand its island instead of starting a second process.
/// </summary>
internal static class Program
{
    private const string MutexName = "NotchyReimagined.SingleInstance";
    private const string ExpandEventName = "NotchyReimagined.ExpandIsland";

    [STAThread]
    public static void Main(string[] args)
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Another copy is already running: ask it to expand, then exit.
            try
            {
                using var evt = EventWaitHandle.OpenExisting(ExpandEventName);
                evt.Set();
            }
            catch { /* the running copy may be starting up */ }
            return;
        }

        var app = new App();
        app.Run();
    }

    /// <summary>Creates the named event the App listens on for "second launch" signals.</summary>
    internal static EventWaitHandle CreateExpandSignal() =>
        new EventWaitHandle(false, EventResetMode.AutoReset, ExpandEventName);
}
