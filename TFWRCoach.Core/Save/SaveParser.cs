using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TFWRCoach.Core.Save
{
    public sealed class SaveParser
    {
        private static readonly string[] InventoryKeys =
        {
            "inventory", "items", "resources", "inventoryItems", "itemCounts"
        };

        private static readonly string[] UnlockKeys =
        {
            "unlocks", "research", "technologies", "tech", "unlockLevels"
        };

        private static readonly string[] WorldSizeKeys =
        {
            "worldSize", "world_size", "farmSize", "farm_size", "size"
        };

        private static readonly string[] TileKeys =
        {
            "tiles", "field", "farm", "grid", "plots"
        };

        public SaveSnapshot Parse(string json, string savePath, string saveName)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Save JSON is empty.", nameof(json));
            }

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException ex)
            {
                throw new SaveParseException("save.json is not valid JSON: " + ex.Message, ex);
            }

            var snapshot = new SaveSnapshot
            {
                SavePath = savePath ?? "",
                SaveName = saveName ?? "",
                Raw = root
            };

            ReadVersion(root, snapshot);
            ReadWorldSize(root, snapshot);
            ReadDrone(root, snapshot);
            ReadInventory(root, snapshot);
            ReadUnlocks(root, snapshot);
            ReadTiles(root, snapshot);

            if (snapshot.Inventory.Count == 0)
            {
                snapshot.Warnings.Add("No inventory values were recognized.");
            }

            if (snapshot.Unlocks.Count == 0)
            {
                snapshot.Warnings.Add("No unlock values were recognized.");
            }

            return snapshot;
        }

        public SaveSnapshot ParseFile(string path)
        {
            var text = System.IO.File.ReadAllText(path);
            var directory = System.IO.Path.GetDirectoryName(path) ?? "";
            var name = System.IO.Path.GetFileName(directory);
            return Parse(text, path, name);
        }

        private static void ReadVersion(JObject root, SaveSnapshot snapshot)
        {
            foreach (var key in new[] { "version", "saveVersion", "gameVersion", "save_version" })
            {
                var token = Find(root, key);
                if (token != null && token.Type != JTokenType.Object && token.Type != JTokenType.Array)
                {
                    snapshot.SaveVersion = token.ToString();
                    return;
                }
            }
        }

        private static void ReadWorldSize(JObject root, SaveSnapshot snapshot)
        {
            foreach (var key in WorldSizeKeys)
            {
                var token = Find(root, key);
                if (TryInt(token, out var size) && size > 0)
                {
                    snapshot.WorldSize = size;
                    return;
                }
            }

            var world = Find(root, "world") as JObject;
            if (world != null)
            {
                foreach (var key in WorldSizeKeys)
                {
                    if (TryInt(Find(world, key), out var size) && size > 0)
                    {
                        snapshot.WorldSize = size;
                        return;
                    }
                }
            }
        }

        private static void ReadDrone(JObject root, SaveSnapshot snapshot)
        {
            var candidates = new[]
            {
                Find(root, "drone") as JObject,
                Find(root, "player") as JObject,
                Find(root, "position") as JObject,
                Find(root, "farmer") as JObject
            };

            foreach (var candidate in candidates.Where(c => c != null))
            {
                if (TryInt(Find(candidate!, "x"), out var x) && TryInt(Find(candidate!, "y"), out var y))
                {
                    snapshot.DroneX = x;
                    snapshot.DroneY = y;
                    return;
                }
            }
        }

        private static void ReadInventory(JObject root, SaveSnapshot snapshot)
        {
            foreach (var key in InventoryKeys)
            {
                var token = Find(root, key);
                if (token is JObject obj)
                {
                    ReadNumberMap(obj, snapshot.Inventory);
                    if (snapshot.Inventory.Count > 0)
                    {
                        return;
                    }
                }
            }

            var save = Find(root, "save") as JObject;
            if (save != null)
            {
                foreach (var key in InventoryKeys)
                {
                    if (Find(save, key) is JObject obj)
                    {
                        ReadNumberMap(obj, snapshot.Inventory);
                        if (snapshot.Inventory.Count > 0)
                        {
                            return;
                        }
                    }
                }
            }
        }

        private static void ReadUnlocks(JObject root, SaveSnapshot snapshot)
        {
            foreach (var key in UnlockKeys)
            {
                var token = Find(root, key);
                if (token is JObject obj)
                {
                    ReadUnlockMap(obj, snapshot.Unlocks);
                    if (snapshot.Unlocks.Count > 0)
                    {
                        return;
                    }
                }
            }

            var save = Find(root, "save") as JObject;
            if (save != null)
            {
                foreach (var key in UnlockKeys)
                {
                    if (Find(save, key) is JObject obj)
                    {
                        ReadUnlockMap(obj, snapshot.Unlocks);
                        if (snapshot.Unlocks.Count > 0)
                        {
                            return;
                        }
                    }
                }
            }
        }

        private static void ReadTiles(JObject root, SaveSnapshot snapshot)
        {
            foreach (var key in TileKeys)
            {
                if (Find(root, key) is JArray array && array.Count > 0)
                {
                    foreach (var item in array.OfType<JObject>())
                    {
                        var tile = new TileSnapshot
                        {
                            X = IntOrZero(Find(item, "x")),
                            Y = IntOrZero(Find(item, "y")),
                            Ground = StringOrEmpty(Find(item, "ground") ?? Find(item, "groundType")),
                            Entity = StringOrNull(Find(item, "entity") ?? Find(item, "entityType")),
                            Growth = DoubleOrZero(Find(item, "growth") ?? Find(item, "growthProgress")),
                            Water = DoubleOrZero(Find(item, "water") ?? Find(item, "waterLevel"))
                        };
                        snapshot.Tiles.Add(tile);
                    }

                    if (snapshot.Tiles.Count > 0)
                    {
                        return;
                    }
                }
            }
        }

        private static void ReadNumberMap(JObject obj, IDictionary<string, double> target)
        {
            foreach (var property in obj.Properties())
            {
                if (TryDouble(property.Value, out var value))
                {
                    target[SaveSnapshot.Normalize(property.Name)] = value;
                    continue;
                }

                if (property.Value is JObject nested)
                {
                    var amount = Find(nested, "amount") ?? Find(nested, "count") ?? Find(nested, "value");
                    if (TryDouble(amount, out var nestedValue))
                    {
                        target[SaveSnapshot.Normalize(property.Name)] = nestedValue;
                    }
                }
            }
        }

        private static void ReadUnlockMap(JObject obj, IDictionary<string, int> target)
        {
            foreach (var property in obj.Properties())
            {
                if (property.Value.Type == JTokenType.Boolean)
                {
                    target[SaveSnapshot.Normalize(property.Name)] = property.Value.Value<bool>() ? 1 : 0;
                    continue;
                }

                if (TryInt(property.Value, out var level))
                {
                    target[SaveSnapshot.Normalize(property.Name)] = level;
                    continue;
                }

                if (property.Value is JObject nested)
                {
                    var levelToken = Find(nested, "level") ?? Find(nested, "value") ?? Find(nested, "count");
                    if (TryInt(levelToken, out var nestedLevel))
                    {
                        target[SaveSnapshot.Normalize(property.Name)] = nestedLevel;
                    }
                }
            }
        }

        private static JToken? Find(JObject obj, string name)
        {
            var direct = obj.GetValue(name, StringComparison.OrdinalIgnoreCase);
            if (direct != null)
            {
                return direct;
            }

            foreach (var property in obj.Properties())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return property.Value;
                }
            }

            return null;
        }

        private static bool TryDouble(JToken? token, out double value)
        {
            value = 0;
            if (token == null)
            {
                return false;
            }

            if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
            {
                value = token.Value<double>();
                return true;
            }

            if (token.Type == JTokenType.String &&
                double.TryParse(token.Value<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            return false;
        }

        private static bool TryInt(JToken? token, out int value)
        {
            value = 0;
            if (token == null)
            {
                return false;
            }

            if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
            {
                value = (int)Math.Round(token.Value<double>());
                return true;
            }

            if (token.Type == JTokenType.String &&
                int.TryParse(token.Value<string>(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            return false;
        }

        private static int IntOrZero(JToken? token)
        {
            return TryInt(token, out var value) ? value : 0;
        }

        private static double DoubleOrZero(JToken? token)
        {
            return TryDouble(token, out var value) ? value : 0d;
        }

        private static string StringOrEmpty(JToken? token)
        {
            return token?.ToString() ?? "";
        }

        private static string? StringOrNull(JToken? token)
        {
            if (token == null || token.Type == JTokenType.Null)
            {
                return null;
            }

            return token.ToString();
        }
    }

    public sealed class SaveParseException : Exception
    {
        public SaveParseException(string message, Exception inner) : base(message, inner)
        {
        }
    }
}
