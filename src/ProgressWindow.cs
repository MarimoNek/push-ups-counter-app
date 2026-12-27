using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace PushUps
{
    /// <summary>The diagrams: one day set by set, then totals and best sets over time.</summary>
    class ProgressWindow : FlatWindow
    {
        static readonly (string Name, int Days)[] Ranges = { ("Week", 7), ("Month", 30), ("3 months", 90) };

        readonly Settings settings;
        readonly Tabs rangeTabs = new Tabs((Ranges[0].Name, 60), (Ranges[1].Name, 60), (Ranges[2].Name, 76));
        readonly TextBlock totalsTitle = Theme.Text("", 14.5, Theme.Ink, true);
        readonly TextBlock bestTitle = Theme.Text("", 14.5, Theme.Ink, true);
        readonly TextBlock dayName = Theme.Text("", 13, Theme.Muted);
        readonly TextBlock dayTotal = Theme.Text("", 40, Theme.Ink, true);
        readonly TextBlock dayNote = Theme.Text("", 13, Theme.Muted);
        readonly TextBlock totalsNote = Theme.Text("", 12.5, Theme.Muted);
        readonly TextBlock bestNote = Theme.Text("", 12.5, Theme.Muted);
        readonly SetsChart sets = new SetsChart();
        readonly TotalsChart totals = new TotalsChart();
        readonly BestSetChart best = new BestSetChart();

        Exercise exercise;
        DayStat[] days = new DayStat[0];
        int range;
        int picked = -1;  // the day that stays selected
        int pointed = -1; // the day under the pointer, for as long as it is there

        /// <summary>Closing normally only hides this window, so it opens again instantly.</summary>
        public bool Exiting;

        public ProgressWindow(Settings settings)
        {
            this.settings = settings;
            Title = "Progress";
            Width = 408;
            Height = 542;
            ShowInTaskbar = false;
            range = Math.Max(0, Math.Min(Ranges.Length - 1, (int)settings.GetNumber("range", 1)));
            rangeTabs.Margin = new Thickness(-10, 0, 0, 0);
            rangeTabs.Select(range);
            rangeTabs.Picked += PickRange;

            var close = new FlatButton("Close progress", Icons.Make(Icons.Close, Theme.Muted, 1.5), 26, 26, 5, Theme.Clear, Theme.Soft)
            { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -9, 0) };
            close.Click += (s, e) => Hide();

            dayTotal.FontFamily = Theme.NumberFont;
            dayTotal.Margin = new Thickness(0, -3, 8, 0);
            TextOptions.SetTextFormattingMode(dayTotal, TextFormattingMode.Ideal);
            dayNote.VerticalAlignment = VerticalAlignment.Bottom;
            dayNote.Margin = new Thickness(0, 0, 0, 9);

            Content = new StackPanel
            {
                Margin = new Thickness(18, 10, 18, 0),
                Children =
                {
                    new Grid { Children = { rangeTabs, close } },
                    Spaced(dayName, 14),
                    new StackPanel { Orientation = Orientation.Horizontal, Children = { dayTotal, dayNote } },
                    sets,
                    Spaced(Heading(totalsTitle, totalsNote), 20),
                    totals,
                    Spaced(Heading(bestTitle, bestNote), 16),
                    best,
                }
            };

            foreach (var chart in new DaysChart[] { totals, best })
            {
                chart.Pointed += day => { if (pointed != day) { pointed = day; ShowDay(true); } };
                chart.Picked += day => { picked = day; ShowDay(true); };
            }
            AutomationProperties.SetName(sets, "Selected day");
        }

        static FrameworkElement Spaced(FrameworkElement e, double above)
        {
            e.Margin = new Thickness(0, above, 0, 0);
            return e;
        }

        static FrameworkElement Heading(TextBlock title, TextBlock note)
        {
            note.HorizontalAlignment = HorizontalAlignment.Right;
            return new Grid { Children = { title, note } };
        }

        // ---------- data ----------

        void PickRange(int i)
        {
            if (i == range) return;
            range = i;
            settings.Set("range", i);
            rangeTabs.Select(i);
            Load(false, true);
        }

        /// <summary>Shows another exercise, right away if this window is open.</summary>
        public void Switch(Exercise next)
        {
            exercise = next;
            sets.Exercise = totals.Exercise = best.Exercise = next;
            totalsTitle.Text = next.TotalsTitle;
            bestTitle.Text = next.BestTitle;
            AutomationProperties.SetName(totals, next.TotalsTitle);
            AutomationProperties.SetName(best, next.BestTitle);
            if (IsVisible) Load(false, true);
        }

        /// <summary>A set was added or removed while this window exists.</summary>
        public void Update()
        {
            if (IsVisible) Load(true, true);
        }

        void Load(bool live, bool animate)
        {
            days = exercise.History.LastDays(Ranges[range].Days);
            picked = -1; // back to today, which is where new sets land
            pointed = -1;
            totals.Show(days, live, animate);
            best.Show(days, live, animate);

            int top = days.Max(d => d.Total);
            totalsNote.Text = top == 0 ? "" : "Best day " + exercise.Format(top);
            bestNote.Text = DescribeProgress();
            ShowDay(animate);
        }

        string DescribeProgress()
        {
            var trained = days.Where(d => d.Best > 0).ToArray();
            if (trained.Length == 0) return "";
            if (trained.Length == 1) return "The line starts on your second day";
            int change = trained[trained.Length - 1].Best - trained[0].Best;
            string since = trained[0].Date.ToString("d MMM", Theme.Words);
            if (change == 0) return "Same as on " + since;
            return (change > 0 ? "Up " : "Down ") + exercise.FormatChange(Math.Abs(change)) + " since " + since;
        }

        void ShowDay(bool animate)
        {
            int i = pointed >= 0 ? pointed : picked >= 0 ? picked : days.Length - 1;
            if (i >= days.Length) return;
            var day = days[i];
            totals.Mark(i);
            best.Mark(i);
            sets.Show(day.Sets, exercise.History.Record, animate);

            string date = day.Date.ToString("dddd d MMMM", Theme.Words);
            dayName.Text = i == days.Length - 1 ? "Today, " + date : date;
            dayTotal.Text = exercise.Format(day.Total);
            dayNote.Text = exercise.DescribeDay(day);
        }

        // ---------- window ----------

        /// <summary>Opens next to the small window, on whichever side has room.</summary>
        public void OpenBeside(IntPtr anchor, Exercise shown)
        {
            var me = new WindowInteropHelper(this).EnsureHandle();
            Native.GetWindowRect(anchor, out var a);
            var work = Native.WorkArea(Native.MonitorFromWindow(anchor, 2));
            double scale = Native.GetDpiForWindow(anchor) / 96.0;
            int w = (int)(Width * scale), h = (int)(Height * scale), gap = (int)(8 * scale);

            int x = Math.Max(work.Left + gap, Math.Min(a.Right - w, work.Right - w - gap)), y;
            if (a.Top - gap - h >= work.Top) y = a.Top - gap - h;
            else if (a.Bottom + gap + h <= work.Bottom) y = a.Bottom + gap;
            else
            {
                // No room above or below: go to the left or right instead.
                y = Math.Max(work.Top + gap, Math.Min(a.Top, work.Bottom - h - gap));
                x = a.Left - gap - w >= work.Left ? a.Left - gap - w : Math.Min(a.Right + gap, work.Right - w - gap);
            }
            Native.SetWindowPos(me, IntPtr.Zero, x, y, 0, 0, Native.MoveOnly);

            Switch(shown);
            Load(false, true);
            Show();
            Activate();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (Exiting) return;
            e.Cancel = true;
            Hide();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            int now = picked >= 0 ? picked : days.Length - 1;
            if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            else if (e.Key == Key.Left && now > 0) { picked = now - 1; pointed = -1; ShowDay(true); e.Handled = true; }
            else if (e.Key == Key.Right && now < days.Length - 1) { picked = now + 1; pointed = -1; ShowDay(true); e.Handled = true; }
            base.OnPreviewKeyDown(e);
        }
    }
}
