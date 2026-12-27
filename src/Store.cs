using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PushUps
{
    /// <summary>One set: when it was done, and its reps or seconds.</summary>
    struct Entry
    {
        public DateTime At;
        public int Value;
    }

    /// <summary>Everything the charts need to know about one calendar day.</summary>
    class DayStat
    {
        public DateTime Date;
        public int[] Sets = new int[0];
        public int Total;
        public int Best;
    }

    /// <summary>
    /// The history of one exercise. It lives in a plain CSV, one line per set. Adding a set
    /// appends one line, so a crash or power cut can never damage what is already saved.
    /// </summary>
    class Store
    {
        const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
        public const int MaxValue = 9999;

        readonly string file, header;
        readonly Dictionary<DateTime, List<Entry>> byDay = new Dictionary<DateTime, List<Entry>>();

        public Store(string file, string header)
        {
            this.file = file;
            this.header = header;
            if (!File.Exists(file)) return;

            var all = new List<Entry>();
            foreach (var line in Files.ReadLines(file))
                if (TryParse(line, out var e)) all.Add(e);
            foreach (var e in all.OrderBy(x => x.At)) Remember(e);
        }

        /// <summary>The biggest single set, ever.</summary>
        public int Record => byDay.Count == 0 ? 0 : byDay.Values.Max((List<Entry> day) => day.Max((Entry e) => e.Value));

        public bool IsEmpty => byDay.Count == 0;

        public DayStat Day(DateTime date)
        {
            var stat = new DayStat { Date = date.Date };
            if (byDay.TryGetValue(date.Date, out var list) && list.Count > 0)
            {
                stat.Sets = list.Select(e => e.Value).ToArray();
                stat.Total = stat.Sets.Sum();
                stat.Best = stat.Sets.Max();
            }
            return stat;
        }

        /// <summary>The last <paramref name="count"/> days, oldest first, today last.</summary>
        public DayStat[] LastDays(int count)
        {
            var today = DateTime.Today;
            return Enumerable.Range(0, count).Select(i => Day(today.AddDays(i - count + 1))).ToArray();
        }

        public void Add(int value)
        {
            var now = DateTime.Now;
            var e = new Entry { At = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond)), Value = value };

            // Save first: if the disk says no, the number on screen must not change.
            var text = new StringBuilder();
            if (!File.Exists(file)) text.AppendLine(header);
            else if (!Files.EndsWithNewLine(file)) text.AppendLine();
            text.AppendLine(Format(e));
            File.AppendAllText(file, text.ToString());

            Remember(e);
        }

        /// <summary>Takes back the latest set of today. Returns its value, or 0 if there was none.</summary>
        public int UndoToday()
        {
            if (!byDay.TryGetValue(DateTime.Today, out var list) || list.Count == 0) return 0;
            var last = list[list.Count - 1];

            var lines = Files.ReadLines(file).ToList();
            int at = lines.FindLastIndex(l => TryParse(l, out var e) && e.At == last.At && e.Value == last.Value);
            if (at >= 0)
            {
                lines.RemoveAt(at);
                Files.Rewrite(file, lines);
            }

            list.RemoveAt(list.Count - 1);
            if (list.Count == 0) byDay.Remove(DateTime.Today);
            return last.Value;
        }

        void Remember(Entry e)
        {
            if (!byDay.TryGetValue(e.At.Date, out var list)) byDay[e.At.Date] = list = new List<Entry>();
            list.Add(e);
        }

        static string Format(Entry e) =>
            e.At.ToString(TimeFormat, CultureInfo.InvariantCulture) + "," + e.Value.ToString(CultureInfo.InvariantCulture);

        static bool TryParse(string line, out Entry e)
        {
            e = default;
            // Excel may save the file back with ';' and local dates, so accept those as well.
            int cut = Math.Max(line.LastIndexOf(','), line.LastIndexOf(';'));
            if (cut <= 0) return false;
            var time = line.Substring(0, cut).Trim().Trim('"');
            if (!int.TryParse(line.Substring(cut + 1).Trim().Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out e.Value)) return false;
            if (e.Value < 1 || e.Value > MaxValue) return false;
            return DateTime.TryParseExact(time, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out e.At)
                || DateTime.TryParse(time, CultureInfo.CurrentCulture, DateTimeStyles.None, out e.At);
        }
    }

    /// <summary>
    /// Window position, last choices and the chosen history folder. If they get lost the app
    /// simply asks for the folder again; the history itself is not in here.
    /// </summary>
    class Settings
    {
        readonly string file;
        readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public Settings(string file)
        {
            this.file = file;
            if (!File.Exists(file)) return;
            foreach (var line in Files.ReadLines(file))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) values[line.Substring(0, eq)] = line.Substring(eq + 1);
            }
        }

        public string Get(string key, string fallback) => values.TryGetValue(key, out var v) ? v : fallback;

        public double GetNumber(string key, double fallback) =>
            values.TryGetValue(key, out var v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : fallback;

        public void Set(string key, string value) => values[key] = value;

        public void Set(string key, double value) => values[key] = value.ToString("0.##", CultureInfo.InvariantCulture);

        public void Save()
        {
            try { Files.Rewrite(file, values.Select(kv => kv.Key + "=" + kv.Value)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    static class Files
    {
        public static IEnumerable<string> ReadLines(string path)
        {
            // Shared read, so an open Excel window does not lock us out.
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s))
            {
                string line;
                while ((line = r.ReadLine()) != null) yield return line;
            }
        }

        public static bool EndsWithNewLine(string path)
        {
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (s.Length == 0) return true;
                s.Seek(-1, SeekOrigin.End);
                return s.ReadByte() == '\n';
            }
        }

        /// <summary>Writes a complete new copy next to the file, then swaps it in.</summary>
        public static void Rewrite(string path, IEnumerable<string> lines)
        {
            var temp = path + ".tmp";
            File.WriteAllLines(temp, lines);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
