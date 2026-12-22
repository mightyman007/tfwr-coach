using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace TFWRCoach.Plugin
{
    public sealed class SaveFolderInfo
    {
        public string Path { get; set; } = "";
        public string Name { get; set; } = "";
        public string SaveJsonPath { get; set; } = "";
        public DateTime LastWriteUtc { get; set; }
        public List<string> CodeFiles { get; } = new List<string>();
    }

    public sealed class SaveDiscovery
    {
        public string PersistentDataPath { get; set; } = "";
        public string SavesPath { get; set; } = "";
        public List<SaveFolderInfo> Saves { get; } = new List<SaveFolderInfo>();
        public SaveFolderInfo? Active { get; set; }
        public string? Error { get; set; }
        public List<string> SchemaKeys { get; } = new List<string>();

        public string ToLogString()
        {
            var builder = new StringBuilder();
            builder.AppendLine("TFWR Coach save discovery:");
            builder.AppendLine("  persistentDataPath: " + PersistentDataPath);
            builder.AppendLine("  savesPath: " + SavesPath);
            builder.AppendLine("  saves found: " + Saves.Count);
            if (!string.IsNullOrEmpty(Error))
            {
                builder.AppendLine("  error: " + Error);
            }

            if (Active != null)
            {
                builder.AppendLine("  active: " + Active.Name);
                builder.AppendLine("  save.json: " + Active.SaveJsonPath);
                builder.AppendLine("  code files: " + string.Join(", ", Active.CodeFiles.Select(Path.GetFileName)));
                builder.AppendLine("  schema keys: " + string.Join(", ", SchemaKeys));
            }

            return builder.ToString();
        }
    }

    public static class SaveLocator
    {
        public static SaveDiscovery Discover(bool includeSchema = false)
        {
            var discovery = new SaveDiscovery();
            try
            {
                discovery.PersistentDataPath = Application.persistentDataPath ?? "";
                discovery.SavesPath = Path.Combine(discovery.PersistentDataPath, "Saves");
                if (!Directory.Exists(discovery.SavesPath))
                {
                    discovery.Error = "Saves directory not found at " + discovery.SavesPath;
                    return discovery;
                }

                foreach (var directory in Directory.GetDirectories(discovery.SavesPath))
                {
                    var saveJson = Path.Combine(directory, "save.json");
                    if (!File.Exists(saveJson))
                    {
                        continue;
                    }

                    var info = new SaveFolderInfo
                    {
                        Path = directory,
                        Name = Path.GetFileName(directory),
                        SaveJsonPath = saveJson,
                        LastWriteUtc = File.GetLastWriteTimeUtc(saveJson)
                    };
                    info.CodeFiles.AddRange(Directory
                        .GetFiles(directory, "*.py", SearchOption.TopDirectoryOnly)
                        .Where(f => !string.Equals(Path.GetFileName(f), "__builtins__.py", StringComparison.OrdinalIgnoreCase)));
                    discovery.Saves.Add(info);
                }

                discovery.Active = discovery.Saves
                    .OrderByDescending(s => s.LastWriteUtc)
                    .FirstOrDefault();

                if (discovery.Active == null)
                {
                    discovery.Error = "No save folders containing save.json were found.";
                    return discovery;
                }

                if (includeSchema)
                {
                    ReadSchema(discovery.Active.SaveJsonPath, discovery.SchemaKeys);
                }
            }
            catch (Exception ex)
            {
                discovery.Error = ex.GetType().Name + ": " + ex.Message;
            }

            return discovery;
        }

        public static List<string> ReadSchemaKeys(string saveJsonPath)
        {
            var keys = new List<string>();
            ReadSchema(saveJsonPath, keys);
            return keys;
        }

        private static void ReadSchema(string saveJsonPath, List<string> keys)
        {
            try
            {
                var root = JObject.Parse(File.ReadAllText(saveJsonPath));
                keys.Clear();
                foreach (var property in root.Properties().Take(40))
                {
                    keys.Add(property.Name + ":" + property.Value.Type);
                }
            }
            catch (Exception ex)
            {
                keys.Add("schema-unavailable:" + ex.GetType().Name);
            }
        }
    }
}
