using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Shape = System.Windows.Shapes.Path;

namespace PushUps
{
    /// <summary>The big number. It counts to its new value and does a push-up when a set lands.</summary>
    class Counter : TextBlock
    {
        const double FullSize = 44, FullRoom = 77, ShrunkRoom = 68;

        static readonly DependencyProperty ShownProperty = DependencyProperty.Register("Shown", typeof(double), typeof(Counter),
            new PropertyMetadata(0.0, (d, e) => ((Counter)d).Write()));

        readonly ScaleTransform body = new ScaleTransform(1, 1);
        Func<int, string> format = v => v.ToString();

        public Counter()
        {
            FontFamily = Theme.NumberFont;
            FontWeight = FontWeights.SemiBold;
            RenderTransform = body;
            RenderTransformOrigin = new Point(0, 0.82); // the baseline is the floor
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        }

        public void Show(int value, Func<int, string> newFormat, bool animate)
        {
            format = newFormat;
            FontSize = SizeFor(format(value));
            Motion.To(this, ShownProperty, value, animate ? 480 : 0);
            Write();
        }

        public void PushUp() =>
            Motion.Play(body, ScaleTransform.ScaleYProperty, (0, 1), (130, 0.72), (330, 1.06), (450, 1));

        void Write() => Text = format((int)Math.Round((double)GetValue(ShownProperty)));

        /// <summary>Full size while it fits, then just small enough to stay clear of the field.</summary>
        double SizeFor(string text)
        {
            // Measured with zeros, so the size does not wobble from one digit to the next.
            var zeros = new string(text.Select(c => char.IsDigit(c) ? '0' : c).ToArray());
            var face = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
            double width = new FormattedText(zeros, Theme.Words, FlowDirection.LeftToRight, face, FullSize, Theme.Ink, 1).Width;
            return width <= FullRoom ? FullSize : Math.Floor(FullSize * ShrunkRoom / width);
        }
    }

    class MiniWindow : FlatWindow
    {
        readonly Settings settings;
        readonly Exercise[] exercises;
        readonly Tabs tabs;
        readonly Counter total = new Counter { VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock status = Theme.Text("", 12.5, Theme.Muted);
        readonly TextBlock hint = Theme.Text("", 15, Theme.Muted);
        readonly TextBox input;
        readonly Border well;
        readonly SolidColorBrush wellEdge = new SolidColorBrush(Theme.EdgeColor);
        readonly TranslateTransform shake = new TranslateTransform();
        readonly FlatButton undo, pin, act;
        readonly Shape plus = Icons.Make(Icons.Plus, Theme.Surface, 2.4);
        readonly Shape play = Icons.Make(Icons.Play, Theme.Surface, 2);
        readonly Shape stop = Icons.Make(Icons.Stop, Theme.Surface, 2);
        readonly DispatcherTimer messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
        readonly DispatcherTimer dayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };

        // The hold timer. The watch keeps the time; the ticker only redraws it.
        readonly Stopwatch watch = new Stopwatch();
        readonly DispatcherTimer ticker = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };

        ProgressWindow progress;
        Exercise exercise;
        DateTime shownDay;

        public MiniWindow(Settings settings, params Exercise[] exercises)
        {
            this.settings = settings;
            this.exercises = exercises;
            Width = 268;
            Height = 118;

            // Top row: which exercise, then the window buttons.
            tabs = new Tabs((exercises[0].Name, 66), (exercises[1].Name, 90));
            tabs.Picked += i => { Pick(i, true); input.Focus(); };
            pin = Small("Keep on top", Icons.Pin);
            pin.Click += (s, e) => SetPinned(!Topmost);
            var minimize = Small("Minimise", Icons.Minimize);
            minimize.Click += (s, e) => WindowState = WindowState.Minimized;
            var close = Small("Close", Icons.Close);
            close.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { pin, minimize, close } };
            var top = new Grid { Height = 26, Margin = new Thickness(7, 7, 7, 0), VerticalAlignment = VerticalAlignment.Top, Children = { tabs, buttons } };

