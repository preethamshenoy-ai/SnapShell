using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace SnapShelf.App;

/// <summary>
/// Custom entry point (DISABLE_XAML_GENERATED_MAIN) that keeps SnapShelf single-instance.
/// Only the first process owns the tray icon, the low-level mouse hook and the Alt+Shift+D hotkey;
/// a later launch (for example, clicking the Start menu entry while SnapShelf sits in the tray)
/// forwards its activation to the running instance, which shows the shelf, and then exits.
/// </summary>
public static class Program
{
    private const string MainInstanceKey = "SnapShelf.Main";

    [STAThread]
    private static int Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        if (TryRedirectToRunningInstance())
        {
            return 0;
        }

        Application.Start(initParams =>
        {
            DispatcherQueueSynchronizationContext context = new(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }

    private static bool TryRedirectToRunningInstance()
    {
        AppInstance mainInstance = AppInstance.FindOrRegisterForKey(MainInstanceKey);
        if (mainInstance.IsCurrent)
        {
            return false;
        }

        AppActivationArguments activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs();

        // This process was just launched by the user, so it may hand foreground rights to the
        // running instance; otherwise Windows would block the shelf from coming to the front.
        _ = AllowSetForegroundWindow(mainInstance.ProcessId);

        // RedirectActivationToAsync must not block this STA thread, so run it on a worker and
        // pump COM while waiting (the pattern recommended by the Windows App SDK docs).
        using EventWaitHandle redirected = new(false, EventResetMode.ManualReset);
        _ = Task.Run(() =>
        {
            try
            {
                mainInstance.RedirectActivationToAsync(activationArgs).AsTask().Wait();
            }
            finally
            {
                redirected.Set();
            }
        });

        nint[] handles = [redirected.SafeWaitHandle.DangerousGetHandle()];
        _ = CoWaitForMultipleObjects(CWMO_DEFAULT, INFINITE, (uint)handles.Length, handles, out _);
        return true;
    }

    private const uint CWMO_DEFAULT = 0;
    private const uint INFINITE = 0xFFFFFFFF;

    [DllImport("ole32.dll")]
    private static extern int CoWaitForMultipleObjects(uint dwFlags, uint dwTimeout, uint cHandles, nint[] pHandles, out uint lpdwindex);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint dwProcessId);
}
