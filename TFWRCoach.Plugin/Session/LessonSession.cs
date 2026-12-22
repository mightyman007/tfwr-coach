using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Logging;
using TFWRCoach.Core.Code;
using TFWRCoach.Core.Lessons;
using TFWRCoach.Core.Progress;
using TFWRCoach.Core.Save;

namespace TFWRCoach.Plugin.Session
{
    public sealed class LessonSession
    {
        private readonly ProgressStore _progress;
        private readonly IReadOnlyList<LessonDefinition> _lessons;
        private readonly LessonEvaluator _evaluator = new LessonEvaluator();
        private readonly SaveParser _parser = new SaveParser();
        private readonly CodeScanner _scanner = new CodeScanner();
        private readonly ManualLogSource _log;
        private string _lastSaveKey = "";
        private string _cacheSaveKey = "";
        private string _cacheSignature = "";
        private bool _cacheValid;
        private bool _syncGainsOnNextRefresh;
        private string _preferredSaveName = "";
        private string _schemaSaveKey = "";
        private List<string> _schemaKeys = new List<string>();

        public LessonSession(ProgressStore progress, IEnumerable<LessonDefinition> lessons, ManualLogSource log)
        {
            _progress = progress;
            _lessons = lessons.OrderBy(l => l.Id).ToList();
            _log = log;
            LessonId = _lessons.Count > 0 ? _lessons[0].Id : 1;
        }

        public int LessonId { get; private set; }
        public SaveDiscovery Discovery { get; private set; } = new SaveDiscovery();
        public SaveSnapshot Snapshot { get; private set; } = new SaveSnapshot();
        public CodeReport Code { get; private set; } = new CodeReport();
        public LessonEvaluation Evaluation { get; private set; } = new LessonEvaluation();
        public string? Error { get; private set; }
        public bool CodeChangedSinceBaseline { get; private set; }
        public DateTimeOffset LastRefreshUtc { get; private set; }
        public DateTime LastSaveWriteUtc { get; private set; }
        public IReadOnlyList<LessonDefinition> Lessons => _lessons;

        public LessonDefinition CurrentLesson =>
            _lessons.FirstOrDefault(l => l.Id == LessonId) ?? _lessons[0];

        public bool HasSave => Discovery.Active != null;

        public LessonProgressState? State =>
            HasSave ? _progress.GetLesson(Discovery.Active!.Path, Discovery.Active.Name, LessonId) : null;

        public bool IsLessonCompleted => State?.Completed ?? false;

        public bool IsCompleted(int lessonId)
        {
            if (!HasSave)
            {
                return false;
            }

            return _progress.GetLesson(Discovery.Active!.Path, Discovery.Active.Name, lessonId)?.Completed ?? false;
        }

        public int CompletedCount
        {
            get
            {
                if (!HasSave)
                {
                    return 0;
                }

                var save = _progress.GetSave(Discovery.Active!.Path, Discovery.Active.Name);
                return save.Lessons.Values.Count(l => l.Completed);
            }
        }

