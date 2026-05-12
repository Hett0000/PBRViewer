using System;
using System.Collections.Generic;

namespace PBRMaterialLibrary.Core
{
    public sealed class TextureAsset
    {
        public string Name { get; set; }
        public string AbsolutePath { get; set; }
        public string RelativePath { get; set; }
        public string Channel { get; set; }
        public string Label { get; set; }
        public long FileSize { get; set; }
        public DateTime ModifiedAt { get; set; }
        public string ThumbnailPath { get; set; }
        public string PreviewPath { get; set; }
    }

    public sealed class MaterialRecord
    {
        public MaterialRecord()
        {
            Entries = new List<TextureAsset>();
            Channels = new Dictionary<string, TextureAsset>(StringComparer.OrdinalIgnoreCase);
            Tags = new List<string>();
        }

        public string Id { get; set; }
        public string Name { get; set; }
        public string FolderAbsolute { get; set; }
        public string RelativePath { get; set; }
        public string MaterialType { get; set; }
        public List<TextureAsset> Entries { get; private set; }
        public Dictionary<string, TextureAsset> Channels { get; private set; }
        public List<string> Tags { get; private set; }
        public TextureAsset Thumbnail { get; set; }
        public bool HasPreviewFailure { get; set; }

        public bool HasBaseColor { get { return Channels.ContainsKey("basecolor"); } }
        public bool HasNormal { get { return Channels.ContainsKey("normal"); } }
        public bool HasRoughness { get { return Channels.ContainsKey("roughness"); } }

        public bool HasCommonChannels
        {
            get { return HasBaseColor && HasNormal && HasRoughness; }
        }

        public string ChannelSummary
        {
            get
            {
                return string.Format(
                    "B {0}  N {1}  R {2}  M {3}  AO {4}",
                    HasBaseColor ? "✓" : "-",
                    HasNormal ? "✓" : "-",
                    HasRoughness ? "✓" : "-",
                    Channels.ContainsKey("metallic") ? "✓" : "-",
                    Channels.ContainsKey("ao") ? "✓" : "-");
            }
        }
    }

    public sealed class ScanFailure
    {
        public string Path { get; set; }
        public string Reason { get; set; }
        public string Stage { get; set; }
    }
}
