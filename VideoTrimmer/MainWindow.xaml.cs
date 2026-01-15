using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace VideoTrimmer
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _timer;
        private bool _isPlaying = false;
        private bool _isDraggingSlider = false;
        private double _videoDuration = 0;
        private double _markInTime = 0;
        private double _markOutTime = 0;
        private bool _hasMarkIn = false;
        private bool _hasMarkOut = false;
        private string _currentVideoPath = "";

        public ObservableCollection<VideoSegment> Segments { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            Segments = new ObservableCollection<VideoSegment>();

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(16); // ~60fps
            _timer.Tick += Timer_Tick;

            // Mouse wheel for frame stepping
            VideoPlayer.MouseWheel += VideoPlayer_MouseWheel;
            TimelineSlider.MouseWheel += VideoPlayer_MouseWheel;

            // Keyboard shortcuts
            this.KeyDown += MainWindow_KeyDown;
        }

        private void MainWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentVideoPath)) return;

            switch (e.Key)
            {
                case Key.Space:
                    PlayPauseButton_Click(null, null);
                    e.Handled = true;
                    break;
                case Key.I:
                    MarkInButton_Click(null, null);
                    e.Handled = true;
                    break;
                case Key.O:
                    MarkOutButton_Click(null, null);
                    e.Handled = true;
                    break;
                case Key.Left:
                    StepFrames(-1);
                    e.Handled = true;
                    break;
                case Key.Right:
                    StepFrames(1);
                    e.Handled = true;
                    break;
            }
        }

        private void VideoPlayer_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentVideoPath)) return;

            int frames = e.Delta > 0 ? 5 : -5;
            StepFrames(frames);
            e.Handled = true;
        }

        private void StepFrames(int frameCount)
        {
            if (_videoDuration == 0) return;

            // Assume 30fps for frame stepping
            double frameTime = 1.0 / 30.0;
            double newPosition = VideoPlayer.Position.TotalSeconds + (frameCount * frameTime);
            newPosition = Math.Max(0, Math.Min(newPosition, _videoDuration));

            VideoPlayer.Position = TimeSpan.FromSeconds(newPosition);
            UpdateTimeDisplay();
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (_isPlaying && !_isDraggingSlider && VideoPlayer.NaturalDuration.HasTimeSpan)
            {
                double currentPosition = VideoPlayer.Position.TotalSeconds;

                if (currentPosition >= _videoDuration)
                {
                    VideoPlayer.Stop();
                    VideoPlayer.Position = TimeSpan.Zero;
                    _isPlaying = false;
                    PlayPauseButton.Content = "▶";
                }
                else
                {
                    TimelineSlider.Value = (currentPosition / _videoDuration) * 100;
                    UpdateTimeDisplay();
                }
            }
        }

        private void OpenVideoButton_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Video Files|*.mp4;*.avi;*.mkv;*.mov;*.wmv;*.flv;*.webm|All Files|*.*",
                Title = "Select a Video File"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                LoadVideo(openFileDialog.FileName);
            }
        }

        private void LoadVideo(string filePath)
        {
            try
            {
                _currentVideoPath = filePath;
                VideoPlayer.Source = new Uri(filePath);
                VideoPlayer.Play();
                VideoPlayer.Pause();

                NoVideoText.Visibility = Visibility.Collapsed;

                // Wait for video to be loaded
                VideoPlayer.MediaOpened += (s, e) =>
                {
                    if (VideoPlayer.NaturalDuration.HasTimeSpan)
                    {
                        _videoDuration = VideoPlayer.NaturalDuration.TimeSpan.TotalSeconds;
                        TimelineSlider.Maximum = 100;
                        TimelineSlider.Value = 0;
                        UpdateTimeDisplay();
                        this.Title = $"FFmpeg Video Trimmer - {Path.GetFileName(filePath)}";
                    }
                };
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading video: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentVideoPath)) return;

            if (_isPlaying)
            {
                VideoPlayer.Pause();
                _timer.Stop();
                _isPlaying = false;
                PlayPauseButton.Content = "▶";
            }
            else
            {
                VideoPlayer.Play();
                _timer.Start();
                _isPlaying = true;
                PlayPauseButton.Content = "⏸";
            }
        }

        private void TimelineSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSlider = true;
        }

        private void TimelineSlider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSlider = false;
        }

        private void TimelineSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isDraggingSlider && _videoDuration > 0)
            {
                double newPosition = (TimelineSlider.Value / 100) * _videoDuration;
                VideoPlayer.Position = TimeSpan.FromSeconds(newPosition);
                UpdateTimeDisplay();
            }
        }

        private void MarkInButton_Click(object sender, RoutedEventArgs e)
        {
            if (_videoDuration == 0) return;

            _markInTime = VideoPlayer.Position.TotalSeconds;
            _hasMarkIn = true;
            MarkInButton.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0, 122, 204));

            // Auto set mark out if not set
            if (!_hasMarkOut)
            {
                _markOutTime = _videoDuration;
                _hasMarkOut = true;
                MarkOutButton.Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0, 122, 204));
            }

            MessageBox.Show($"Mark In set at {FormatTime(_markInTime)}", "Mark In",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MarkOutButton_Click(object? sender, RoutedEventArgs? e)
        {
            if (_videoDuration == 0) return;

            _markOutTime = VideoPlayer.Position.TotalSeconds;
            _hasMarkOut = true;
            MarkOutButton.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0, 122, 204));

            // Auto set mark in if not set
            if (!_hasMarkIn)
            {
                _markInTime = 0;
                _hasMarkIn = true;
                MarkInButton.Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0, 122, 204));
            }

            MessageBox.Show($"Mark Out set at {FormatTime(_markOutTime)}", "Mark Out",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void AddSegmentButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_hasMarkIn || !_hasMarkOut)
            {
                MessageBox.Show("Please set both Mark In and Mark Out points first.", "Missing Marks",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_markInTime >= _markOutTime)
            {
                MessageBox.Show("Mark In must be before Mark Out.", "Invalid Range",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var segment = new VideoSegment
            {
                Name = $"Segment {Segments.Count + 1}",
                StartTime = _markInTime,
                EndTime = _markOutTime
            };

            Segments.Add(segment);

            // Reset marks
            _hasMarkIn = false;
            _hasMarkOut = false;
            MarkInButton.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(45, 45, 48));
            MarkOutButton.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(45, 45, 48));

            MessageBox.Show($"Segment added: {segment.Name}\n{segment.DurationFormatted}",
                "Segment Added", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            if (Segments.Count == 0)
            {
                MessageBox.Show("Please add at least one segment to export.", "No Segments",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrEmpty(_currentVideoPath))
            {
                MessageBox.Show("No video loaded.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Check FFmpeg setup
            if (!FFmpegHelper.IsFFmpegConfigured())
            {
                var setupWindow = new FFmpegSetupWindow();
                if (setupWindow.ShowDialog() != true)
                {
                    return;
                }
            }

            // Open the export window
            var exportWindow = new FFmpegExportWindow(_currentVideoPath, Segments);
            exportWindow.ShowDialog();
        }

        private void UpdateTimeDisplay()
        {
            double current = VideoPlayer.Position.TotalSeconds;
            TimeDisplay.Text = $"{FormatTime(current)} / {FormatTime(_videoDuration)}";
        }

        private string FormatTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(seconds);
            return time.ToString(@"hh\:mm\:ss");
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            var setupWindow = new FFmpegSetupWindow();
            setupWindow.ShowDialog();
        }
    }
}