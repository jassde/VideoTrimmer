using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace VideoTrimmer
{
    public static class FFmpegHelper
    {
        private const string SettingsFileName = "ffmpeg_settings.txt";

        public static bool IsFFmpegConfigured()
        {
            string? path = GetSavedFFmpegPath();
            if (string.IsNullOrEmpty(path)) return false;

            return ValidateFFmpegPath(path);
        }

        public static bool ValidateFFmpegPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return false;

            string ffmpegPath = Path.Combine(path, "ffmpeg.exe");
            string ffprobePath = Path.Combine(path, "ffprobe.exe");

            if (!File.Exists(ffmpegPath) || !File.Exists(ffprobePath))
                return false;

            try
            {
                FFMpegCore.GlobalFFOptions.Configure(new FFMpegCore.FFOptions
                {
                    BinaryFolder = path,
                    TemporaryFilesFolder = Path.GetTempPath()
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void SaveFFmpegPath(string path)
        {
            try
            {
                string settingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "VideoTrimmer"
                );

                Directory.CreateDirectory(settingsPath);
                File.WriteAllText(Path.Combine(settingsPath, SettingsFileName), path);

                FFMpegCore.GlobalFFOptions.Configure(new FFMpegCore.FFOptions
                {
                    BinaryFolder = path,
                    TemporaryFilesFolder = Path.GetTempPath()
                });
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to save FFmpeg path: {ex.Message}");
            }
        }

        public static string? GetSavedFFmpegPath()
        {
            try
            {
                string settingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "VideoTrimmer",
                    SettingsFileName
                );

                if (File.Exists(settingsPath))
                {
                    string path = File.ReadAllText(settingsPath).Trim();
                    if (ValidateFFmpegPath(path))
                    {
                        return path;
                    }
                }
            }
            catch { }

            return null;
        }

        public static async Task TrimVideoAsync(
            string inputPath,
            string outputPath,
            TimeSpan startTime,
            TimeSpan duration,
            string codec = "libx264")
        {
            try
            {
                if (codec == "copy")
                {
                    // Fast copy without re-encoding
                    await FFMpegCore.FFMpegArguments
                        .FromFileInput(inputPath, false, options => options
                            .Seek(startTime))
                        .OutputToFile(outputPath, true, options => options
                            .CopyChannel()
                            .WithDuration(duration))
                        .ProcessAsynchronously();
                }
                else
                {
                    // Re-encode with specified codec
                    await FFMpegCore.FFMpegArguments
                        .FromFileInput(inputPath, false, options => options
                            .Seek(startTime))
                        .OutputToFile(outputPath, true, options => options
                            .WithVideoCodec(codec)
                            .WithAudioCodec("aac")
                            .WithDuration(duration)
                            .WithFastStart())
                        .ProcessAsynchronously();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"FFmpeg processing failed: {ex.Message}", ex);
            }
        }

        public static async Task<TimeSpan> GetVideoDurationAsync(string videoPath)
        {
            try
            {
                var mediaInfo = await FFMpegCore.FFProbe.AnalyseAsync(videoPath);
                return mediaInfo.Duration;
            }
            catch
            {
                return TimeSpan.Zero;
            }
        }

        internal static async Task ExecuteFFmpegAsync(string args, CancellationToken token)
        {
            throw new NotImplementedException();
        }
    }
}