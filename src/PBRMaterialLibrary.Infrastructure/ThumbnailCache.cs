using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PBRMaterialLibrary.Core;

namespace PBRMaterialLibrary.Infrastructure
{
    public sealed class ThumbnailCache
    {
        private readonly string _cacheRoot;

        public ThumbnailCache()
        {
            _cacheRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PBRMaterialLibrary",
                "ImageCache");
            Directory.CreateDirectory(_cacheRoot);
        }

        public string GetOrCreate(TextureAsset asset, int maxSize, Action<ScanFailure> onFailure)
        {
            var target = Path.Combine(_cacheRoot, CacheKey(asset.AbsolutePath, maxSize) + ".jpg");
            if (File.Exists(target))
            {
                return target;
            }

            try
            {
                using (var source = Image.FromFile(asset.AbsolutePath))
                {
                    var scale = Math.Min((double)maxSize / source.Width, (double)maxSize / source.Height);
                    if (scale > 1) scale = 1;
                    var width = Math.Max(1, (int)Math.Round(source.Width * scale));
                    var height = Math.Max(1, (int)Math.Round(source.Height * scale));

                    using (var bitmap = new Bitmap(width, height))
                    using (var graphics = Graphics.FromImage(bitmap))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.SmoothingMode = SmoothingMode.HighQuality;
                        graphics.Clear(Color.FromArgb(34, 36, 40));
                        graphics.DrawImage(source, 0, 0, width, height);
                        bitmap.Save(target, ImageFormat.Jpeg);
                    }
                }

                return target;
            }
            catch (Exception ex)
            {
                if (onFailure != null)
                {
                    onFailure(new ScanFailure
                    {
                        Path = asset.AbsolutePath,
                        Stage = "ThumbnailGeneration",
                        Reason = ex.Message
                    });
                }

                return null;
            }
        }

        private static string CacheKey(string path, int maxSize)
        {
            var info = new FileInfo(path);
            var input = path.ToLowerInvariant() + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks + "|" + maxSize;
            using (var sha = SHA1.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
