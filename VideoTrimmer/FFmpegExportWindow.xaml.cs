using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace VideoTrimmer
{
    public partial class FFmpegExportWindow : Window
    {
        private readonly string _videoPath;
        private readonly ObservableCollection<VideoSegment> _segments;
        private CancellationTokenSource? _cancellationTokenSource;
        private bool _isExporting = false;

        public FFmpegExportWindow(string videoPath, ObservableCollection<VideoSegment> segments)
        {
            InitializeComponent();

            _videoPath = videoPath;
            _segments = segments;

            InitializeWindow();
        }

        private void InitializeWindow()
        {
            // Set video info
            VideoNameText.Text = Path.GetFileName(_videoPath);
            SegmentCountText.Text = _segments.Count.ToString();

            // Set default output folder to video's directory
            string defaultFolder = Path.GetDirectoryName(_videoPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            OutputFolderTextBox.Text = defaultFolder;

            // Set default base filename
            BaseFileNameTextBox.Text = Path.GetFileNameWithoutExtension(_videoPath);
            BaseFileNameTextBox.TextChanged += (s, e) => UpdateOutputPreview();

            // Initialize video codec options
            VideoCodecComboBox.Items.Add(new CodecOption { Name = "H.264 (libx264) - Best Compatibility", Value = "libx264", Extension = ".mp4" });
            VideoCodecComboBox.Items.Add(new CodecOption { Name = "H.265 (libx265) - Better Compression", Value = "libx265", Extension = ".mp4" });
            VideoCodecComboBox.Items.Add(new CodecOption { Name = "VP9 (libvpx-vp9) - WebM", Value = "libvpx-vp9", Extension = ".webm" });
            VideoCodecComboBox.Items.Add(new CodecOption { Name = "Copy (No Re-encode)", Value = "copy", Extension = ".mp4" });
            VideoCodecComboBox.SelectedIndex = 0;

            // Initialize preset options
            PresetComboBox.Items.Add(new PresetOption { Name = "Ultrafast", Value = "ultrafast" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Superfast", Value = "superfast" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Veryfast", Value = "veryfast" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Faster", Value = "faster" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Fast", Value = "fast" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Medium (Recommended)", Value = "medium" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Slow", Value = "slow" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Slower", Value = "slower" });
            PresetComboBox.Items.Add(new PresetOption { Name = "Veryslow", Value = "veryslow" });
            PresetComboBox.SelectedIndex = 5; // Medium

            // Initialize audio codec options
            AudioCodecComboBox.Items.Add(new CodecOption { Name = "AAC (Best Compatibility)", Value = "aac" });
            AudioCodecComboBox.Items.Add(new CodecOption { Name = "MP3", Value = "libmp3lame" });
            AudioCodecComboBox.Items.Add(new CodecOption { Name = "Opus (Best Quality)", Value = "libopus" });
            AudioCodecComboBox.Items.Add(new CodecOption { Name = "Copy (No Re-encode)", Value = "copy" });
            AudioCodecComboBox.SelectedIndex = 0;

            UpdateOutputPreview();
        }

        private void UpdateOutputPreview()
        {
            if (string.IsNullOrWhiteSpace(BaseFileNameTextBox.Text))
            {
                OutputPreviewText.Text = "Please enter a base file name";
                return;
            }

            var codec = VideoCodecComboBox.SelectedItem as CodecOption;
            string extension = codec?.Extension ?? ".mp4";
            string baseName = BaseFileNameTextBox.Text;

            if (_segments.Count == 1)
            {
                OutputPreviewText.Text = $"{baseName}{extension}";
            }
            else
            {
                OutputPreviewText.Text = $"{baseName}_segment_1{extension}, {baseName}_segment_2{extension}, ...";
            }
        }

        private void BrowseFolder_Click(object sender, RoutedEventArgs e)
        {
            var folderDialog = new OpenFolderDialog
            {
                Title = "Select Output Folder"
            };

            if (folderDialog.ShowDialog() == true)
            {
                OutputFolderTextBox.Text = folderDialog.FolderName;
                UpdateOutputPreview();
            }
        }

        private void VideoCodecComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (VideoCodecComboBox.SelectedItem is CodecOption codec)
            {
                // Disable CRF and preset for copy codec
                bool isCopy = codec.Value == "copy";
                CrfSlider.IsEnabled = !isCopy;
                PresetComboBox.IsEnabled = !isCopy;

                UpdateOutputPreview();
            }
        }

        private void CrfSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (CrfValueText != null)
            {
                int crf = (int)CrfSlider.Value;
                string quality = crf switch
                {
                    <= 18 => "Visually Lossless",
                    <= 23 => "Recommended",
                    <= 28 => "Good",
                    <= 35 => "Acceptable",
                    _ => "Low Quality"
                };
                CrfValueText.Text = $"{crf} ({quality})";
            }
        }

        private void AudioBitrateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (AudioBitrateText != null)
            {
                AudioBitrateText.Text = $"{(int)AudioBitrateSlider.Value} kbps";
            }
        }

        private async void Export_Click(object sender, RoutedEventArgs e)
        {
            // Validation
            if (string.IsNullOrWhiteSpace(OutputFolderTextBox.Text))
            {
                MessageBox.Show("Please select an output folder.", "Missing Output Folder",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(BaseFileNameTextBox.Text))
            {
                MessageBox.Show("Please enter a base file name.", "Missing File Name",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!Directory.Exists(OutputFolderTextBox.Text))
            {
                MessageBox.Show("The selected output folder does not exist.", "Invalid Folder",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Check FFmpeg
            if (!FFmpegHelper.IsFFmpegConfigured())
            {
                var result = MessageBox.Show("FFmpeg is not configured. Would you like to configure it now?",
                    "FFmpeg Not Configured", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    var setupWindow = new FFmpegSetupWindow();
                    if (setupWindow.ShowDialog() != true)
                    {
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            await StartExport();
        }

        private async Task StartExport()
        {
            _isExporting = true;
            _cancellationTokenSource = new CancellationTokenSource();

            // Disable controls
            ExportButton.IsEnabled = false;
            VideoCodecComboBox.IsEnabled = false;
            PresetComboBox.IsEnabled = false;
            AudioCodecComboBox.IsEnabled = false;
            CrfSlider.IsEnabled = false;
            AudioBitrateSlider.IsEnabled = false;
            BaseFileNameTextBox.IsEnabled = false;

            // Show progress
            ExportProgressBar.Visibility = Visibility.Visible;
            ExportProgressBar.Value = 0;

            try
            {
                var videoCodec = (VideoCodecComboBox.SelectedItem as CodecOption)?.Value ?? "libx264";
                var audioCodec = (AudioCodecComboBox.SelectedItem as CodecOption)?.Value ?? "aac";
                var preset = (PresetComboBox.SelectedItem as PresetOption)?.Value ?? "medium";
                var extension = (VideoCodecComboBox.SelectedItem as CodecOption)?.Extension ?? ".mp4";

                int crf = (int)CrfSlider.Value;
                int audioBitrate = (int)AudioBitrateSlider.Value;
                bool twoPass = TwoPassCheckBox.IsChecked == true;
                bool hwAccel = HardwareAccelCheckBox.IsChecked == true;
                string additionalArgs = AdditionalArgsTextBox.Text;

                string outputFolder = OutputFolderTextBox.Text;
                string baseName = BaseFileNameTextBox.Text;

                int totalSegments = _segments.Count;
                int completedSegments = 0;

                foreach (var segment in _segments)
                {
                    if (_cancellationTokenSource.Token.IsCancellationRequested)
                    {
                        StatusText.Text = "Export cancelled";
                        break;
                    }

                    completedSegments++;
                    string outputFileName = totalSegments == 1
                        ? $"{baseName}{extension}"
                        : $"{baseName}_segment_{completedSegments}{extension}";

                    string outputPath = Path.Combine(outputFolder, outputFileName);

                    StatusText.Text = $"Exporting segment {completedSegments} of {totalSegments}: {segment.Name}";

                    var duration = TimeSpan.FromSeconds(segment.EndTime - segment.StartTime);
                    var startTime = TimeSpan.FromSeconds(segment.StartTime);

                    // Build FFmpeg arguments
                    string args = BuildFFmpegArgs(
                        _videoPath,
                        outputPath,
                        startTime,
                        duration,
                        videoCodec,
                        audioCodec,
                        preset,
                        crf,
                        audioBitrate,
                        twoPass,
                        hwAccel,
                        additionalArgs
                    );

                    await FFmpegHelper.ExecuteFFmpegAsync(args, _cancellationTokenSource.Token);

                    // Update progress
                    double progress = (completedSegments / (double)totalSegments) * 100;
                    ExportProgressBar.Value = progress;
                }

                if (!_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    StatusText.Text = $"✓ Successfully exported {totalSegments} segment(s)";
                    ExportProgressBar.Value = 100;

                    MessageBox.Show($"Successfully exported {totalSegments} segment(s) to:\n{outputFolder}",
                        "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "Export failed";
                MessageBox.Show($"Error during export: {ex.Message}", "Export Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isExporting = false;

                // Re-enable controls
                ExportButton.IsEnabled = true;
                VideoCodecComboBox.IsEnabled = true;
                PresetComboBox.IsEnabled = true;
                AudioCodecComboBox.IsEnabled = true;
                CrfSlider.IsEnabled = true;
                AudioBitrateSlider.IsEnabled = true;
                BaseFileNameTextBox.IsEnabled = true;
            }
        }

        private string BuildFFmpegArgs(
            string inputPath,
            string outputPath,
            TimeSpan startTime,
            TimeSpan duration,
            string videoCodec,
            string audioCodec,
            string preset,
            int crf,
            int audioBitrate,
            bool twoPass,
            bool hwAccel,
            string additionalArgs)
        {
            var args = new List<string>();

            // Hardware acceleration
            if (hwAccel && videoCodec != "copy")
            {
                args.Add("-hwaccel auto");
            }

            // Input file with seeking
            args.Add($"-ss {startTime:hh\\:mm\\:ss\\.fff}");
            args.Add($"-i \"{inputPath}\"");
            args.Add($"-t {duration:hh\\:mm\\:ss\\.fff}");

            // Video codec settings
            if (videoCodec == "copy")
            {
                args.Add("-c:v copy");
            }
            else
            {
                args.Add($"-c:v {videoCodec}");
                args.Add($"-preset {preset}");
                args.Add($"-crf {crf}");
            }

            // Audio codec settings
            if (audioCodec == "copy")
            {
                args.Add("-c:a copy");
            }
            else
            {
                args.Add($"-c:a {audioCodec}");
                args.Add($"-b:a {audioBitrate}k");
            }

            // Additional arguments
            if (!string.IsNullOrWhiteSpace(additionalArgs))
            {
                args.Add(additionalArgs);
            }

            // Output file
            args.Add($"\"{outputPath}\"");

            return string.Join(" ", args);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (_isExporting)
            {
                var result = MessageBox.Show("Are you sure you want to cancel the export?",
                    "Cancel Export", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    _cancellationTokenSource?.Cancel();
                    StatusText.Text = "Cancelling...";
                }
            }
            else
            {
                this.DialogResult = false;
                this.Close();
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isExporting)
            {
                var result = MessageBox.Show("Export is in progress. Are you sure you want to close?",
                    "Export In Progress", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true;
                }
                else
                {
                    _cancellationTokenSource?.Cancel();
                }
            }

            base.OnClosing(e);
        }
    }

    // Helper classes for ComboBox items
    public class CodecOption
    {
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
        public string Extension { get; set; } = ".mp4";
    }

    public class PresetOption
    {
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
    }
}