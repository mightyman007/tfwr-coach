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
        public bool BaselineUnlocksRecognized { get; set; }
        public string BaselineCodeHash { get; set; } = "";
        public int? BaselineWorldSize { get; set; }
        public int? BaselineDroneX { get; set; }
        public int? BaselineDroneY { get; set; }
        public bool BaselineInventoryRecognized { get; set; }
        public Dictionary<string, double> CumulativeGains { get; set; } =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> LastInventory { get; set; } =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public bool LastInventoryInitialized { get; set; }

        public SaveSnapshot ToBaselineSnapshot(string savePath, string saveName)
        {
            var snapshot = new SaveSnapshot
            {
                SavePath = savePath,
                SaveName = saveName,
                WorldSize = BaselineWorldSize,
                DroneX = BaselineDroneX,
                DroneY = BaselineDroneY,
                InventoryRecognized = BaselineInventoryRecognized,
                UnlocksRecognized = BaselineUnlocksRecognized || BaselineUnlocks.Count > 0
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
        public int SelectedLessonId { get; set; }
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

        public string? LoadWarning { get; private set; }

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

        public int GetSelectedLesson(string savePath, string saveName)
        {
            lock (_gate)
            {
                return GetSave(savePath, saveName).SelectedLessonId;
            }
        }

        public void SetSelectedLesson(string savePath, string saveName, int lessonId)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                if (save.SelectedLessonId == lessonId)
                {
                    return;
                }

                var previous = save.SelectedLessonId;
                save.SelectedLessonId = lessonId;
                try
                {
                    Save();
                }
                catch
                {
                    save.SelectedLessonId = previous;
                    throw;
                }
            }
        }

        public LessonProgressState ActivateLesson(
            string savePath,
            string saveName,
            int lessonId,
            SaveSnapshot baseline,
            string baselineCodeHash,
            bool force = false)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                if (save.Lessons.TryGetValue(lessonId, out var existing))
                {
                    if (!force)
                    {
                        return existing;
                    }

                    save.Lessons.Remove(lessonId);
                }

                var state = new LessonProgressState
                {
                    ActivatedAt = DateTimeOffset.UtcNow
                };
                save.Lessons[lessonId] = state;

                state.BaselineInventory = new Dictionary<string, double>(
                    baseline.Inventory, StringComparer.OrdinalIgnoreCase);
                state.BaselineUnlocks = new Dictionary<string, int>(
                    baseline.Unlocks, StringComparer.OrdinalIgnoreCase);
                state.BaselineUnlocksRecognized = baseline.UnlocksRecognized;
                state.BaselineCodeHash = baselineCodeHash ?? "";
                state.BaselineWorldSize = baseline.WorldSize;
                state.BaselineDroneX = baseline.DroneX;
                state.BaselineDroneY = baseline.DroneY;
                state.BaselineInventoryRecognized = baseline.InventoryRecognized;
                state.CumulativeGains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                state.LastInventory = new Dictionary<string, double>(baseline.Inventory, StringComparer.OrdinalIgnoreCase);
                state.LastInventoryInitialized = true;
                Save();
                return state;
            }
        }

        public LessonProgressState ReplayLesson(
            string savePath,
            string saveName,
            int lessonId,
            SaveSnapshot baseline,
            string baselineCodeHash)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                save.Lessons.Remove(lessonId);
                return ActivateLesson(savePath, saveName, lessonId, baseline, baselineCodeHash, force: true);
            }
        }

        public LessonProgressState? UpdateGains(
            string savePath,
            string saveName,
            int lessonId,
            SaveSnapshot current)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                if (!save.Lessons.TryGetValue(lessonId, out var state) || state.Completed)
                {
                    return state;
                }

                if (!state.BaselineInventoryRecognized || !current.InventoryRecognized)
                {
                    return state;
                }

                var previousLast = CopyInventory(state.LastInventory);
                var previousGains = CopyInventory(state.CumulativeGains);
                var previousInitialized = state.LastInventoryInitialized;

                if (!state.LastInventoryInitialized && previousLast.Count == 0)
                {
                    state.LastInventory = CopyInventory(current.Inventory);
                    state.CumulativeGains = previousGains;
                    state.LastInventoryInitialized = true;
                    try
                    {
                        Save();
                    }
                    catch
                    {
                        RestoreGains(state, previousLast, previousGains, previousInitialized);
                        throw;
                    }

                    return state;
                }

                state.LastInventoryInitialized = true;
                if (state.LastInventory == null)
                {
                    state.LastInventory = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                }

                if (state.CumulativeGains == null)
                {
                    state.CumulativeGains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                }

                var keys = new HashSet<string>(state.LastInventory.Keys, StringComparer.OrdinalIgnoreCase);
                foreach (var key in current.Inventory.Keys)
                {
                    keys.Add(key);
                }

                var changed = !previousInitialized;
                foreach (var key in keys)
                {
                    var previous = state.LastInventory.TryGetValue(key, out var p) ? p : 0d;
                    var now = current.Inventory.TryGetValue(key, out var c) ? c : 0d;
                    if (now > previous)
                    {
                        var gain = now - previous;
                        var existing = state.CumulativeGains.TryGetValue(key, out var g) ? g : 0d;
                        state.CumulativeGains[key] = existing + gain;
                        changed = true;
                    }

                    if (Math.Abs(now - previous) > 0.0001)
                    {
                        state.LastInventory[key] = now;
                        changed = true;
                    }
                }

                if (changed)
                {
                    try
                    {
                        Save();
                    }
                    catch
                    {
                        RestoreGains(state, previousLast, previousGains, previousInitialized);
                        throw;
                    }
                }

                return state;
            }
        }

        public bool SyncLessonInventory(
            string savePath,
            string saveName,
            int lessonId,
            SaveSnapshot current)
        {
            lock (_gate)
            {
                var save = GetSave(savePath, saveName);
                if (!save.Lessons.TryGetValue(lessonId, out var state) || state.Completed)
                {
                    return false;
                }

                if (!current.InventoryRecognized)
                {
                    return false;
                }

                var previousLast = CopyInventory(state.LastInventory);
                var previousInitialized = state.LastInventoryInitialized;
                state.LastInventory = CopyInventory(current.Inventory);
                state.LastInventoryInitialized = true;
                try
                {
                    Save();
                }
                catch
                {
                    state.LastInventory = previousLast;
                    state.LastInventoryInitialized = previousInitialized;
                    throw;
                }

                return true;
            }
        }

        private static Dictionary<string, double> CopyInventory(IDictionary<string, double>? source)
        {
            return source == null
                ? new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, double>(source, StringComparer.OrdinalIgnoreCase);
        }

        private static void RestoreGains(
            LessonProgressState state,
            Dictionary<string, double> lastInventory,
            Dictionary<string, double> cumulativeGains,
            bool initialized)
        {
            state.LastInventory = lastInventory;
            state.CumulativeGains = cumulativeGains;
            state.LastInventoryInitialized = initialized;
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

                if (state.Completed)
                {
                    return;
                }

                var wasCompleted = state.Completed;
                var previousCompletedAt = state.CompletedAt;
                state.Completed = true;
                state.CompletedAt = DateTimeOffset.UtcNow;
                try
                {
                    Save();
                }
                catch
                {
                    state.Completed = wasCompleted;
                    state.CompletedAt = previousCompletedAt;
                    throw;
                }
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

        public void ResetSave(string savePath, string saveName)
        {
            lock (_gate)
            {
                var id = BuildSaveId(savePath, saveName);
                if (!_document.Saves.TryGetValue(id, out var removed))
                {
                    return;
                }

                _document.Saves.Remove(id);
                try
                {
                    Save();
                }
                catch
                {
                    _document.Saves[id] = removed;
                    throw;
                }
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
                var backup = _path + ".bak";
                File.WriteAllText(temp, json, new UTF8Encoding(false));

                if (File.Exists(_path))
                {
                    try
                    {
                        File.Replace(temp, _path, backup, ignoreMetadataErrors: true);
                        CopyLatestToBackup(backup);
                        return;
                    }
                    catch
                    {
                        try
                        {
                            File.Copy(_path, backup, overwrite: true);
                        }
                        catch
                        {
                            // A backup failure must not prevent the new progress from landing.
                        }

                        try
                        {
                            File.Delete(_path);
                        }
                        catch
                        {
                            // Fall through to the move attempt; it will report the real error.
                        }
                    }
                }

                File.Move(temp, _path);
                CopyLatestToBackup(backup);
            }
        }

        private void CopyLatestToBackup(string backup)
        {
            try
            {
                File.Copy(_path, backup, overwrite: true);
            }
            catch
            {
                // The primary file is valid; a missing backup is a degraded but safe state.
            }
        }

        private ProgressDocument Load()
        {
            if (TryLoad(_path, out var document))
            {
                return document;
            }

            var backup = _path + ".bak";
            var mainInvalid = File.Exists(_path);
            if (mainInvalid)
            {
                try
                {
                    var corrupt = _path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                    File.Move(_path, corrupt);
                    LoadWarning = "progress.json was unreadable; preserved as " + Path.GetFileName(corrupt) + ".";
                }
                catch
                {
                    LoadWarning = "progress.json was unreadable and could not be preserved.";
                }
            }

            if (TryLoad(backup, out document))
            {
                LoadWarning = (LoadWarning == null ? "" : LoadWarning + " ") + "Recovered progress from progress.json.bak.";
                return document;
            }

            return new ProgressDocument();
        }

        private static bool TryLoad(string path, out ProgressDocument document)
        {
            document = new ProgressDocument();
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                var json = File.ReadAllText(path);
                var parsed = JsonConvert.DeserializeObject<ProgressDocument>(json);
                if (parsed == null || parsed.Saves == null)
                {
                    return false;
                }

                document = parsed;
                return true;
            }
            catch
            {
                return false;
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
