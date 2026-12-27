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
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace PushUps
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // "--sandbox <folder>" pretends that folder is the whole PC. It is for testing:
            // you can try a first launch without touching the real history.
            var sandbox = args.Length == 2 && args[0] == "--sandbox" ? Path.GetFullPath(args[1]) : null;

            // The app runs once at a time: opening it again brings the first window forward.
            var id = "PushUps." + (sandbox ?? "").ToLowerInvariant().Replace('\\', '/');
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

                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                ThreadPool.RegisterWaitForSingleObject(show,
                    (s, timedOut) => app.Dispatcher.BeginInvoke(new Action(() => (app.MainWindow as FlatWindow)?.BringUp())),
                    null, Timeout.Infinite, false);

                // First the settings, then the history folder they point to, then the counter.
                var folders = new Folders(sandbox);
                var settings = folders.OpenSettings();
                var history = FindHistory(folders, settings);
                if (history == null) return;

                app.MainWindow = new MiniWindow(settings, new PushUpExercise(history), new HorseStanceExercise(history));
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.Run(app.MainWindow);
            }
        }

        /// <summary>
        /// The folder with the history. Asks for it on the first launch, or if the chosen folder
        /// is not there any more. Returns null if the question was closed without an answer.
        /// </summary>
        static string FindHistory(Folders folders, Settings settings)
        {
            var chosen = folders.Chosen(settings);
            if (chosen != null && Directory.Exists(chosen)) return chosen;

            var setup = new SetupWindow(chosen ?? folders.Suggested, chosen != null);
            if (setup.ShowDialog() != true) return null;
            folders.Choose(settings, setup.Folder);
            return setup.Folder;
        }
    }
}
