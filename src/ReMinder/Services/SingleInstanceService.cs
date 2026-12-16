using System.Runtime.InteropServices;

namespace ReMinder.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Global\ReMinder_SingleInstance_Mutex";
    private const string EventName = @"Global\ReMinder_ShowWindow_Event";

    private readonly EventWaitHandle _signal;
    private readonly Mutex _mutex;
    private RegisteredWaitHandle? _registration;

    public bool IsFirstInstance { get; }

    public SingleInstanceService()
    {
        // The event is created before the mutex so a second instance never signals into the void
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        _mutex = new Mutex(false, MutexName, out var createdNew);
        IsFirstInstance = createdNew;
    }

    public void Listen(Action onSignal) =>
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _signal, (_, _) => onSignal(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void SignalFirstInstance()
    {
        AllowSetForegroundWindow(-1); // let the running instance take focus
        _signal.Set();
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _signal.Dispose();
        _mutex.Dispose();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
