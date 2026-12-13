using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using TFWRCoach.Core.Save;

namespace TFWRCoach.Core.Progress
{
    public sealed class LessonProgressState
    {
        public bool Completed { get; set; }
        public DateTimeOffset? ActivatedAt { get; set; }
        public DateTimeOffset? CompletedAt { get; set; }
        public Dictionary<string, double> BaselineInventory { get; set; } =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> BaselineUnlocks { get; set; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public string BaselineCodeHash { get; set; } = "";
        public int? BaselineWorldSize { get; set; }
        public int? BaselineDroneX { get; set; }
        public int? BaselineDroneY { get; set; }

        public SaveSnapshot ToBaselineSnapshot(string savePath, string saveName)
        {
            var snapshot = new SaveSnapshot
            {
                SavePath = savePath,
                SaveName = saveName,
                WorldSize = BaselineWorldSize,
                DroneX = BaselineDroneX,
                DroneY = BaselineDroneY
            };
            foreach (var pair in BaselineInventory)
            {
                snapshot.Inventory[pair.Key] = pair.Value;
            }

            foreach (var pair in BaselineUnlocks)
            {
                snapshot.Unlocks[pair.Key] = pair.Value;
            }

            return snapshot;
        }
    }

    public sealed class SaveProgressState
    {
        public string SaveName { get; set; } = "";
        public string SavePath { get; set; } = "";
        public Dictionary<int, LessonProgressState> Lessons { get; set; } =
            new Dictionary<int, LessonProgressState>();
    }

    public sealed class ProgressDocument
    {
        public int Version { get; set; } = 1;
        public Dictionary<string, SaveProgressState> Saves { get; set; } =
            new Dictionary<string, SaveProgressState>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ProgressStore
    {
        private readonly object _gate = new object();
        private readonly string _path;
        private ProgressDocument _document;

        public ProgressStore(string path)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _document = Load();
        }

        public ProgressDocument Document
        {
            get
            {
                lock (_gate)
                {
                    return _document;
                }
            }
        }

        public SaveProgressState GetSave(string savePath, string saveName)
        {
            lock (_gate)
            {
                var id = BuildSaveId(savePath, saveName);
                if (!_document.Saves.TryGetValue(id, out var state))
                {
                    state = new SaveProgressState { SaveName = saveName, SavePath = savePath };
                    _document.Saves[id] = state;
                }

                return state;
            }
        }

        public LessonProgressState? GetLesson(string savePath, string saveName, int lessonId)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                return save.Lessons.TryGetValue(lessonId, out var state) ? state : null;
            }
        }

        public LessonProgressState ActivateLesson(
            string savePath,
            string saveName,
            int lessonId,
            SaveSnapshot baseline,
            string baselineCodeHash)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                if (!save.Lessons.TryGetValue(lessonId, out var state) || state.Completed)
                {
                    state = new LessonProgressState
                    {
                        ActivatedAt = DateTimeOffset.UtcNow
                    };
                    save.Lessons[lessonId] = state;
                }

                if (state.ActivatedAt == null)
                {
                    state.ActivatedAt = DateTimeOffset.UtcNow;
                }

                state.BaselineInventory = new Dictionary<string, double>(
                    baseline.Inventory, StringComparer.OrdinalIgnoreCase);
                state.BaselineUnlocks = new Dictionary<string, int>(
                    baseline.Unlocks, StringComparer.OrdinalIgnoreCase);
                state.BaselineCodeHash = baselineCodeHash ?? "";
                state.BaselineWorldSize = baseline.WorldSize;
                state.BaselineDroneX = baseline.DroneX;
                state.BaselineDroneY = baseline.DroneY;
                Save();
                return state;
            }
        }

        public void CompleteLesson(string savePath, string saveName, int lessonId)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                if (!save.Lessons.TryGetValue(lessonId, out var state))
                {
                    state = new LessonProgressState { ActivatedAt = DateTimeOffset.UtcNow };
                    save.Lessons[lessonId] = state;
                }

                state.Completed = true;
                state.CompletedAt = DateTimeOffset.UtcNow;
                Save();
            }
        }

        public void ResetLesson(string savePath, string saveName, int lessonId)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                save.Lessons.Remove(lessonId);
                Save();
            }
        }

        public void ResetAll()
        {
            lock (_gate)
            {
                _document = new ProgressDocument();
                Save();
            }
        }

        public void Save()
        {
            lock (_gate)
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = JsonConvert.SerializeObject(_document, Formatting.Indented);
                var temp = _path + ".tmp";
                File.WriteAllText(temp, json, Encoding.UTF8);
                if (File.Exists(_path))
                {
                    File.Delete(_path);
                }

                File.Move(temp, _path);
            }
        }

        private ProgressDocument Load()
        {
            try
            {
                if (!File.Exists(_path))
                {
                    return new ProgressDocument();
                }

                var json = File.ReadAllText(_path);
                return JsonConvert.DeserializeObject<ProgressDocument>(json) ?? new ProgressDocument();
            }
            catch
            {
                return new ProgressDocument();
            }
        }

        public static string BuildSaveId(string savePath, string saveName)
        {
            var key = (savePath ?? "") + "|" + (saveName ?? "");
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
                var hex = string.Concat(hash.Take(8).Select(b => b.ToString("x2")));
                var safeName = new string((saveName ?? "save")
                    .Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
                    .ToArray());
                if (string.IsNullOrEmpty(safeName))
                {
                    safeName = "save";
                }

                return safeName + "-" + hex;
            }
        }
    }
}
