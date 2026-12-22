using System;
using System.Collections.Generic;
using System.Linq;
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
        public DateTimeOffset LastRefreshUtc { get; private set; }
        public DateTime LastSaveWriteUtc { get; private set; }
        public IReadOnlyList<LessonDefinition> Lessons => _lessons;

        public LessonDefinition CurrentLesson =>
            _lessons.FirstOrDefault(l => l.Id == LessonId) ?? _lessons[0];

        public bool HasSave => Discovery.Active != null;

        public LessonProgressState? State =>
            HasSave ? _progress.GetLesson(Discovery.Active!.Path, Discovery.Active.Name, LessonId) : null;

        public bool IsLessonCompleted => State?.Completed ?? false;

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
                Discovery = discovery;

                if (discovery.Active == null)
                {
                    Error = string.IsNullOrEmpty(discovery.Error) ? "No save found." : discovery.Error;
                    Evaluation = new LessonEvaluation { LessonId = LessonId };
                    return;
                }

                var active = discovery.Active;
                LastSaveWriteUtc = active.LastWriteUtc;
                Snapshot = _parser.ParseFile(active.SaveJsonPath);
                Code = _scanner.ScanDirectory(active.Path);
                Error = Snapshot.ParseError;

                EnsureActivated(active, Snapshot, Code);
                var state = _progress.GetLesson(active.Path, active.Name, LessonId);
                if (state == null)
                {
                    Evaluation = new LessonEvaluation { LessonId = LessonId };
                    return;
                }

                var baseline = state.ToBaselineSnapshot(active.Path, active.Name);
                var codeChanged = !string.Equals(
                    state.BaselineCodeHash ?? "",
                    Code.CombinedHash ?? "",
                    StringComparison.OrdinalIgnoreCase);

                var evaluation = _evaluator.Evaluate(
                    CurrentLesson,
                    new LessonContext
                    {
                        Baseline = baseline,
                        Current = Snapshot,
                        Code = Code,
                        CodeChangedSinceBaseline = codeChanged
                    });

                if (evaluation.Complete && !state.Completed)
                {
                    _progress.CompleteLesson(active.Path, active.Name, LessonId);
                    state.Completed = true;
                }

                if (state.Completed)
                {
                    evaluation.Complete = true;
                }

                Evaluation = evaluation;

                var key = active.Path + "|" + active.Name;
                if (!string.Equals(key, _lastSaveKey, StringComparison.Ordinal))
                {
                    _lastSaveKey = key;
                    _log.LogInfo("TFWR Coach tracking save " + active.Name);
                }
            }
            catch (Exception ex)
            {
                Error = ex.GetType().Name + ": " + ex.Message;
                _log.LogWarning("Session refresh failed: " + ex.Message);
            }
        }

        private void EnsureActivated(SaveFolderInfo active, SaveSnapshot snapshot, CodeReport code)
        {
            var state = _progress.GetLesson(active.Path, active.Name, LessonId);
            if (state != null)
            {
                return;
            }

            try
            {
                _progress.ActivateLesson(active.Path, active.Name, LessonId, snapshot, code.CombinedHash);
            }
            catch (Exception ex)
            {
                Error = "Could not save progress: " + ex.Message;
                _log.LogWarning(ex.ToString());
            }
        }

        public void SelectLesson(int id)
        {
            if (_lessons.All(l => l.Id != id))
            {
                return;
            }

            LessonId = id;
            Refresh(force: true);
        }

        public void Replay()
        {
            if (!HasSave)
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
            }
            catch (Exception ex)
            {
                Error = "Could not reset progress: " + ex.Message;
                _log.LogWarning(ex.ToString());
            }

            Refresh(force: true);
        }
    }
}
