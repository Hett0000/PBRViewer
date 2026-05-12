using System;
using System.IO;
using PBRMaterialLibrary.Core;

namespace PBRMaterialLibrary.Infrastructure
{
    public sealed class ImportService
    {
        private readonly ChannelDetector _channelDetector = new ChannelDetector();

        public int ImportFiles(string rootPath, string[] files)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            {
                throw new DirectoryNotFoundException("Please choose a valid material root before importing.");
            }

            var imported = 0;
            foreach (var file in files)
            {
                if (!File.Exists(file) || !MaterialScanner.IsSupportedImage(file))
                {
                    continue;
                }

                var extension = Path.GetExtension(file);
                var stem = Path.GetFileNameWithoutExtension(file);
                var materialName = SanitizeName(_channelDetector.StripChannelSuffix(stem));
                if (string.IsNullOrWhiteSpace(materialName))
                {
                    materialName = "ImportedMaterial";
                }

                var channel = _channelDetector.DetectChannel(stem);
                var targetName = Path.GetFileName(file);
                if (string.Equals(channel, "unknown", StringComparison.OrdinalIgnoreCase))
                {
                    targetName = materialName + "_basecolor" + extension;
                }

                var materialFolder = Path.Combine(rootPath, materialName);
                Directory.CreateDirectory(materialFolder);

                var target = UniquePath(Path.Combine(materialFolder, targetName));
                File.Copy(file, target, false);
                imported++;
            }

            return imported;
        }

        private static string UniquePath(string path)
        {
            if (!File.Exists(path))
            {
                return path;
            }

            var folder = Path.GetDirectoryName(path);
            var stem = Path.GetFileNameWithoutExtension(path);
            var ext = Path.GetExtension(path);
            var index = 1;
            string candidate;
            do
            {
                candidate = Path.Combine(folder, stem + "_" + index + ext);
                index++;
            } while (File.Exists(candidate));

            return candidate;
        }

        private static string SanitizeName(string value)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(c, '_');
            }

            return value.Trim();
        }
    }
}
