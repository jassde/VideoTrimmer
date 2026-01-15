using FFMpegCore.Helpers;
using System.Windows;

namespace VideoTrimmer
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Check if FFmpeg is configured on first run
            if (!FFmpegHelper.IsFFmpegConfigured())
            {
                var setupWindow = new FFmpegSetupWindow();
                bool? result = setupWindow.ShowDialog();

                if (result != true)
                {
                    // User cancelled setup, exit application
                    MessageBox.Show(
                        "FFmpeg configuration is required to use this application.",
                        "Setup Required",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    Shutdown();
                    return;
                }
            }
        }
    }
}