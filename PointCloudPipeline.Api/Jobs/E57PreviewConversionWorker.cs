using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace PointCloudPipeline.Api.Jobs
{
    public static class E57PreviewConversionWorker
    {
        public static void Queue(string uploadPath, string inputDirectory)
        {
            _ = Task.Run(async () => await ConvertAsync(uploadPath, inputDirectory));
        }

        private static async Task ConvertAsync(string uploadPath, string inputDirectory)
        {
            string safeBaseName = Path.GetFileNameWithoutExtension(uploadPath);
            string xyzPath = Path.Combine(inputDirectory, safeBaseName + ".xyz");
            string previewCopyPath = Path.Combine(inputDirectory, safeBaseName + ".preview.e57");

            Func<Exception, bool> isUserMappedSectionOpen = exception =>
            {
                for (Exception? current = exception; current is not null; current = current.InnerException)
                {
                    if (current.Message.IndexOf("user-mapped section open", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }

                return false;
            };

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400));

                for (int attempt = 1; attempt <= 6; attempt++)
                {
                    try
                    {
                        File.Copy(uploadPath, previewCopyPath, overwrite: true);
                        PointCloud cloud = E57PointCloudReader.Read(previewCopyPath);
                        E57PreviewXyzWriter.WriteXyz(xyzPath, cloud);
                        return;
                    }
                    catch (Exception ex) when (attempt < 6 && isUserMappedSectionOpen(ex))
                    {
                        Console.WriteLine(
                            $"E57 preview conversion retry {attempt} for {uploadPath}: {ex.Message}");
                        await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt));
                    }
                    finally
                    {
                        if (File.Exists(previewCopyPath))
                        {
                            try
                            {
                                File.Delete(previewCopyPath);
                            }
                            catch
                            {
                                // Best-effort cleanup only.
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"E57 preview conversion failed for {uploadPath}: {ex.Message}");
            }
        }
    }
}
