using System;
using System.IO;
using System.Linq;

namespace PushUps
{
    /// <summary>
    /// Everything that differs between the exercises: how a value is typed, written and named,
    /// and which round numbers its charts use. The windows and charts only know this class.
    /// </summary>
    abstract class Exercise
    {
        public Store History { get; protected set; }

        public string Name { get; protected set; }
        public string FieldHint { get; protected set; }
        public int FieldLength { get; protected set; }
        public string AddLabel { get; protected set; }
        public string UndoLabel { get; protected set; }
        public string RecordMessage { get; protected set; }
        public string TotalsTitle { get; protected set; }
        public string BestTitle { get; protected set; }

        /// <summary>Measured in seconds, so the app offers a timer.</summary>
        public bool Timed { get; protected set; }

        /// <summary>Distances between grid lines that read as round numbers.</summary>
        public int[] AxisSteps { get; protected set; }

        /// <summary>The next round number at or above <paramref name="max"/> whose half is round too.</summary>
        public abstract int AxisTop(int max);

        public abstract string Format(int value);
        public abstract string FormatChange(int value);
        public abstract bool Allows(char typed);
        public abstract bool TryRead(string typed, out int value);
        public abstract string DescribeToday(int sets);
        public abstract string DescribeDay(DayStat day);

        protected static bool IsDigit(char c) => c >= '0' && c <= '9';
    }

    class PushUpExercise : Exercise
    {
        public const string FileName = "pushups.csv";
        static readonly double[] Tops = { 1, 1.2, 1.6, 2, 3, 4, 5, 6, 8, 10 };

        public PushUpExercise(string folder)
        {
            History = new Store(Path.Combine(folder, FileName), "time,reps");
            Name = "Push-ups";
            FieldHint = "reps";
            FieldLength = 4;
            AddLabel = "Add set";
            UndoLabel = "Undo last set";
            RecordMessage = "New best set!";
            TotalsTitle = "Push-ups per day";
            BestTitle = "Best set per day";
            AxisSteps = new[] { 1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000 };
        }

        public override int AxisTop(int max)
        {
            for (double p = 1; ; p *= 10)
                foreach (var m in Tops)
                {
                    double top = Math.Round(m * p, 3);
                    if (top >= Math.Max(4, max) && top % 2 == 0) return (int)top;
                }
        }

        public override string Format(int value) => value.ToString("#,0", Theme.Words);
        public override string FormatChange(int value) => Theme.Count(value, "rep", "reps");
        public override bool Allows(char typed) => IsDigit(typed);
        public override bool TryRead(string typed, out int value) => int.TryParse(typed, out value) && value >= 1;

        public override string DescribeToday(int sets) =>
            sets == 0 ? "No sets yet today" : Theme.Count(sets, "set today", "sets today");

        public override string DescribeDay(DayStat day) =>
            History.IsEmpty ? "Add your first set to get going"
            : day.Total == 0 ? "push-ups"
            : (day.Total == 1 ? "push-up in " : "push-ups in ") + Theme.Count(day.Sets.Length, "set", "sets") + ", best set " + Format(day.Best);
    }

    class HorseStanceExercise : Exercise
    {
        public const string FileName = "horse-stance.csv";
        const int Minute = 60, Hour = 3600;
        static readonly int[] Tops =
        {
            10, 20, 30, Minute, 2 * Minute, 3 * Minute, 4 * Minute, 6 * Minute, 8 * Minute, 10 * Minute, 12 * Minute,
            16 * Minute, 20 * Minute, 30 * Minute, 40 * Minute, Hour, 90 * Minute, 2 * Hour, 3 * Hour, 4 * Hour, 6 * Hour, 12 * Hour,
        };

        public HorseStanceExercise(string folder)
        {
            History = new Store(Path.Combine(folder, FileName), "time,seconds");
            Name = "Horse stance";
            FieldHint = "sec";
            FieldLength = 5;
            AddLabel = "Add hold";
            UndoLabel = "Undo last hold";
            RecordMessage = "New longest hold!";
            TotalsTitle = "Horse stance per day";
            BestTitle = "Longest hold per day";
            Timed = true;
            AxisSteps = new[] { 1, 2, 5, 10, 15, 30, Minute, 2 * Minute, 5 * Minute, 10 * Minute, 20 * Minute, 30 * Minute, Hour };
        }

        public override int AxisTop(int max) =>
            Tops.FirstOrDefault(t => t >= max) is int top && top > 0 ? top : (max / (12 * Hour) + 1) * 12 * Hour;

        /// <summary>0:45, 12:30 or 1:02:05.</summary>
        public override string Format(int value) => value < Hour
            ? value / Minute + ":" + (value % Minute).ToString("00")
            : value / Hour + ":" + (value % Hour / Minute).ToString("00") + ":" + (value % Minute).ToString("00");

        public override string FormatChange(int value) => value < Minute ? value + " sec" : Format(value);

        public override bool Allows(char typed) => IsDigit(typed) || typed == ':';

        /// <summary>Reads plain seconds ("90") or minutes and seconds ("1:30").</summary>
        public override bool TryRead(string typed, out int value)
        {
            value = 0;
            var parts = typed.Split(':');
            if (parts.Length == 1) return int.TryParse(typed, out value) && value >= 1;
            if (parts.Length != 2 || parts[1].Length != 2 || !int.TryParse(parts[1], out int seconds) || seconds >= Minute) return false;
            int minutes = 0;
            if (parts[0].Length > 0 && !int.TryParse(parts[0], out minutes)) return false;
            value = minutes * Minute + seconds;
            return value >= 1;
        }

        public override string DescribeToday(int sets) =>
            sets == 0 ? "No holds yet today" : Theme.Count(sets, "hold today", "holds today");

        public override string DescribeDay(DayStat day) =>
            History.IsEmpty ? "Time your first hold to get going"
            : day.Total == 0 ? "of horse stance"
            : "in " + Theme.Count(day.Sets.Length, "hold", "holds") + ", longest " + Format(day.Best);
    }
}
