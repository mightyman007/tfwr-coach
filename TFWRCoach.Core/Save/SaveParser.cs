using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
            var snapshot = new SaveSnapshot
            {
                SavePath = savePath ?? "",
                SaveName = saveName ?? ""
            };

            if (string.IsNullOrWhiteSpace(json))
            {
                snapshot.ParseError = "save.json is empty or whitespace.";
                snapshot.Warnings.Add(snapshot.ParseError);
                return snapshot;
            }

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (Exception ex)
            {
                snapshot.ParseError = "save.json is not valid JSON: " + ex.Message;
                snapshot.Warnings.Add(snapshot.ParseError);
                return snapshot;
            }

            snapshot.Raw = root;
            ReadVersion(root, snapshot);
            ReadWorldSize(root, snapshot);
            ReadDrone(root, snapshot);
            ReadInventory(root, snapshot);
            ReadUnlocks(root, snapshot);
            ReadTiles(root, snapshot);

            if (!snapshot.InventoryRecognized)
            {
                snapshot.Warnings.Add("No inventory values were recognized.");
            }

            if (!snapshot.UnlocksRecognized)
            {
                snapshot.Warnings.Add("No unlock values were recognized.");
            }

            return snapshot;
        }

        public SaveSnapshot ParseFile(string path)
        {
            var snapshot = new SaveSnapshot
            {
                SavePath = path ?? "",
                SaveName = Path.GetFileName(Path.GetDirectoryName(path) ?? "")
            };

            try
            {
                return Parse(File.ReadAllText(path), path ?? "", snapshot.SaveName);
            }
            catch (Exception ex)
            {
                snapshot.ParseError = "Could not read save.json: " + ex.Message;
                snapshot.Warnings.Add(snapshot.ParseError);
                return snapshot;
            }
        }

        private static void ReadVersion(JObject root, SaveSnapshot snapshot)
        {
            foreach (var token in FindDeep(root, new[] { "version", "saveVersion", "gameVersion", "save_version" }, 5))
            {
                if (token.Type != JTokenType.Object && token.Type != JTokenType.Array)
                {
                    snapshot.SaveVersion = token.ToString();
                    return;
                }
            }
        }

        private static void ReadWorldSize(JObject root, SaveSnapshot snapshot)
        {
            foreach (var token in FindDeep(root, WorldSizeKeys, 5))
            {
                if (TryInt(token, out var size) && size > 0)
                {
                    snapshot.WorldSize = size;
                    return;
                }
            }
        }

        private static void ReadDrone(JObject root, SaveSnapshot snapshot)
        {
            foreach (var token in FindDeep(root, new[] { "drone", "player", "position", "farmer" }, 4))
            {
                if (token is JObject obj &&
                    TryInt(Find(obj, "x"), out var x) &&
                    TryInt(Find(obj, "y"), out var y))
                {
                    snapshot.DroneX = x;
                    snapshot.DroneY = y;
                    return;
                }
            }
        }

        private static void ReadInventory(JObject root, SaveSnapshot snapshot)
        {
            var recognized = false;
            foreach (var token in FindDeep(root, InventoryKeys, 6))
            {
                recognized = true;
                ReadInventoryToken(token, snapshot.Inventory);
            }

            snapshot.InventoryRecognized = recognized;
        }

        private static void ReadInventoryToken(JToken token, IDictionary<string, double> target)
        {
            if (token is JObject obj)
            {
                foreach (var key in new[] { "serializeList", "items", "entries", "values", "list" })
                {
                    var nested = Find(obj, key);
                    if (nested is JArray || nested is JObject)
                    {
                        ReadInventoryToken(nested!, target);
                    }
                }

                ReadNumberMap(obj, target);
                return;
            }

            if (token is JArray array)
            {
                foreach (var item in array)
                {
                    if (item is JObject itemObject)
                    {
                        var name = StringOrNull(Find(itemObject, "name") ??
                                                Find(itemObject, "item") ??
                                                Find(itemObject, "key") ??
                                                Find(itemObject, "id") ??
                                                Find(itemObject, "type"));
                        var amount = Find(itemObject, "amount") ??
                                     Find(itemObject, "count") ??
                                     Find(itemObject, "nr") ??
                                     Find(itemObject, "value") ??
                                     Find(itemObject, "quantity");
                        if (!string.IsNullOrWhiteSpace(name) && TryDouble(amount, out var value))
                        {
                            target[SaveSnapshot.Normalize(name!)] = value;
                        }
                        else
                        {
                            ReadNumberMap(itemObject, target);
                        }

                        continue;
                    }

                    if (item is JArray pair && pair.Count >= 2)
                    {
                        var name = pair[0]?.ToString();
                        if (!string.IsNullOrWhiteSpace(name) && TryDouble(pair[1], out var value))
                        {
                            target[SaveSnapshot.Normalize(name!)] = value;
                        }
                    }
                }
            }
        }

        private static void ReadUnlocks(JObject root, SaveSnapshot snapshot)
        {
            var recognized = false;
            foreach (var token in FindDeep(root, UnlockKeys, 6))
            {
                recognized = true;
                ReadUnlockToken(token, snapshot.Unlocks);
            }

            snapshot.UnlocksRecognized = recognized;
        }

        private static void ReadUnlockToken(JToken token, IDictionary<string, int> target)
        {
            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    if (property.Value.Type == JTokenType.Boolean)
                    {
                        AddUnlock(target, property.Name, property.Value.Value<bool>() ? 1 : 0);
                        continue;
                    }

                    if (TryInt(property.Value, out var level))
                    {
                        AddUnlock(target, property.Name, level);
                        continue;
                    }

                    if (property.Value is JObject nested)
                    {
                        var levelToken = Find(nested, "level") ?? Find(nested, "value") ?? Find(nested, "count");
                        if (TryInt(levelToken, out var nestedLevel))
                        {
                            AddUnlock(target, property.Name, nestedLevel);
                        }
                    }
                }

                return;
            }

            if (token is JArray array)
            {
                foreach (var item in array)
                {
                    if (item is JObject itemObject)
                    {
                        var name = StringOrNull(Find(itemObject, "name") ??
                                                Find(itemObject, "unlock") ??
                                                Find(itemObject, "key") ??
                                                Find(itemObject, "id"));
                        var level = Find(itemObject, "level") ??
                                    Find(itemObject, "value") ??
                                    Find(itemObject, "count");
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            AddUnlock(target, name!, TryInt(level, out var parsed) ? parsed : 1);
                        }

                        continue;
                    }

                    var text = item?.ToString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        AddUnlock(target, text!, 1);
                    }
                }
            }
        }

        private static void AddUnlock(IDictionary<string, int> target, string rawName, int level)
        {
            var name = (rawName ?? "").Trim();
            if (name.Length == 0)
            {
                return;
            }

            var suffixLevel = 0;
            var underscore = name.LastIndexOf('_');
            if (underscore > 0 &&
                int.TryParse(name.Substring(underscore + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSuffix))
            {
                suffixLevel = parsedSuffix;
                name = name.Substring(0, underscore);
            }

            var finalLevel = level;
            if (suffixLevel > 0 && finalLevel <= 1)
            {
                finalLevel = suffixLevel;
            }
            else if (suffixLevel > finalLevel)
            {
                finalLevel = suffixLevel;
            }

            var key = SaveSnapshot.Normalize(name);
            if (!target.TryGetValue(key, out var existing) || finalLevel > existing)
            {
                target[key] = finalLevel;
            }
        }

        private static void ReadTiles(JObject root, SaveSnapshot snapshot)
        {
            foreach (var token in FindDeep(root, TileKeys, 5))
            {
                if (!(token is JArray array) || array.Count == 0)
                {
                    continue;
                }

                foreach (var item in array.OfType<JObject>())
                {
                    snapshot.Tiles.Add(new TileSnapshot
                    {
                        X = IntOrZero(Find(item, "x")),
                        Y = IntOrZero(Find(item, "y")),
                        Ground = StringOrEmpty(Find(item, "ground") ?? Find(item, "groundType")),
                        Entity = StringOrNull(Find(item, "entity") ?? Find(item, "entityType")),
                        Growth = DoubleOrZero(Find(item, "growth") ?? Find(item, "growthProgress")),
                        Water = DoubleOrZero(Find(item, "water") ?? Find(item, "waterLevel"))
                    });
                }

                if (snapshot.Tiles.Count > 0)
                {
                    return;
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

        private static IEnumerable<JToken> FindDeep(JToken root, IEnumerable<string> names, int maxDepth)
        {
            var wanted = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<(JToken Token, int Depth)>();
            queue.Enqueue((root, 0));

            while (queue.Count > 0)
            {
                var (token, depth) = queue.Dequeue();
                if (depth > maxDepth)
                {
                    continue;
                }

                if (token is JObject obj)
                {
                    foreach (var property in obj.Properties())
                    {
                        if (wanted.Contains(property.Name))
                        {
                            yield return property.Value;
                            continue;
                        }

                        if (depth < maxDepth)
                        {
                            queue.Enqueue((property.Value, depth + 1));
                        }
                    }
                }
                else if (token is JArray array && depth < maxDepth)
                {
                    foreach (var item in array)
                    {
                        queue.Enqueue((item, depth + 1));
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
}
