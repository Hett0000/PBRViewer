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

        public List<MaterialRecord> ScanBase(string rootPath, Action<int, int, string> progress, CancellationToken token)
        {
            Failures = new List<ScanFailure>();

            var directories = GetMaterialDirectories(rootPath);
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
                    var material = BuildMaterial(rootPath, directory, true);
                    if (material != null)
                    {
                        results.Add(material);
                    }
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

        public void ScanDetails(string rootPath, Action<MaterialRecord, int, int> materialUpdated, Action<int, int, string> progress, CancellationToken token)
        {
            var directories = GetMaterialDirectories(rootPath);

            for (var i = 0; i < directories.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var directory = directories[i];
                if (progress != null)
                {
                    progress(i + 1, directories.Count, "Loading channels " + Path.GetFileName(directory));
                }

                try
                {
                    var material = BuildMaterial(rootPath, directory, false);
                    if (material != null && materialUpdated != null)
                    {
                        materialUpdated(material, i + 1, directories.Count);
                    }
                }
                catch (Exception ex)
                {
                    Failures.Add(new ScanFailure
                    {
                        Path = directory,
                        Stage = "DetailScan",
                        Reason = ex.Message
                    });
                }
            }
        }

        public MaterialRecord ScanMaterial(string rootPath, string materialFolder)
        {
            return BuildMaterial(rootPath, materialFolder, false);
        }

        private List<string> GetMaterialDirectories(string rootPath)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            {
                throw new DirectoryNotFoundException("Material root path does not exist.");
            }

            var results = new List<string>();
            var pending = new Stack<string>(Directory.GetDirectories(rootPath).Reverse());

            while (pending.Count > 0)
            {
                var directory = pending.Pop();
                if (Path.GetFileName(directory).StartsWith(".", StringComparison.Ordinal))
                {
                    continue;
                }

                results.Add(directory);

                try
                {
                    foreach (var child in Directory.GetDirectories(directory).Reverse())
                    {
                        pending.Push(child);
                    }
                }
                catch (Exception ex)
                {
                    Failures.Add(new ScanFailure
                    {
                        Path = directory,
                        Stage = "DirectoryEnumeration",
                        Reason = ex.Message
                    });
                }
            }

            return results.OrderBy(p => p).ToList();
        }

        private MaterialRecord BuildMaterial(string rootPath, string directory, bool baseOnly)
        {
            var relativePath = MakeRelative(rootPath, directory);
            var material = new MaterialRecord
            {
                Id = relativePath,
                Name = Path.GetFileName(directory),
                FolderAbsolute = directory,
                RelativePath = relativePath
            };

            var files = Directory.GetFiles(directory)
                .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f)
                .ToList();

            if (baseOnly)
            {
                var baseFile = files.FirstOrDefault(IsBaseColorPreviewFile);
                if (baseFile == null)
                {
                    return null;
                }

                AddTexture(rootPath, material, baseFile, true);

                material.Thumbnail = material.Entries.FirstOrDefault();
                material.MaterialType = _typeDetector.Detect(material);
                return material;
            }

            if (!files.Any(IsBaseColorPreviewFile))
            {
                return null;
            }

            foreach (var file in files)
            {
                AddTexture(rootPath, material, file, false);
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

        private void AddTexture(string rootPath, MaterialRecord material, string file, bool thumbnailOnly)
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
            if (!thumbnailOnly)
            {
                asset.PreviewPath = _thumbnailCache.GetOrCreate(asset, 1536, Failures.Add);
            }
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

        private bool IsBaseColorPreviewFile(string path)
        {
            return string.Equals(
                _channelDetector.DetectChannel(Path.GetFileName(path)),
                "basecolor",
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
