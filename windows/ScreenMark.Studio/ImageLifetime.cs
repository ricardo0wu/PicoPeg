using System.Windows.Threading;

namespace ScreenMark.Studio;

internal static class ImageLifetime
{
    // WPF keeps multi-megabyte native surfaces alive behind very small managed
    // wrappers. Request a background collection once after a burst of closes.
    [ThreadStatic] static DispatcherTimer? release;

    internal static void Released(int width, int height)
    {
        if ((long)width * height < 1024 * 768) return;
        if (release == null)
        {
            release = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(1200) };
            release.Tick += (_, _) =>
            {
                release!.Stop();
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false, compacting: false);
            };
        }
        release.Stop();
        release.Start();
    }
}
