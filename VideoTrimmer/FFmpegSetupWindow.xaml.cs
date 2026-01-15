using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace VideoTrimmer
{
    public partial class FFmpegSetupWindow : Window
    {
        private string _selectedPath = "";

        public FFmpegSetupWindow()
        {
            InitializeComponent();

            // Try to load existing path
            string? savedPath = FFmpegHelper.GetSavedFFmpegPath();
            if (!string.IsNullOrEmpty(savedPath))
            {
                _selectedPath = savedPath;
                PathTextBox.Text = savedPath;
                ValidatePath();
            }
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var folderDialog = new OpenFolderDialog
            {
                Title = "Select FFmpeg Binary Folder",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            };

            if (folderDialog.ShowDialog() == true)
            {
                _selectedPath = folderDialog.FolderName;
                PathTextBox.Text = _selectedPath;
                ValidatePath();
            }
        }

        private void ValidatePath()
        {
            if (string.IsNullOrEmpty(_selectedPath))
            {
                ShowError("No path selected.");
                return;
            }

            if (FFmpegHelper.ValidateFFmpegPath(_selectedPath))
            {
                StatusText.Visibility = Visibility.Collapsed;
                ContinueButton.IsEnabled = true;
                StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(28, 151, 234));
                StatusText.Text = "✓ Valid FFmpeg installation found!";
                StatusText.Visibility = Visibility.Visible;
            }
            else
            {
                ShowError("Invalid path. Please ensure the folder contains ffmpeg.exe and ffprobe.exe");
            }
        }

        private void ShowError(string message)
        {
            StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(255, 107, 107));
            StatusText.Text = $"❌ {message}";
            StatusText.Visibility = Visibility.Visible;
            ContinueButton.IsEnabled = false;
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                FFmpegHelper.SaveFFmpegPath(_selectedPath);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save settings: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Uri.AbsoluteUri,
                    UseShellExecute = true
                });
                e.Handled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to open browser: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}