            // Middle row: the total, then type, add, chart.
            input = MakeInput();
            input.TextChanged += (s, e) => ShowAction();
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.IsHitTestVisible = false;
            well = new Border
            {
                Width = 58,
                Height = 36,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Theme.WellColor),
                BorderBrush = wellEdge,
                BorderThickness = new Thickness(1.5),
                RenderTransform = shake,
                Cursor = Cursors.IBeam,
                Child = new Grid { Children = { hint, input } },
            };
            well.MouseLeftButtonDown += (s, e) => { input.Focus(); e.Handled = true; };
            input.GotKeyboardFocus += (s, e) => Motion.To(wellEdge, Theme.FocusColor, 140);
            input.LostKeyboardFocus += (s, e) => Motion.To(wellEdge, Theme.EdgeColor, 200);

            play.Fill = stop.Fill = Theme.Surface;
            act = new FlatButton("", plus, 44, 36, 6, Theme.AccentColor, Theme.AccentHoverColor) { Margin = new Thickness(6, 0, 0, 0) };
            act.Click += (s, e) => Act();
            var chart = new FlatButton("Progress", Icons.Make(Icons.Chart, Theme.Ink, 2.6), 44, 36, 6, Theme.Soft, Theme.SoftHover)
            { Margin = new Thickness(6, 0, 0, 0), ToolTip = "Progress" };
            chart.Click += (s, e) => ToggleProgress();

            var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Children = { well, act, chart } };
            var middle = new Grid { Height = 54, Margin = new Thickness(14, 34, 14, 0), VerticalAlignment = VerticalAlignment.Top, Children = { total, controls } };

            // Bottom row: what today looks like.
            undo = Small("Undo", Icons.Undo);
            undo.Margin = new Thickness(4, 0, 0, 0);
            undo.Click += (s, e) => Undo();
            var bottom = new StackPanel { Orientation = Orientation.Horizontal, Height = 24, Margin = new Thickness(14, 0, 14, 7), VerticalAlignment = VerticalAlignment.Bottom, Children = { status, undo } };

            Content = new Grid { Children = { top, middle, bottom } };

            messageTimer.Tick += (s, e) => { messageTimer.Stop(); ShowStatus(); };
            ticker.Tick += (s, e) => ShowTime();
            dayTimer.Tick += (s, e) => CheckDay();
            dayTimer.Start();
            Activated += (s, e) => { CheckDay(); input.Focus(); };

            SetPinned(settings.Get("pinned", "1") == "1");
            RestorePosition();
            Pick((int)settings.GetNumber("exercise", 0), false);
        }

        bool Timing => watch.IsRunning;

        static FlatButton Small(string name, string icon) =>
            new FlatButton(name, Icons.Make(icon, Theme.Muted, 1.5), 26, 24, 5, Theme.Clear, Theme.Soft) { ToolTip = name };

        TextBox MakeInput()
        {
            var host = new FrameworkElementFactory(typeof(Border), "PART_ContentHost");
            host.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            var box = new TextBox
            {
                OverridesDefaultStyle = true,
                Template = new ControlTemplate(typeof(TextBox)) { VisualTree = host },
                FocusVisualStyle = null,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Ink,
                CaretBrush = Theme.Accent,
                SelectionBrush = Theme.Accent,
                TextAlignment = TextAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            InputMethod.SetIsInputMethodEnabled(box, false);
            box.PreviewTextInput += (s, e) => e.Handled = !CanType(e.Text);
            DataObject.AddPastingHandler(box, (s, e) =>
            {
                if (!(e.DataObject.GetData(DataFormats.UnicodeText) is string text) || !CanType(text.Trim())) e.CancelCommand();
            });
            return box;
        }

        bool CanType(string s) => !Timing && s.Length > 0 && s.All(exercise.Allows);

        // ---------- switching exercise ----------

        void Pick(int index, bool animate)
        {
            index = Math.Max(0, Math.Min(exercises.Length - 1, index));
            if (Timing || exercise == exercises[index]) return;
            exercise = exercises[index];
            tabs.Select(index);
            Title = exercise.Name;
            hint.Text = exercise.FieldHint;
            input.Clear();
            input.MaxLength = exercise.FieldLength;
            AutomationProperties.SetName(input, exercise.Timed ? "Time" : "Reps");
            undo.ToolTip = exercise.UndoLabel;
            AutomationProperties.SetName(undo, exercise.UndoLabel);
            ShowAction();
            Refresh(false);

            if (!animate) return;
            Motion.To(total, OpacityProperty, 1, 260, 0);
            Motion.To(status, OpacityProperty, 1, 260, 0);
            progress?.Switch(exercise);
            settings.Set("exercise", index);
            settings.Save();
        }

        // ---------- actions ----------

        /// <summary>The coral button and Enter: add what is typed, or else run the timer.</summary>
        void Act()
        {
            input.Focus();
            if (Timing) StopTimer();
            else if (exercise.Timed && input.Text.Length == 0) StartTimer();
            else if (exercise.TryRead(input.Text.Trim(), out int value)) Save(value);
            else
            {
                input.Clear();
                Motion.Play(shake, TranslateTransform.XProperty, (0, 0), (50, -5), (120, 5), (190, -3), (250, 2), (310, 0));
            }
        }

        bool Save(int value)
        {
            CheckDay();
            int record = exercise.History.Record;
            if (!Try(() => exercise.History.Add(value))) return false;

            input.Clear();
            total.PushUp();
            Refresh(true);
            if (record > 0 && value > record) Say(exercise.RecordMessage, Theme.Accent);
            return true;
        }

        void Undo()
        {
            input.Focus();
            CheckDay();
            int removed = 0;
            if (!Try(() => removed = exercise.History.UndoToday()) || removed == 0) return;
            Refresh(true);
            Say("Removed " + exercise.Format(removed), Theme.Muted);
        }

        bool Try(Action save)
        {
            try
            {
                save();
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Say("Not saved, file in use", Theme.Accent);
                return false;
            }
        }

        // ---------- hold timer ----------

        void StartTimer()
        {
            watch.Restart();
            ticker.Start();
            total.PushUp();
            ShowTiming();
            ShowTime();
        }

        /// <summary>Saves the hold. Returns false if it could not be saved.</summary>
        bool StopTimer()
        {
            int held = EndTimer();
            if (held < 1)
            {
                Refresh(false);
                Say("Too short to save", Theme.Muted);
                return true;
            }
            if (Save(held)) return true;

            // Never lose a hold: leave it in the field, ready for another try.
            total.Show(exercise.History.Day(shownDay).Total, exercise.Format, false);
            input.Text = held.ToString();
            input.CaretIndex = input.Text.Length;
            return false;
        }

        void CancelTimer()
        {
            EndTimer();
            Refresh(true);
            Say("Hold not saved", Theme.Muted);
        }

        int EndTimer()
        {
            int held = Held;
            watch.Stop();
            ticker.Stop();
            ShowTiming();
            return held;
        }

        int Held => (int)Math.Min(watch.Elapsed.TotalSeconds, Store.MaxValue);

        void ShowTime() => total.Show(Held, exercise.Format, false);

        /// <summary>While the timer runs, only stopping it is on offer.</summary>
        void ShowTiming()
        {
            tabs.IsEnabled = !Timing;
            input.IsReadOnly = Timing;
            Motion.To(tabs, OpacityProperty, Timing ? 0.4 : 1, 180);
            Motion.To(well, OpacityProperty, Timing ? 0.4 : 1, 180);
            ShowAction();
            ShowStatus();
            undo.Visibility = !Timing && exercise.History.Day(shownDay).Sets.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---------- display ----------

        void ShowAction()
        {
            bool empty = input.Text.Length == 0;
            hint.Visibility = empty ? Visibility.Visible : Visibility.Hidden;

            string name = Timing ? "Stop and save" : exercise.Timed && empty ? "Start timer" : exercise.AddLabel;
            act.Content = Timing ? stop : exercise.Timed && empty ? play : plus;
            act.ToolTip = name + " (Enter)";
            AutomationProperties.SetName(act, name);
        }

        void Refresh(bool animate)
        {
            shownDay = DateTime.Today;
            var day = exercise.History.Day(shownDay);
            total.Show(day.Total, exercise.Format, animate);
            undo.Visibility = day.Sets.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            ShowStatus();
            progress?.Update();
        }

        void ShowStatus()
        {
            messageTimer.Stop();
            status.Foreground = Theme.Muted;
            status.Text = Timing ? "Press Enter to stop, Esc to cancel"
                : exercise.DescribeToday(exercise.History.Day(shownDay).Sets.Length);
        }

        void Say(string message, Brush brush)
        {
            status.Text = message;
            status.Foreground = brush;
            Motion.To(status, OpacityProperty, 1, 180, 0);
            messageTimer.Stop();
            messageTimer.Start();
        }

        /// <summary>Starts again from zero when midnight passes while the window is open.</summary>
        void CheckDay()
        {
            if (!Timing && shownDay != DateTime.Today) Refresh(true);
        }

        void ToggleProgress()
        {
            input.Focus();
            if (progress != null && progress.IsVisible)
            {
                progress.Hide();
                return;
            }
            if (progress == null) progress = new ProgressWindow(settings) { Owner = this };
            progress.OpenBeside(Handle, exercise);
        }

        void SetPinned(bool on)
        {
            Topmost = on;
            var icon = (Shape)pin.Content;
            icon.Stroke = on ? Theme.Ink : Theme.Muted;
            icon.Fill = on ? Theme.Ink : null;
            pin.ToolTip = on ? "On top of other windows" : "Keep on top";
            AutomationProperties.SetName(pin, on ? "Stop keeping on top" : "Keep on top");
            settings.Set("pinned", on ? "1" : "0");
        }

        public void BringUp()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        // ---------- keyboard ----------

        protected override void OnPreviewTextInput(TextCompositionEventArgs e)
        {
            // Just start typing: digits always land in the field, whatever has focus.
            if (!input.IsKeyboardFocused && CanType(e.Text) && input.Text.Length < input.MaxLength)
            {
                input.Focus();
                input.Text += e.Text;
                input.CaretIndex = input.Text.Length;
                e.Handled = true;
            }
            base.OnPreviewTextInput(e);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
            if (e.Key == Key.Tab && ctrl)
            {
                Pick((Array.IndexOf(exercises, exercise) + 1) % exercises.Length, true);
                e.Handled = true;
            }
            else if (Timing && e.Key == Key.Escape) { CancelTimer(); e.Handled = true; }
            else if (input.IsKeyboardFocused)
            {
                if (e.Key == Key.Enter) { if (!e.IsRepeat) Act(); e.Handled = true; }
                else if (e.Key == Key.Escape) { input.Clear(); e.Handled = true; }
                else if (e.Key == Key.Space) e.Handled = true;
                else if (e.Key == Key.Z && ctrl && !Timing && input.Text.Length == 0) { Undo(); e.Handled = true; }
            }
            base.OnPreviewKeyDown(e);
        }

        // ---------- position ----------

        void RestorePosition()
        {
            var area = SystemParameters.WorkArea;
            Left = settings.GetNumber("left", area.Right - Width - 24);
            Top = settings.GetNumber("top", area.Bottom - Height - 24);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // The saved spot may be on a screen that is no longer plugged in.
            Native.GetWindowRect(Handle, out var r);
            var work = Native.WorkArea(Native.MonitorFromRect(ref r, 2));
            int x = Math.Max(work.Left, Math.Min(r.Left, work.Right - (r.Right - r.Left)));
            int y = Math.Max(work.Top, Math.Min(r.Top, work.Bottom - (r.Bottom - r.Top)));
            if (x != r.Left || y != r.Top) Native.SetWindowPos(Handle, IntPtr.Zero, x, y, 0, 0, Native.MoveOnly);
        }

        protected override void OnDragged() => SaveState();

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            // Closing in the middle of a hold saves it first, and stays open if that fails.
            if (Timing && !StopTimer())
            {
                e.Cancel = true;
                return;
            }
            if (progress != null) progress.Exiting = true;
            SaveState();
        }

        void SaveState()
        {
            var spot = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (!spot.IsEmpty)
            {
                settings.Set("left", spot.Left);
                settings.Set("top", spot.Top);
            }
            settings.Save();
        }
    }
}
