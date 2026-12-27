using System;
using System.IO;

namespace PushUps
{
    /// <summary>
    /// Knows where everything is kept. There are two places, on purpose:
    ///
    ///   Settings  always in the same spot (%APPDATA%\PushUps), so the app can always find them.
    ///             They also remember which history folder was chosen.
    ///   History   the .csv files, in whatever folder the person chose.
    /// </summary>
    class Folders
    {
        const string HistoryKey = "history";

        readonly string settingsFile;

        /// <summary>The history folder that is suggested on the first launch.</summary>
        public readonly string Suggested;

        /// <param name="sandbox">
        /// Null in normal use. For testing, a folder that stands in for the whole PC,
        /// so a first launch can be tried without touching the real history.
        /// </param>
        public Folders(string sandbox)
        {
            var user = sandbox ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var appData = sandbox == null
                ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                : Path.Combine(sandbox, "AppData");
            Suggested = Path.Combine(user, "PushUps");
            settingsFile = Path.Combine(appData, "PushUps", "settings.txt");
        }

        public Settings OpenSettings()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));

            // Version 1.0 kept its settings next to the history. Bring them along once.
            var old = Path.Combine(Suggested, "settings.txt");
            if (!File.Exists(settingsFile) && File.Exists(old))
            {
                try { File.Copy(old, settingsFile); }
                catch (IOException) { /* only the window position is lost */ }
                catch (UnauthorizedAccessException) { }
            }
            return new Settings(settingsFile);
        }

        /// <summary>The folder chosen earlier, or null if nobody has chosen one yet.</summary>
        public string Chosen(Settings settings)
        {
            var saved = settings.Get(HistoryKey, "");
            if (saved.Length > 0) return saved;

            // Someone who already has history from version 1.0 simply keeps using that folder.
            if (!HasHistory(Suggested)) return null;
            Choose(settings, Suggested);
            return Suggested;
        }

        public void Choose(Settings settings, string folder)
        {
            settings.Set(HistoryKey, folder);
            settings.Save();
        }

        public static bool HasHistory(string folder) =>
            File.Exists(Path.Combine(folder, PushUpExercise.FileName)) ||
            File.Exists(Path.Combine(folder, HorseStanceExercise.FileName));

        /// <summary>Creates the folder if needed and really writes a small file, to be sure saving works.</summary>
        public static bool CanSaveIn(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                var probe = Path.Combine(folder, "pushups-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        }
    }
}
