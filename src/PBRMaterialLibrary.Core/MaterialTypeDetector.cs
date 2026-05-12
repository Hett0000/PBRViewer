using System;
using System.Collections.Generic;

namespace PBRMaterialLibrary.Core
{
    public sealed class MaterialTypeDetector
    {
        private readonly Dictionary<string, string[]> _keywords = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "石材", new[] { "stone", "rock", "marble", "granite", "slate", "石", "大理石", "花岗岩" } },
            { "木材", new[] { "wood", "oak", "walnut", "pine", "floorboard", "木", "木纹" } },
            { "金属", new[] { "metal", "steel", "iron", "rust", "copper", "金属", "铁", "铜", "锈" } },
            { "布料", new[] { "fabric", "cloth", "canvas", "denim", "布", "织物" } },
            { "皮革", new[] { "leather", "皮革" } },
            { "塑料", new[] { "plastic", "rubber", "vinyl", "塑料" } },
            { "玻璃", new[] { "glass", "玻璃" } },
            { "地面", new[] { "floor", "ground", "tile", "地面", "瓷砖" } },
            { "墙面", new[] { "wall", "brick", "plaster", "concrete", "墙", "砖", "混凝土" } },
            { "植物", new[] { "leaf", "leaves", "grass", "plant", "bark", "植物", "草", "叶" } }
        };

        public string Detect(MaterialRecord material)
        {
            var text = (material.Name + " " + material.RelativePath + " " + string.Join(" ", material.Entries.ConvertAll(e => e.Name))).ToLowerInvariant();
            foreach (var pair in _keywords)
            {
                foreach (var keyword in pair.Value)
                {
                    if (text.IndexOf(keyword.ToLowerInvariant(), StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return pair.Key;
                    }
                }
            }

            return "其他";
        }
    }
}
