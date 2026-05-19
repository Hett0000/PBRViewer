using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PBRMaterialLibrary.Core
{
    public sealed class ChannelDetector
    {
        private readonly Dictionary<string, string[]> _patterns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "basecolor", new[] { "basecolor", "base_color", "basecolour", "base_colour", "albedo", "diffuse", "diff", "dif", "color", "colour", "col" } },
            { "normal", new[] { "normal", "nrm", "nor" } },
            { "roughness", new[] { "roughness", "rough" } },
            { "metallic", new[] { "metallic", "metalness", "metal" } },
            { "ao", new[] { "ao", "ambient_occlusion", "occlusion" } },
            { "height", new[] { "height", "displacement", "bump" } },
            { "opacity", new[] { "opacity", "alpha" } },
            { "emissive", new[] { "emissive", "emission" } },
            { "gloss", new[] { "gloss" } },
            { "specular", new[] { "specular", "spec" } }
        };

        private readonly Dictionary<string, string> _labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "basecolor", "Base Color" },
            { "normal", "Normal" },
            { "roughness", "Roughness" },
            { "metallic", "Metallic" },
            { "ao", "AO" },
            { "height", "Height" },
            { "opacity", "Opacity" },
            { "emissive", "Emissive" },
            { "gloss", "Gloss" },
            { "specular", "Specular" }
        };

        public string DetectChannel(string fileName)
        {
            var name = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            var tokens = name.Split(new[] { '_', '-', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var pair in _patterns)
            {
                foreach (var pattern in pair.Value)
                {
                    if (tokens.Any(t => string.Equals(t, pattern, StringComparison.OrdinalIgnoreCase)) ||
                        name.EndsWith("_" + pattern, StringComparison.OrdinalIgnoreCase) ||
                        name.EndsWith("-" + pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        return pair.Key;
                    }
                }
            }

            return "unknown";
        }

        public string GetLabel(string channel)
        {
            string label;
            return _labels.TryGetValue(channel, out label) ? label : "Unknown";
        }

        public string StripChannelSuffix(string fileNameWithoutExtension)
        {
            var result = fileNameWithoutExtension;
            foreach (var pattern in _patterns.SelectMany(p => p.Value).OrderByDescending(p => p.Length))
            {
                foreach (var separator in new[] { "_", "-", "." })
                {
                    var suffix = separator + pattern;
                    if (result.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        return result.Substring(0, result.Length - suffix.Length);
                    }
                }
            }

            return result;
        }

        public bool HasKnownChannelSuffix(string fileNameWithoutExtension)
        {
            return !string.Equals(DetectChannel(fileNameWithoutExtension), "unknown", StringComparison.OrdinalIgnoreCase);
        }
    }
}