        public void Refresh(bool force = false)
        {
            try
            {
                LastRefreshUtc = DateTimeOffset.UtcNow;
                var discovery = SaveLocator.Discover();
                if (!string.IsNullOrEmpty(_preferredSaveName))
                {
                    var preferred = discovery.Saves.FirstOrDefault(
                        s => string.Equals(s.Name, _preferredSaveName, StringComparison.OrdinalIgnoreCase));
                    if (preferred != null)
                    {
                        discovery.Active = preferred;
                    }
                    else
                    {
                        _preferredSaveName = "";
                    }
                }

                if (discovery.Active != null)
                {
                    var schemaKey = discovery.Active.Path + "|" + discovery.Active.Name;
                    if (!string.Equals(schemaKey, _schemaSaveKey, StringComparison.Ordinal))
                    {
                        _schemaSaveKey = schemaKey;
                        _schemaKeys = SaveLocator.ReadSchemaKeys(discovery.Active.SaveJsonPath);
                    }

                    discovery.SchemaKeys.Clear();
                    discovery.SchemaKeys.AddRange(_schemaKeys);
                }

                Discovery = discovery;
                CodeChangedSinceBaseline = false;

                if (discovery.Active == null)
                {
                    Error = string.IsNullOrEmpty(discovery.Error) ? "No save found." : discovery.Error;
                    Evaluation = new LessonEvaluation { LessonId = LessonId };
                    Snapshot = new SaveSnapshot();
                    Code = new CodeReport();
                    _lastSaveKey = "";
                    _cacheSaveKey = "";
                    _cacheSignature = "";
                    _cacheValid = false;
                    _syncGainsOnNextRefresh = false;
                    return;
                }

                var active = discovery.Active;
                LastSaveWriteUtc = active.LastWriteUtc;

                var key = active.Path + "|" + active.Name;
                if (!string.Equals(key, _lastSaveKey, StringComparison.Ordinal))
                {
                    _lastSaveKey = key;
                    _cacheSaveKey = "";
                    _cacheSignature = "";
                    _cacheValid = false;
                    _syncGainsOnNextRefresh = false;
                    var savedLesson = _progress.GetSelectedLesson(active.Path, active.Name);
                    if (savedLesson != 0 && _lessons.Any(l => l.Id == savedLesson))
                    {
                        LessonId = savedLesson;
                    }
                    else if (_lessons.Count > 0)
                    {
                        LessonId = _lessons[0].Id;
                    }

                    _log.LogInfo("TFWR Coach tracking save " + active.Name);
                }

                var signature = BuildSignature(active);
                string? codeWarning = null;
                if (force ||
                    !_cacheValid ||
                    !string.Equals(_cacheSaveKey, key, StringComparison.Ordinal) ||
                    !string.Equals(signature, _cacheSignature, StringComparison.Ordinal))
                {
                    Snapshot = _parser.ParseFile(active.SaveJsonPath);
                    var scanned = _scanner.ScanDirectory(active.Path);
                    if (scanned.HasReadErrors && Code.Files.Count > 0 && !Code.HasReadErrors)
                    {
                        codeWarning = "Code read warning: " + string.Join("; ", scanned.Warnings);
                        _log.LogWarning("Keeping last readable code snapshot; " + codeWarning);
                    }
                    else
                    {
                        Code = scanned;
                    }

                    if (Snapshot.ParseError == null && !scanned.HasReadErrors)
                    {
                        _cacheSignature = signature;
                        _cacheSaveKey = key;
                        _cacheValid = true;
                    }
                    else
                    {
                        _cacheValid = false;
                    }
                }

                var refreshError = Snapshot.ParseError;
                if (refreshError == null && codeWarning != null)
                {
                    refreshError = codeWarning;
                }

                if (refreshError == null && !Snapshot.InventoryRecognized)
                {
                    refreshError = "Waiting for inventory data in save.json (goals need a recognized inventory).";
                }

                var activationError = EnsureActivated(active, Snapshot, Code);
                if (activationError != null)
                {
                    refreshError = refreshError == null ? activationError : refreshError;
                }

                var state = _progress.GetLesson(active.Path, active.Name, LessonId);
                if (state == null)
                {
                    Evaluation = new LessonEvaluation { LessonId = LessonId };
                    Error = refreshError;
                    return;
                }

                var baseline = state.ToBaselineSnapshot(active.Path, active.Name);
                var codeChanged = !Code.HasReadErrors &&
                    !string.Equals(
                        state.BaselineCodeHash ?? "",
                        Code.CombinedHash ?? "",
                        StringComparison.OrdinalIgnoreCase);
                CodeChangedSinceBaseline = codeChanged;

                Dictionary<string, double>? gains = null;
                if (Snapshot.ParseError == null && Snapshot.InventoryRecognized)
                {
                    try
                    {
                        if (state.Completed)
                        {
                            _syncGainsOnNextRefresh = false;
                            if (state.CumulativeGains != null)
                            {
                                gains = new Dictionary<string, double>(
                                    state.CumulativeGains, StringComparer.OrdinalIgnoreCase);
                            }
                        }
                        else
                        {
                            if (_syncGainsOnNextRefresh &&
                                _progress.SyncLessonInventory(active.Path, active.Name, LessonId, Snapshot))
                            {
                                _syncGainsOnNextRefresh = false;
                            }

                            var updated = _progress.UpdateGains(
                                active.Path, active.Name, LessonId, Snapshot);
                            if (updated?.CumulativeGains != null)
                            {
                                gains = new Dictionary<string, double>(
                                    updated.CumulativeGains, StringComparer.OrdinalIgnoreCase);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        if (refreshError == null)
                        {
                            refreshError = "Could not save progress: " + ex.Message;
                        }

                        _log.LogWarning("Could not update progress: " + ex.Message);
                    }
                }

                var evaluation = _evaluator.Evaluate(
                    CurrentLesson,
                    new LessonContext
                    {
                        Baseline = baseline,
                        Current = Snapshot,
                        Code = Code,
                        CodeChangedSinceBaseline = codeChanged,
                        Gains = gains
                    });

                if (evaluation.Complete && !state.Completed)
                {
                    try
                    {
                        _progress.CompleteLesson(active.Path, active.Name, LessonId);
                    }
                    catch (Exception ex)
                    {
                        if (refreshError == null)
                        {
                            refreshError = "Could not save progress: " + ex.Message;
                        }

                        _log.LogWarning("Could not save lesson completion: " + ex.Message);
                    }
                }

                if (state.Completed)
                {
                    evaluation.Complete = true;
                }

                Evaluation = evaluation;
                Error = refreshError;
            }
            catch (Exception ex)
            {
                Error = ex.GetType().Name + ": " + ex.Message;
                _log.LogWarning("Session refresh failed: " + ex.Message);
            }
        }

        private string? EnsureActivated(SaveFolderInfo active, SaveSnapshot snapshot, CodeReport code)
        {
            var state = _progress.GetLesson(active.Path, active.Name, LessonId);
            if (state != null && (state.Completed || state.BaselineInventoryRecognized))
            {
                return null;
            }

            if (snapshot.ParseError != null || !snapshot.InventoryRecognized || code.HasReadErrors)
            {
                return null;
            }

            try
            {
                _progress.ActivateLesson(
                    active.Path,
                    active.Name,
                    LessonId,
                    snapshot,
                    code.CombinedHash,
                    force: state != null);
                return null;
            }
            catch (Exception ex)
            {
                _log.LogWarning("Could not activate lesson " + LessonId + ": " + ex);
                return "Could not save progress: " + ex.Message;
            }
        }

        public void SelectLesson(int id)
        {
            if (_lessons.All(l => l.Id != id))
            {
                return;
            }

            LessonId = id;
            _syncGainsOnNextRefresh = true;
            if (HasSave)
            {
                try
                {
                    _progress.SetSelectedLesson(Discovery.Active!.Path, Discovery.Active.Name, id);
                }
                catch (Exception ex)
                {
                    _log.LogWarning("Could not save selected lesson: " + ex.Message);
                }
            }

            Refresh(force: true);
        }

        public bool UseAutoSave => string.IsNullOrEmpty(_preferredSaveName);

        public bool CycleSave()
        {
            if (Discovery.Saves == null || Discovery.Saves.Count == 0)
            {
                return false;
            }

            if (string.IsNullOrEmpty(_preferredSaveName))
            {
                _preferredSaveName = Discovery.Active?.Name ?? Discovery.Saves[0].Name;
            }
            else
            {
                var index = Discovery.Saves.FindIndex(
                    s => string.Equals(s.Name, _preferredSaveName, StringComparison.OrdinalIgnoreCase));
                if (index < 0 || index + 1 >= Discovery.Saves.Count)
                {
                    _preferredSaveName = "";
                }
                else
                {
                    _preferredSaveName = Discovery.Saves[index + 1].Name;
                }
            }

            Refresh(force: true);
            return true;
        }

        public bool ResetProgress()
        {
            if (!HasSave)
            {
                return false;
            }

            try
            {
                _progress.ResetSave(Discovery.Active!.Path, Discovery.Active.Name);
                _syncGainsOnNextRefresh = false;
                Refresh(force: true);
                return true;
            }
            catch (Exception ex)
            {
                Error = "Could not reset progress: " + ex.Message;
                _log.LogWarning(ex.ToString());
                return false;
            }
        }

        public void Replay()
        {
            if (!HasSave)
            {
                return;
            }

            Refresh(force: true);
            if (!HasSave || Snapshot.ParseError != null || !Snapshot.InventoryRecognized)
            {
                return;
            }

            try
            {
                _progress.ReplayLesson(
                    Discovery.Active!.Path,
                    Discovery.Active.Name,
                    LessonId,
                    Snapshot,
                    Code.CombinedHash);
                _syncGainsOnNextRefresh = false;
            }
            catch (Exception ex)
            {
                Error = "Could not reset progress: " + ex.Message;
                _log.LogWarning(ex.ToString());
            }

            Refresh(force: true);
        }

        private static string BuildSignature(SaveFolderInfo active)
        {
            var builder = new StringBuilder();
            try
            {
                var saveInfo = new FileInfo(active.SaveJsonPath);
                builder.Append(saveInfo.Exists ? saveInfo.LastWriteTimeUtc.Ticks : 0)
                    .Append(':')
                    .Append(saveInfo.Exists ? saveInfo.Length : 0);

                foreach (var file in active.CodeFiles.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var info = new FileInfo(file);
                    builder.Append('|')
                        .Append(Path.GetFileName(file))
                        .Append(':')
                        .Append(info.Exists ? info.LastWriteTimeUtc.Ticks : 0)
                        .Append(':')
                        .Append(info.Exists ? info.Length : 0);
                }
            }
            catch (Exception ex)
            {
                return "error:" + ex.GetType().Name + ":" + DateTime.UtcNow.Ticks;
            }

            return builder.ToString();
        }
    }
}
