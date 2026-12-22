using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace TFWRCoach.Core.Save
{
    public sealed class TileSnapshot
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Ground { get; set; } = "";
        public string? Entity { get; set; }
        public double Growth { get; set; }
        public double Water { get; set; }
    }

    public sealed class SaveSnapshot
    {
        private static readonly HashSet<string> KnownUnlocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "auto_unlock", "cactus", "carrots", "costs", "debug", "debug_2", "dictionaries",
            "dinosaurs", "expand", "fertilizer", "functions", "grass", "hats", "import",
            "leaderboard", "lists", "loops", "mazes", "megafarm", "operators", "plant",
            "polyculture", "pumpkins", "senses", "simulation", "speed", "sunflowers",
            "the_farmers_remains", "timing", "top_hat", "trees", "utilities", "variables",
            "watering"
        };

        public string SavePath { get; set; } = "";
        public string SaveName { get; set; } = "";
        public string? SaveVersion { get; set; }
        public int? WorldSize { get; set; }
        public int? DroneX { get; set; }
        public int? DroneY { get; set; }
        public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.UtcNow;

        public Dictionary<string, double> Inventory { get; } =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, int> Unlocks { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public List<TileSnapshot> Tiles { get; } = new List<TileSnapshot>();
        public List<string> Warnings { get; } = new List<string>();
        public JObject? Raw { get; set; }
        public bool InventoryRecognized { get; set; }
        public bool UnlocksRecognized { get; set; }
        public string? ParseError { get; set; }

        public bool IsPartial => Raw == null || ParseError != null || Warnings.Count > 0;

        public bool HasItem(string name)
        {
            return Inventory.ContainsKey(Normalize(name));
        }

        public double Item(string name)
        {
            return Inventory.TryGetValue(Normalize(name), out var value) ? value : 0d;
        }

        public int Unlock(string name)
        {
            return Unlocks.TryGetValue(Normalize(name), out var value) ? value : 0;
        }

        public double ItemDelta(SaveSnapshot baseline, string name)
        {
            return Item(name) - baseline.Item(name);
        }

        public int UnlockDelta(SaveSnapshot baseline, string name)
        {
            return Unlock(name) - baseline.Unlock(name);
        }

        public int UnlockedCount()
        {
            return UnlockedLevelCount();
        }

        public int UnlockedLevelCount()
        {
            var total = 0;
            foreach (var pair in Unlocks)
            {
                var key = Normalize(pair.Key);
                if (KnownUnlocks.Contains(key) && pair.Value > 0)
                {
                    total += pair.Value;
                }
            }

            return total;
        }

        public int UnlockedCountDelta(SaveSnapshot baseline)
        {
            return UnlockedLevelCount() - baseline.UnlockedLevelCount();
        }

        public static string Normalize(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "";
            }

            var trimmed = name.Trim();
            var dot = trimmed.LastIndexOf('.');
            if (dot >= 0 && dot < trimmed.Length - 1)
            {
                trimmed = trimmed.Substring(dot + 1);
            }

            return trimmed;
        }
    }
}
