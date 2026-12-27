using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace PushUps
{
    /// <summary>Quiet charcoal with one coral accent: the add button and the day you are looking at.</summary>
    static class Theme
    {
        public static readonly Color SurfaceColor = Rgb(0x232427);
        public static readonly Color WellColor = Rgb(0x17181A);
        public static readonly Color EdgeColor = Rgb(0x3C3E43);
        public static readonly Color FocusColor = Rgb(0x7C8089);
        public static readonly Color AccentColor = Rgb(0xFF8064);
        public static readonly Color AccentHoverColor = Rgb(0xFF9B84);
        public static readonly Color Clear = Color.FromArgb(0, 255, 255, 255);
        public static readonly Color Soft = Color.FromArgb(0x1A, 255, 255, 255);
        public static readonly Color SoftHover = Color.FromArgb(0x2E, 255, 255, 255);

        public static readonly Brush Surface = Solid(SurfaceColor);
        public static readonly Brush Ink = Solid(Rgb(0xF6F6F7));
        public static readonly Brush Muted = Solid(Rgb(0xA3A7AF));
        public static readonly Brush Bar = Solid(Rgb(0x767A83));
        public static readonly Brush Accent = Solid(AccentColor);
        public static readonly Brush Grid = Solid(Color.FromArgb(0x1C, 255, 255, 255));

        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily NumberFont = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly CultureInfo Words = CultureInfo.GetCultureInfo("en-GB");

        static Color Rgb(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);

        static Brush Solid(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static TextBlock Text(string text, double size, Brush brush, bool strong = false) => new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
        };

        public static string Count(int n, string one, string many) => n.ToString("#,0", Words) + " " + (n == 1 ? one : many);
    }

    static class Motion
    {
        public static readonly IEasingFunction Out = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
        public static readonly IEasingFunction InOut = Frozen(new CubicEase { EasingMode = EasingMode.EaseInOut });

        /// <summary>Follows the Windows setting "Animation effects".</summary>
        public static bool On => SystemParameters.ClientAreaAnimation;

        static IEasingFunction Frozen(EasingFunctionBase e) { e.Freeze(); return e; }

        public static void To(IAnimatable target, DependencyProperty property, double to, int ms, double? from = null)
        {
            if (!On || ms <= 0)
            {
                target.BeginAnimation(property, null);
                ((DependencyObject)target).SetValue(property, to);
                return;
            }
            var a = new DoubleAnimation { To = to, From = from, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = Out };
            target.BeginAnimation(property, a, HandoffBehavior.SnapshotAndReplace);
        }

        public static void To(SolidColorBrush brush, Color to, int ms)
        {
            if (!On)
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = to;
                return;
            }
            brush.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation { To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = Out });
        }

        /// <summary>Plays through (time, value) stops and ends on the last one.</summary>
        public static void Play(IAnimatable target, DependencyProperty property, params (int ms, double value)[] stops)
        {
            if (!On) return;
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            foreach (var (ms, value) in stops)
                a.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), InOut));
            target.BeginAnimation(property, a);
        }
    }

    /// <summary>A flat rounded button with a soft hover fade and a small press.</summary>
    class FlatButton : Button
    {
        readonly SolidColorBrush fill;
        readonly ScaleTransform press = new ScaleTransform(1, 1);
        Color rest, hover;

        public FlatButton(string name, UIElement content, double width, double height, double radius, Color rest, Color hover)
        {
            this.rest = rest;
            this.hover = hover;
            fill = new SolidColorBrush(rest);
            OverridesDefaultStyle = true;
            Template = MakeTemplate(radius);
            FocusVisualStyle = MakeFocusStyle(radius);
            Background = fill;
            Content = content;
            Width = width;
            Height = height;
            Cursor = Cursors.Hand;
            RenderTransform = press;
            RenderTransformOrigin = new Point(0.5, 0.5);
            AutomationProperties.SetName(this, name);
        }

        public void Recolor(Color newRest, Color newHover)
        {
            rest = newRest;
            hover = newHover;
            Motion.To(fill, IsMouseOver ? hover : rest, 140);
        }

        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Motion.To(fill, hover, 110); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Motion.To(fill, rest, 200); }

        protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnIsPressedChanged(e);
            double s = IsPressed ? 0.92 : 1;
            Motion.To(press, ScaleTransform.ScaleXProperty, s, IsPressed ? 60 : 160);
            Motion.To(press, ScaleTransform.ScaleYProperty, s, IsPressed ? 60 : 160);
        }

        static ControlTemplate MakeTemplate(double radius)
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            return new ControlTemplate(typeof(Button)) { VisualTree = border };
        }

        static Style MakeFocusStyle(double radius)
        {
            var ring = new FrameworkElementFactory(typeof(Rectangle));
            ring.SetValue(Shape.StrokeProperty, Theme.Ink);
            ring.SetValue(Shape.StrokeThicknessProperty, 1.5);
            ring.SetValue(Rectangle.RadiusXProperty, radius);
            ring.SetValue(Rectangle.RadiusYProperty, radius);
            var style = new Style(typeof(Control));
            style.Setters.Add(new Setter(TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = ring }));
            return style;
        }
    }

    /// <summary>A row of text tabs with one of them selected.</summary>
    class Tabs : StackPanel
    {
        readonly FlatButton[] buttons;

        public event Action<int> Picked;

        public Tabs(params (string Name, double Width)[] tabs)
        {
            Orientation = Orientation.Horizontal;
            HorizontalAlignment = HorizontalAlignment.Left;
            buttons = new FlatButton[tabs.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                buttons[i] = new FlatButton(tabs[i].Name, Theme.Text(tabs[i].Name, 12.5, Theme.Muted), tabs[i].Width, 26, 6, Theme.Clear, Theme.Soft);
                buttons[i].Click += (s, e) => Picked?.Invoke(index);
                Children.Add(buttons[i]);
            }
        }

        public void Select(int index)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = i == index;
                buttons[i].Recolor(on ? Theme.SoftHover : Theme.Clear, on ? Theme.SoftHover : Theme.Soft);
                ((TextBlock)buttons[i].Content).Foreground = on ? Theme.Ink : Theme.Muted;
                AutomationProperties.SetItemStatus(buttons[i], on ? "Selected" : "");
            }
        }
    }

    static class Icons
    {
        public const string Plus = "M8,2.5 V13.5 M2.5,8 H13.5";
        public const string Play = "M5.6,3.4 L12.4,8 L5.6,12.6 Z";
        public const string Stop = "M4.6,4.6 H11.4 V11.4 H4.6 Z";
        public const string Chart = "M3,13.5 V9.5 M8,13.5 V2.5 M13,13.5 V6";
        public const string Minimize = "M4,8 H12";
        public const string Close = "M4.5,4.5 L11.5,11.5 M11.5,4.5 L4.5,11.5";
        public const string Undo = "M6.2,3.4 L3,6.4 L6.2,9.4 M3.4,6.4 H9.8 A3.2,3.2 0 0 1 9.8,12.8 H7";
        public const string Pin = "M5.6,2.8 H10.4 M6.6,2.8 V6.8 L4.6,9.4 H11.4 L9.4,6.8 V2.8 M8,9.4 V13.4";

        public static Path Make(string data, Brush brush, double thickness, double size = 16) => new Path
        {
            Data = Geometry.Parse(data),
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 16,
            Height = 16,
            LayoutTransform = size == 16 ? null : new ScaleTransform(size / 16, size / 16),
        };
    }

    /// <summary>
    /// Shared base for both windows: no title bar, but still a real Windows window, so it keeps
    /// the system's rounded corners, shadow and open/minimise animations.
    /// </summary>
    class FlatWindow : Window
    {
        public FlatWindow()
        {
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Theme.Surface;
            FontFamily = Theme.Font;
            Foreground = Theme.Ink;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(0),
                GlassFrameThickness = new Thickness(0, 0, 0, 1),
                UseAeroCaptionButtons = false,
            });
        }

        protected IntPtr Handle => new WindowInteropHelper(this).Handle;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            HwndSource.FromHwnd(Handle).CompositionTarget.BackgroundColor = Theme.SurfaceColor;
            int round = 2;
            Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); // corner preference, ignored on Windows 10
            var c = Theme.EdgeColor;
            int edge = c.R | c.G << 8 | c.B << 16;
            Native.DwmSetWindowAttribute(Handle, 34, ref edge, 4); // border colour
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
                OnDragged();
            }
        }

        protected virtual void OnDragged() { }

        /// <summary>Opening the app a second time brings the first window forward.</summary>
        public void BringUp()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO { public int Size; public RECT Monitor, Work; public int Flags; }

        [DllImport("d3d9.dll")] public static extern IntPtr Direct3DCreate9(uint sdkVersion);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r, int flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO info);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);

        public const uint MoveOnly = 0x0001 | 0x0004 | 0x0010; // no size, no z-order, no activate

        public static RECT WorkArea(IntPtr monitor)
        {
            var info = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfo(monitor, ref info);
            return info.Work;
        }
    }
}
