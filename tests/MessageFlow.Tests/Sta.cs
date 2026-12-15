using System.Runtime.ExceptionServices;

namespace MessageFlow.Tests;

/// <summary>
/// WPF measuring and the view-model need a single-threaded apartment; xUnit runs tests on
/// pool threads, so each such test body runs on its own STA thread. 1.0.13: every such body
/// has a time limit, so a window waiting for a person (ShowDialog) fails the test instead of
/// hanging the whole run.
/// </summary>
internal static class Sta
{
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    public static void Run(Action body)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                body();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(Limit))
        {
            throw new TimeoutException($"UI test body still running after {Limit.TotalMinutes} min (a dialog waiting for input?)");
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    public static void Run(Func<Task> body)
    {
        Run(() =>
        {
            // Pump the dispatcher so awaited continuations resume on this STA thread.
            var frame = new System.Windows.Threading.DispatcherFrame();
            Exception? failure = null;
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(async () =>
            {
                try
                {
                    await body();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                finally
                {
                    frame.Continue = false;
                }
            });
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            if (failure is not null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        });
    }
}
