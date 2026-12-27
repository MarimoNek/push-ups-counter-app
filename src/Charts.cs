using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PushUps
{
    /// <summary>
    /// Draws straight to the screen and slides from the old values to the new ones.
    /// Values are stored as heights from 0 to 1, so old and new can always be blended.
    /// </summary>
    abstract class Chart : FrameworkElement
    {
        static readonly DependencyProperty BlendProperty = DependencyProperty.Register("Blend", typeof(double), typeof(Chart),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        static readonly Typeface Regular = new Typeface(Theme.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Typeface Strong = new Typeface(Theme.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        protected static readonly Pen GridPen = FrozenPen(Theme.Grid, 1);

        double[] from = new double[0];
        double[] to = new double[0];

        protected Chart()
        {
            UseLayoutRounding = true;
        }

        /// <summary>Decides how values are written and which grid lines count as round.</summary>
        public Exercise Exercise;

        protected int Length => to.Length;

        protected double HeightAt(int i)
        {
            double a = i < from.Length ? from[i] : 0, t = (double)GetValue(BlendProperty);
            return a + (to[i] - a) * t;
        }

        /// <param name="continueFrom">True to slide on from what is showing, false to grow from the floor.</param>
        protected void SlideTo(double[] target, bool continueFrom, int ms)
        {
            from = continueFrom ? Enumerable.Range(0, to.Length).Select(HeightAt).ToArray() : new double[target.Length];
            to = target;
            Motion.To(this, BlendProperty, 1, ms, 0);
            InvalidateVisual();
        }

        protected FormattedText Text(string s, double size, Brush brush, bool strong = false) =>
            new FormattedText(s, Theme.Words, FlowDirection.LeftToRight, strong ? Strong : Regular, size, brush,
                null, TextFormattingMode.Display, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        protected static void DrawCentered(DrawingContext dc, FormattedText t, double x, double y, double min, double max) =>
            dc.DrawText(t, new Point(Math.Max(min, Math.Min(x - t.Width / 2, max - t.Width)), y));

        /// <summary>A column with a rounded top that stands flat on the floor.</summary>
        protected static void DrawColumn(DrawingContext dc, Brush brush, double x, double floor, double w, double h)
        {
            if (h < 0.5) return;
            double r = Math.Min(Math.Min(4, w / 2), h);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x, floor), true, true);
                c.LineTo(new Point(x, floor - h + r), false, false);
                c.ArcTo(new Point(x + r, floor - h), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                c.LineTo(new Point(x + w - r, floor - h), false, false);
                c.ArcTo(new Point(x + w, floor - h + r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                c.LineTo(new Point(x + w, floor), false, false);
            }
            g.Freeze();
            dc.DrawGeometry(brush, null, g);
        }

        /// <summary>A hairline that lands exactly on one row or column of pixels.</summary>
        protected void DrawHairline(DrawingContext dc, Point a, Point b)
        {
            double half = GridPen.Thickness / 2;
            var g = new GuidelineSet(new[] { a.X - half, a.X + half }, new[] { a.Y - half, a.Y + half });
            dc.PushGuidelineSet(g);
            dc.DrawLine(GridPen, a, b);
            dc.Pop();
        }

        protected static Pen FrozenPen(Brush brush, double thickness)
        {
            var p = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            return p;
        }
    }

    /// <summary>One column per set of a single day. Full height is your best set ever.</summary>
    class SetsChart : Chart
    {
        const double LabelRoom = 17;
        int[] sets = new int[0];

        public SetsChart() { Height = 66; }

        public void Show(int[] values, int record, bool animate)
        {
            sets = values;
            SlideTo(values.Select(v => record == 0 ? 0 : (double)v / record).ToArray(), true, animate ? 260 : 0);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double floor = ActualHeight - 0.5;
            if (sets.Length > 0)
            {
                var labels = sets.Select(v => Text(Exercise.Format(v), 12, Theme.Ink)).ToArray();
                double widest = labels.Max(t => t.Width);
                double slot = Math.Min(Math.Max(30, widest + 8), ActualWidth / sets.Length);
                double w = Math.Min(24, Math.Max(1, slot - (slot >= 12 ? 6 : 1)));
                int best = Array.IndexOf(sets, sets.Max());
                for (int i = 0; i < sets.Length; i++)
                {
                    double h = HeightAt(i) * (floor - LabelRoom);
                    DrawColumn(dc, Theme.Accent, i * slot, floor, w, h);
                    // Few sets: each one gets its number. Many: only the best one does.
                    if (slot >= widest + 4 || i == best)
                        DrawCentered(dc, labels[i], i * slot + w / 2, floor - h - labels[i].Height - 1, 0, ActualWidth);
                }
            }
            DrawHairline(dc, new Point(0, floor), new Point(ActualWidth, floor));
        }
    }

    /// <summary>Shared by the two day-by-day charts: same scale of days, same pointer.</summary>
    abstract class DaysChart : Chart
    {
        protected const double Gutter = 30, TopRoom = 23, BottomRoom = 18;

        protected DayStat[] Days = new DayStat[0];
        protected int Marked = -1;
        double axisLow, axisStep;
        int axisTicks;

        /// <summary>Day under the pointer, or -1 when it leaves.</summary>
        public event Action<int> Pointed;
        public event Action<int> Picked;

        protected double Floor => ActualHeight - BottomRoom;
        protected double PlotHeight => Floor - TopRoom;
        protected double Slot => Days.Length == 0 ? 1 : (ActualWidth - Gutter) / Days.Length;
        protected double CenterOf(int day) => Gutter + (day + 0.5) * Slot;

        protected abstract int ValueOf(DayStat day);
        protected abstract void PickAxis(int[] values, out double low, out double step, out int ticks);
        protected abstract void DrawData(DrawingContext dc);

        public virtual void Show(DayStat[] days, bool live, bool animate)
        {
            bool sameDays = live && days.Length == Days.Length && days[0].Date == Days[0].Date;
            Days = days;
            var values = days.Select(ValueOf).ToArray();
            PickAxis(values.Where(v => v > 0).DefaultIfEmpty(0).ToArray(), out axisLow, out axisStep, out axisTicks);
            double span = axisStep * axisTicks;
            SlideTo(values.Select(v => v == 0 ? 0 : (v - axisLow) / span).ToArray(), sameDays, animate ? 480 : 0);
        }

        public void Mark(int day)
        {
            if (Marked == day) return;
            Marked = day;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            // An invisible sheet, so the whole chart reacts to the pointer and not just the ink.
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (Days.Length == 0) return;

            for (int i = 0; i <= axisTicks; i++)
            {
                double y = Math.Round(Floor - PlotHeight * i / axisTicks) + 0.5;
                DrawHairline(dc, new Point(Gutter, y), new Point(ActualWidth, y));
                var t = Text(Exercise.Format((int)(axisLow + axisStep * i)), 11, Theme.Muted);
                dc.DrawText(t, new Point(Gutter - 7 - t.Width, y - t.Height / 2));
            }

            DrawData(dc);
            DrawDates(dc);
        }

        void DrawDates(DrawingContext dc)
        {
            int n = Days.Length;
            int step = n <= 7 ? 1 : n <= 31 ? 7 : 28;
            for (int i = n - 1; i >= 0; i -= step)
            {
                bool today = i == n - 1;
                var t = Text(today ? "Today" : Days[i].Date.ToString(n <= 7 ? "ddd" : "d MMM", Theme.Words), 11, Theme.Muted);
                if (!today && CenterOf(i) - t.Width / 2 < Gutter - 6) break;
                DrawCentered(dc, t, CenterOf(i), Floor + 4, 0, ActualWidth);
            }
        }

        int DayAt(Point p)
        {
            if (Days.Length == 0) return -1;
            return Math.Max(0, Math.Min(Days.Length - 1, (int)Math.Floor((p.X - Gutter) / Slot)));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.LeftButton == MouseButtonState.Released) Pointed?.Invoke(DayAt(e.GetPosition(this)));
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            Pointed?.Invoke(-1);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Picked?.Invoke(DayAt(e.GetPosition(this)));
            e.Handled = true; // picks a day instead of dragging the window
        }
    }

    /// <summary>Everything you did on each day, added up.</summary>
    class TotalsChart : DaysChart
    {
        public TotalsChart() { Height = 131; }

        protected override int ValueOf(DayStat day) => day.Total;

        protected override void PickAxis(int[] values, out double low, out double step, out int ticks)
        {
            low = 0; // bars always start at zero
            ticks = 2;
            step = Exercise.AxisTop(values.Max()) / 2;
        }

        protected override void DrawData(DrawingContext dc)
        {
            double gap = Slot > 8 ? Math.Max(2, Slot * 0.28) : Math.Min(2, Slot * 0.3);
            double w = Math.Min(24, Slot - gap);
            for (int i = 0; i < Days.Length; i++)
            {
                if (Days[i].Total == 0) continue;
                double h = HeightAt(i) * PlotHeight, x = CenterOf(i) - w / 2;
                DrawColumn(dc, i == Marked ? Theme.Accent : Theme.Bar, x, Floor, w, h);
                if (i == Marked || Days.Length <= 7)
                {
                    var t = Text(Exercise.Format(Days[i].Total), 12, Theme.Ink, i == Marked);
                    DrawCentered(dc, t, CenterOf(i), Floor - h - t.Height - 2, 0, ActualWidth);
                }
            }
        }
    }

    /// <summary>The biggest single set of each training day, joined into one line.</summary>
    class BestSetChart : DaysChart
    {
        static readonly DependencyProperty RevealProperty = DependencyProperty.Register("Reveal", typeof(double), typeof(BestSetChart),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Pen LinePen = FrozenPen(Theme.Bar, 2);

        public BestSetChart() { Height = 127; }

        protected override int ValueOf(DayStat day) => day.Best;

        protected override void PickAxis(int[] values, out double low, out double step, out int ticks)
        {
            ticks = 3;
            int min = values.Min(), max = values.Max();
            foreach (int s in Exercise.AxisSteps)
            {
                low = Math.Max(0, (min - 1) / s * s);
                step = s;
                if (low + s * ticks >= max) return;
            }
            low = 0;
            step = Exercise.AxisSteps.Last();
        }

        public override void Show(DayStat[] days, bool live, bool animate)
        {
            base.Show(days, live, animate && live);
            if (!live) Motion.To(this, RevealProperty, 1, animate ? 620 : 0, 0);
        }

        protected override void DrawData(DrawingContext dc)
        {
            var points = Enumerable.Range(0, Days.Length).Where(i => Days[i].Best > 0)
                .Select(i => new { Day = i, At = new Point(CenterOf(i), Floor - HeightAt(i) * PlotHeight) }).ToArray();

            if (points.Length == 0) return;
            if (Marked >= 0 && Marked < Days.Length)
            {
                // The pointer line stops at the dot, so it never runs through the number above it.
                double top = Days[Marked].Best > 0 ? Floor - HeightAt(Marked) * PlotHeight : TopRoom;
                DrawHairline(dc, new Point(CenterOf(Marked), top), new Point(CenterOf(Marked), Floor));
            }

            double shown = Gutter + (ActualWidth - Gutter) * (double)GetValue(RevealProperty);
            dc.PushClip(new RectangleGeometry(new Rect(0, -10, shown + 8, ActualHeight + 10)));

            if (points.Length > 1)
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(points[0].At, false, false);
                    c.PolyLineTo(points.Skip(1).Select(p => p.At).ToArray(), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, LinePen, g);
            }

            // Small dots show which days you trained, as long as there is room for them.
            if (Days.Length <= 31)
                foreach (var p in points) dc.DrawEllipse(Theme.Bar, null, p.At, 3, 3);

            // One number only: the marked day, or else the latest one.
            var named = points.FirstOrDefault(p => p.Day == Marked) ?? points[points.Length - 1];
            dc.DrawEllipse(Theme.Surface, null, named.At, 6.5, 6.5);
            dc.DrawEllipse(named.Day == Marked ? Theme.Accent : Theme.Bar, null, named.At, 4.5, 4.5);
            var t = Text(Exercise.Format(Days[named.Day].Best), 12, Theme.Ink, true);
            double y = named.At.Y - t.Height - 7;
            DrawCentered(dc, t, named.At.X, y, 0, ActualWidth);
            dc.Pop();
        }
    }
}
