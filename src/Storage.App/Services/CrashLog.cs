using Microsoft.Extensions.Logging;

namespace Storage.App.Services;

/// <summary>
/// Logs the exceptions nothing caught. It only records them: the app still closes, since
/// after one there is no telling what state it is in.
/// </summary>
public static class CrashLog
{
    private static Exception? _last;

    public static void Watch(ILogger logger)
    {
#if ANDROID
        // An exception thrown inside a callback from Java, which is most of them: a tap, a
        // lifecycle method, anything posted to the UI thread.
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => Record(logger, e.Exception);
#endif
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Record(logger, e.ExceptionObject as Exception);

        // A failed task nobody awaited. This one does not close the app, and is only
        // noticed when the garbage collector gets to the task, so it can be logged late.
        TaskScheduler.UnobservedTaskException += (_, e) =>
            logger.LogError(e.Exception, "A background task failed and nothing handled it.");
    }

    // On Android the same exception can come through both events.
    private static void Record(ILogger logger, Exception? exception)
    {
        if (exception is not null && ReferenceEquals(Interlocked.Exchange(ref _last, exception), exception))
            return;

        logger.LogCritical(exception, "The app is closing because of an unhandled exception.");
    }
}
