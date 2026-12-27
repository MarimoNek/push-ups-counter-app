using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

[assembly: AssemblyTitle("Push-ups")]
[assembly: AssemblyProduct("Push-ups")]
[assembly: AssemblyDescription("Push-ups")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace PushUps
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // The history has one fixed home, so moving the .exe never loses it.
            // "--data <folder>" points at another one, for testing.
            var folder = args.Length == 2 && args[0] == "--data"
                ? Path.GetFullPath(args[1])
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "PushUps");

            // Only one window per history: opening the app again brings the first one forward.
            var id = "PushUps." + folder.ToLowerInvariant().Replace('\\', '/');
            using (var only = new Mutex(true, id, out bool first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".show"))
            {
                if (!first)
                {
                    Native.AllowSetForegroundWindow(-1);
                    show.Set();
                    return;
                }

                // These windows are tiny, so the processor draws them easily. Without the 3D driver
                // the app needs about a quarter of the memory and opens a third faster.
                // WPF still asks the graphics driver what it can do, which takes half a second.
                // Asking early on another thread lets the rest of the start-up overlap with it.
                ThreadPool.QueueUserWorkItem(s => Native.Direct3DCreate9(32));
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                Directory.CreateDirectory(folder);
                var window = new MiniWindow(new Settings(Path.Combine(folder, "settings.txt")),
                    new PushUpExercise(folder), new HorseStanceExercise(folder));
                ThreadPool.RegisterWaitForSingleObject(show,
                    (s, timedOut) => app.Dispatcher.BeginInvoke(new Action(window.BringUp)), null, Timeout.Infinite, false);
                app.Run(window);
            }
        }
    }
}
