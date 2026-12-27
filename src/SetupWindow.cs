using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace PushUps
{
    /// <summary>
    /// Asks where the history should be saved. Shown on the first launch, and again if the
    /// chosen folder has disappeared, for example because a USB stick is not plugged in.
    /// </summary>
    class SetupWindow : FlatWindow
    {
        readonly string missing;
        readonly TextBlock path = Theme.Text("", 13, Theme.Ink);
        readonly TextBlock note = Theme.Text("", 12.5, Theme.Muted);
        readonly TextBlock startLabel = Theme.Text("", 13.5, Theme.Surface, true);
        readonly FlatButton start;

        /// <summary>The folder in the box. It counts as the answer once ShowDialog returns true.</summary>
        public string Folder { get; private set; }

        /// <param name="folder">The folder to start with.</param>
        /// <param name="isMissing">True if that folder was chosen earlier but is not there now.</param>
        public SetupWindow(string folder, bool isMissing)
        {
            missing = isMissing ? folder : null;
            Title = "Push-ups";
            Width = 420;
            Height = isMissing ? 200 : 182;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var heading = Theme.Text(isMissing ? "Your history folder is missing" : "Where should your history be saved?", 16, Theme.Ink, true);
            var close = new FlatButton("Close", Icons.Make(Icons.Close, Theme.Muted, 1.5), 26, 26, 5, Theme.Clear, Theme.Soft)
            { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -9, 0), IsCancel = true };

            var text = Theme.Text(isMissing
                ? "If it is on a USB stick or another drive, connect it and try again. You can also choose a different folder."
                : "Your push-ups and horse stance holds are kept in this folder.", 13, Theme.Muted);
            text.TextWrapping = TextWrapping.Wrap;
            text.Margin = new Thickness(0, 6, 0, 14);

            path.TextTrimming = TextTrimming.CharacterEllipsis;
            path.Margin = new Thickness(11, 0, 11, 0);
            AutomationProperties.SetName(path, "Folder");
            var box = new Border
            {
                Height = 36,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Theme.WellColor),
                BorderBrush = new SolidColorBrush(Theme.EdgeColor),
                BorderThickness = new Thickness(1.5),
                Child = path,
            };
            var change = new FlatButton("Change folder", Theme.Text("Change", 13.5, Theme.Ink), 78, 36, 6, Theme.Soft, Theme.SoftHover)
            { Margin = new Thickness(6, 0, 0, 0) };
            change.Click += (s, e) => Change();
            DockPanel.SetDock(change, Dock.Right);

            start = new FlatButton("", startLabel, 92, 36, 6, Theme.AccentColor, Theme.AccentHoverColor)
            { Margin = new Thickness(12, 0, 0, 0), IsDefault = true };
            start.Click += (s, e) => Start();
            DockPanel.SetDock(start, Dock.Right);
            note.TextWrapping = TextWrapping.Wrap;

            Content = new StackPanel
            {
                Margin = new Thickness(18, 12, 18, 0),
                Children =
                {
                    new Grid { Children = { heading, close } },
                    text,
                    new DockPanel { Children = { change, box } },
                    new DockPanel { Margin = new Thickness(0, 14, 0, 0), Children = { start, note } },
                }
            };

            ShowFolder(folder);
            Loaded += (s, e) => start.Focus();
        }

        void ShowFolder(string folder)
        {
            Folder = folder;
            path.Text = folder;
            path.ToolTip = folder;

            bool retry = folder == missing;
            startLabel.Text = retry ? "Try again" : "Start";
            AutomationProperties.SetName(start, startLabel.Text);
            Say(retry ? ""
                : Folders.HasHistory(folder) ? "There is history here already. You carry on from it."
                : missing != null ? "No history here yet, so you start from 0."
                : "", Theme.Muted);
        }

        void Say(string message, Brush brush)
        {
            note.Text = message;
            note.Foreground = brush;
        }

        void Change()
        {
            var picked = FolderPicker.Ask(Handle, "Where should your history be saved?", Folder);
            if (picked != null) ShowFolder(picked);
            start.Focus();
        }

        void Start()
        {
            // A missing folder is never created again: that would look like all history is gone.
            if (Folder == missing && !Directory.Exists(Folder)) Say("Still not there.", Theme.Accent);
            else if (!Folders.CanSaveIn(Folder)) Say("Windows does not allow saving here. Choose another folder.", Theme.Accent);
            else DialogResult = true;
        }
    }
}
