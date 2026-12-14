using Dalamud.Plugin.Services;
using Dalamud.Utility;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace StatusTimers.Extensions;

public static class FrameworkExtensions {
    public static Task RunSafely(this IFramework framework, Action runAction)
        =>
            framework.RunSafely(runAction, CancellationToken.None);

    public static async Task RunSafely(this IFramework framework, Action runAction, CancellationToken cancellationToken) {
        if (framework.IsFrameworkUnloading) {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (ThreadSafety.IsMainThread) {
            runAction();
            return;
        }

        await framework.Run(runAction, cancellationToken);
    }

    public static async Task RunSafelyWithTimeout(
        this IFramework framework,
        Action runAction,
        CancellationToken cancellationToken,
        TimeSpan timeout) {
        if (framework.IsFrameworkUnloading) {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (ThreadSafety.IsMainThread) {
            runAction();
            return;
        }

        await framework.Run(runAction, cancellationToken).WaitAsync(timeout, cancellationToken);
    }
}
