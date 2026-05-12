using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using PBRMaterialLibrary.Core;

namespace PBRMaterialLibrary.Infrastructure
{
    public sealed class MaterialScanner
    {
        private readonly ChannelDetector _channelDetector = new ChannelDetector();
        private readonly MaterialTypeDetector _typeDetector = new MaterialTypeDetector();
        private readonly ThumbnailCache _thumbnailCache = new ThumbnailCache();

        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".tga", ".exr"
        };

        public List<ScanFailure> Failures { get; private set; }

        public MaterialScanner()
        {
            Failures = new List<ScanFailure>();
        }

        public List<MaterialRecord> Scan(string rootPath, Action<int, int, string> progress, CancellationToken token)
        {
            Failures = new List<ScanFailure>();

            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            {
                throw new DirectoryNotFoundException("Material root path does not exist.");
            }

            var directories = Directory.GetDirectories(rootPath).OrderBy(p => p).ToList();
            var results = new List<MaterialRecord>();

            for (var i = 0; i < directories.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var directory = directories[i];
                if (progress != null)
                {
                    progress(i + 1, directories.Count, "Scanning " + Path.GetFileName(directory));
                }

                try
                {
                    var material = BuildMaterial(rootPath, directory);
                    results.Add(material);
                }
                catch (Exception ex)
                {
                    Failures.Add(new ScanFailure
                    {
                        Path = directory,
                        Stage = "DirectoryScan",
                        Reason = ex.Message
                    });
                }
            }

            return results;
        }

        private MaterialRecord BuildMaterial(string rootPath, string directory)
        {
            var material = new MaterialRecord
            {
                Id = Path.GetFileName(directory),
                Name = Path.GetFileName(directory),
                FolderAbsolute = directory,
                RelativePath = MakeRelative(rootPath, directory)
            };

            var files = Directory.GetFiles(directory)
                .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f)
                .ToList();

            foreach (var file in files)
            {
                var info = new FileInfo(file);
                var channel = _channelDetector.DetectChannel(info.Name);
                var asset = new TextureAsset
                {
                    Name = info.Name,
                    AbsolutePath = info.FullName,
                    RelativePath = MakeRelative(rootPath, info.FullName),
                    Channel = channel,
                    Label = _channelDetector.GetLabel(channel),
                    FileSize = info.Length,
                    ModifiedAt = info.LastWriteTime
                };

                asset.ThumbnailPath = _thumbnailCache.GetOrCreate(asset, 512, Failures.Add);
                asset.PreviewPath = _thumbnailCache.GetOrCreate(asset, 1536, Failures.Add);
                if (asset.ThumbnailPath == null)
                {
                    material.HasPreviewFailure = true;
                }

                material.Entries.Add(asset);
                if (!string.Equals(channel, "unknown", StringComparison.OrdinalIgnoreCase) &&
                    !material.Channels.ContainsKey(channel))
                {
                    material.Channels[channel] = asset;
                }
            }

            TextureAsset thumbnail;
            if (!material.Channels.TryGetValue("basecolor", out thumbnail))
            {
                thumbnail = material.Entries.FirstOrDefault();
            }

            material.Thumbnail = thumbnail;
            material.MaterialType = _typeDetector.Detect(material);
            return material;
        }

        private static string MakeRelative(string root, string path)
        {
            var rootUri = new Uri(AppendSlash(root));
            var pathUri = new Uri(path);
            return Uri.UnescapeDataString(rootUri.MakeRelativeUri(pathUri).ToString()).Replace('/', Path.DirectorySeparatorChar);
        }

        private static string AppendSlash(string path)
        {
            if (path.EndsWith(Path.DirectorySeparatorChar.ToString()) || path.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
            {
                return path;
            }

            return path + Path.DirectorySeparatorChar;
        }

        public static bool IsSupportedImage(string path)
        {
            return SupportedExtensions.Contains(Path.GetExtension(path));
        }
    }
}
