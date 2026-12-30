using Android.App;
using Android.App.Job;
using Android.Content;
using StokedUp.Services;

namespace StokedUp.Platforms.Android;

[Service(Exported = true, Permission = "android.permission.BIND_JOB_SERVICE")]
public sealed class ExpirationReminderJob : JobService
{
    private const int JobId = 178;
    private CancellationTokenSource? _running;

    public static void SetEnabled(bool enabled)
    {
        var context = global::Android.App.Application.Context;
        var scheduler = (JobScheduler?)context.GetSystemService(Context.JobSchedulerService);
        if (scheduler == null)
            return;

        bool scheduled = scheduler.GetPendingJob(JobId) != null;
        if (scheduled == enabled)
            return;
        if (!enabled)
        {
            scheduler.Cancel(JobId);
            return;
        }

        var component = new ComponentName(context, Java.Lang.Class.FromType(typeof(ExpirationReminderJob)));
        var builder = new JobInfo.Builder(JobId, component);
        builder.SetPeriodic((long)TimeSpan.FromHours(3).TotalMilliseconds);
        builder.SetPersisted(true);
        var job = builder.Build();
        if (job == null || scheduler.Schedule(job) == 0)
            global::Android.Util.Log.Error("StokedUp", "Could not schedule expiration reminders.");
    }

    public override bool OnStartJob(JobParameters? args)
    {
        if (args == null)
            return false;

        if (_running != null)
            return false;

        _running = new CancellationTokenSource();
        _ = RunAsync(args, _running);

        return true;
    }

    private async Task RunAsync(JobParameters args, CancellationTokenSource run)
    {
        try
        {
            await Task.Yield();
            var service = IPlatformApplication.Current!.Services.GetRequiredService<ExpirationAlertService>();
            await service.CheckRemindersAsync(run.Token);
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested) { }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("StokedUp", ex.ToString());
        }
        finally
        {
            if (_running == run)
            {
                _running = null;
                JobFinished(args, false);
            }
            run.Dispose();
        }
    }

    public override bool OnStopJob(JobParameters? args)
    {
        var run = _running;
        _running = null;
        run?.Cancel();
        return true;
    }
}
