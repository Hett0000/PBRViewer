using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PBRMaterialLibrary.Core;

namespace PBRMaterialLibrary.App
{
    internal sealed class CachedLibraryState
    {
        public string RootPath { get; set; }
        public DateTime SavedAt { get; set; }
        public List<MaterialRecord> Materials { get; private set; }

        public CachedLibraryState()
        {
            Materials = new List<MaterialRecord>();
        }
    }

    internal static class LibraryStateStore
    {
        private const string Header = "PBRVIEWER_LIBRARY_CACHE_V1";

        private static readonly string CachePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PBRMaterialLibrary",
            "LibraryCache.tsv");

        public static CachedLibraryState Load()
        {
            if (!File.Exists(CachePath))
            {
                return null;
            }

            var lines = File.ReadAllLines(CachePath);
            if (lines.Length == 0 || lines[0] != Header)
            {
                return null;
            }

            var state = new CachedLibraryState();
            MaterialRecord current = null;

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                var parts = line.Split('\t');
                if (parts.Length == 0)
                {
                    continue;
                }

                if (parts[0] == "R" && parts.Length >= 2)
                {
                    state.RootPath = Decode(parts[1]);
                }
                else if (parts[0] == "S" && parts.Length >= 2)
                {
                    long ticks;
                    if (long.TryParse(parts[1], out ticks))
                    {
                        state.SavedAt = new DateTime(ticks);
                    }
                }
                else if (parts[0] == "M" && parts.Length >= 7)
                {
                    current = new MaterialRecord
                    {
                        Id = Decode(parts[1]),
                        Name = Decode(parts[2]),
                        FolderAbsolute = Decode(parts[3]),
                        RelativePath = Decode(parts[4]),
                        MaterialType = Decode(parts[5]),
                        HasPreviewFailure = Decode(parts[6]) == "1"
                    };
                    state.Materials.Add(current);
                }
                else if (parts[0] == "E" && current != null && parts.Length >= 11)
                {
                    var entry = new TextureAsset
                    {
                        Name = Decode(parts[1]),
                        AbsolutePath = Decode(parts[2]),
                        RelativePath = Decode(parts[3]),
                        Channel = Decode(parts[4]),
                        Label = Decode(parts[5]),
                        FileSize = ParseLong(parts[6]),
                        ModifiedAt = new DateTime(ParseLong(parts[7])),
                        ThumbnailPath = Decode(parts[8]),
                        PreviewPath = Decode(parts[9])
                    };

                    current.Entries.Add(entry);
                    if (!string.Equals(entry.Channel, "unknown", StringComparison.OrdinalIgnoreCase) &&
                        !current.Channels.ContainsKey(entry.Channel))
                    {
                        current.Channels[entry.Channel] = entry;
                    }

                    if (Decode(parts[10]) == "1")
                    {
                        current.Thumbnail = entry;
                    }
                }
            }

            foreach (var material in state.Materials)
            {
                if (material.Thumbnail == null)
                {
                    TextureAsset baseColor;
                    material.Thumbnail = material.Channels.TryGetValue("basecolor", out baseColor)
                        ? baseColor
                        : material.Entries.FirstOrDefault();
                }
            }

            return string.IsNullOrWhiteSpace(state.RootPath) ? null : state;
        }

        public static void Save(string rootPath, IEnumerable<MaterialRecord> materials)
        {
            var folder = Path.GetDirectoryName(CachePath);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var lines = new List<string>
            {
                Header,
                "R\t" + Encode(rootPath),
                "S\t" + DateTime.Now.Ticks
            };

            foreach (var material in materials.OrderBy(m => m.RelativePath))
            {
                lines.Add(string.Join("\t", new[]
                {
                    "M",
                    Encode(material.Id),
                    Encode(material.Name),
                    Encode(material.FolderAbsolute),
                    Encode(material.RelativePath),
                    Encode(material.MaterialType),
                    Encode(material.HasPreviewFailure ? "1" : "0")
                }));

                foreach (var entry in material.Entries.OrderBy(e => e.Channel).ThenBy(e => e.Name))
                {
                    lines.Add(string.Join("\t", new[]
                    {
                        "E",
                        Encode(entry.Name),
                        Encode(entry.AbsolutePath),
                        Encode(entry.RelativePath),
                        Encode(entry.Channel),
                        Encode(entry.Label),
                        entry.FileSize.ToString(),
                        entry.ModifiedAt.Ticks.ToString(),
                        Encode(entry.ThumbnailPath),
                        Encode(entry.PreviewPath),
                        Encode(ReferenceEquals(material.Thumbnail, entry) ? "1" : "0")
                    }));
                }
            }

            File.WriteAllLines(CachePath, lines);
        }

        private static long ParseLong(string value)
        {
            long result;
            return long.TryParse(value, out result) ? result : 0;
        }

        private static string Encode(string value)
        {
            return Uri.EscapeDataString(value ?? "");
        }

        private static string Decode(string value)
        {
            return Uri.UnescapeDataString(value ?? "");
        }
    }
}
