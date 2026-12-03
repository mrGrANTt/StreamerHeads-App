using StreamerHeads.UI;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace StreamerHeads
{
    public partial class MainWindow : Window
    {
        private static string HEADS_LOGS_DIR = Path.Combine(AppContext.BaseDirectory, "logs");
        public ObservableCollection<CommandEntry> Commands { get; } = new();

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
            App.StartupBackend(this);
        }


        // MENU
        private void LogsButton_Click(object sender, RoutedEventArgs e)
        {
            LogsPanel.Visibility = Visibility.Visible;
            SettingsPanel.Visibility = Visibility.Hidden;
            CommandsPanel.Visibility = Visibility.Hidden;
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            LogsPanel.Visibility = Visibility.Hidden;
            SettingsPanel.Visibility = Visibility.Visible;
            CommandsPanel.Visibility = Visibility.Hidden;
        }

        private void CommandsButton_Click(object sender, RoutedEventArgs e)
        {
            LogsPanel.Visibility = Visibility.Hidden;
            SettingsPanel.Visibility = Visibility.Hidden;
            CommandsPanel.Visibility = Visibility.Visible;
        }

        // LINK

        private void OpenLink(object sender, object e)
        {
            if (sender is Hyperlink)
            {
                System.Diagnostics.Process.Start("explorer.exe", ((Hyperlink)sender).NavigateUri.AbsoluteUri);
            }
        }

        // LOG

        private void OpenLogsDirectory(object sender, RoutedEventArgs e)
        {
            if (!Directory.Exists(HEADS_LOGS_DIR)) Directory.CreateDirectory(HEADS_LOGS_DIR);
            System.Diagnostics.Process.Start("explorer.exe", HEADS_LOGS_DIR);
        }

        private void ClearLogsButton_Click(object sender, RoutedEventArgs e)
        {
            LogsRichTextBox.Document.Blocks.Clear();
        }

        private void SaveLogsButton_Click(object sender, RoutedEventArgs e)
        {
            SaveLogFile();
        }

        public void SaveLogFile()
        {
            if (!Directory.Exists(HEADS_LOGS_DIR)) Directory.CreateDirectory(HEADS_LOGS_DIR);

            DateTime time = DateTime.Now;
            string logFileName = "log_" + time.ToString("yyyy-MM-dd-HH-mm-ss") + ".txt";
            string logFile = Path.Combine(HEADS_LOGS_DIR, logFileName);

            string logs = new TextRange(
                LogsRichTextBox.Document.ContentStart,
                LogsRichTextBox.Document.ContentEnd
            ).Text.TrimEnd();

            File.Create(logFile).Close();
            File.WriteAllText(logFile, logs);
            App.Success($"New logs file saved. Name: {logFile}");
        }

        public void AddLog(string message, string type = "LOG")
        {
            Dispatcher.Invoke(() =>
            {
                Color color = type switch
                {
                    "SUCCESS" => Color.FromRgb(74, 222, 128),
                    "ERROR" => Color.FromRgb(248, 113, 113),
                    _ => Color.FromRgb(232, 232, 240)
                };

                var paragraph = new Paragraph
                {
                    Margin = new Thickness(0)
                };

                paragraph.Inlines.Add(new Run($"[{DateTime.Now:HH:mm:ss}] [{type}] {message}")
                {
                    Foreground = new SolidColorBrush(color)
                });

                bool wasAtBottom = IsAtBottom(LogsRichTextBox);
                LogsRichTextBox.Document.Blocks.Add(paragraph);
                if (wasAtBottom) ScrollToBottom(LogsRichTextBox);
            });
        }

        // LOGS SCROLLER

        private bool IsAtBottom(RichTextBox box)
        {
            var scroll = GetScrollViewer(box);

            if (scroll == null)
                return true;

            return scroll.VerticalOffset >= scroll.ScrollableHeight - 1;
        }

        private ScrollViewer? GetScrollViewer(DependencyObject obj)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            {
                var child = VisualTreeHelper.GetChild(obj, i);

                if (child is ScrollViewer viewer)
                    return viewer;

                var result = GetScrollViewer(child);

                if (result != null)
                    return result;
            }

            return null;
        }

        private void ScrollToBottom(RichTextBox box)
        {
            box.CaretPosition = box.Document.ContentEnd;
            box.ScrollToEnd();
        }

        // SETTINGS

        private void ApplyTokenButton_Click(object sender, RoutedEventArgs e)
        {
            SettingsErrorText.Text = "";
            App.applyNewTwitchTocken(TwitchTokenBox.Text);
        }

        public void ShowSettingsError(string message)
        {
            Dispatcher.Invoke(() =>
            {
                SettingsErrorText.Text = message;
                if (string.IsNullOrEmpty(message)) TwitchTokenBox.Text = "";
            });
        }


        // STATUS BARS
        public void updateTwitchStatus(bool status) { updateStatus(TwitchStatusText, status); }
        public void updateServerStatus(bool status) { updateStatus(WebServerStatusText, status); }
        public void updateAllStafStatus(bool status) { updateStatus(AppStatusText, status); }

        private void updateStatus(TextBlock text, bool status)
        {

            Dispatcher.Invoke(() =>
            {
                text.Text = status ? "● Processed" : "● Not Processed";
                if (TryFindResource(status ? "SuccessBrush" : "ErrorBrush") is Brush brush)
                    text.Foreground = brush;
            });
        }


        // COMMANDS 

        private void SaveCommands(object sender, RoutedEventArgs e)
        {
            App.SaveCommands(Commands);
        }

        private void AddNewCommand(object sender, RoutedEventArgs e)
        {
            AddNewCommand("new_command nk test", "Test message");
            CommandsDataGrid.ScrollIntoView(Commands.Last());
        }

        public void AddNewCommand(string alias, string action)
        {
            Dispatcher.Invoke(() =>
            {
                Commands.Add(new CommandEntry
                {
                    Aliases = alias,
                    Action = action
                });
            });
        }


        private void RemoveCommand(object sender, RoutedEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                if (sender is Button button &&
                    button.Tag is CommandEntry command)
                {
                    Commands.Remove(command);
                }
            });
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) { Close(); }
        private void MinimizeButton_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
    }
}