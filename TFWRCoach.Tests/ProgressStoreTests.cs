using System;
using System.IO;
using TFWRCoach.Core.Code;
using TFWRCoach.Core.Lessons;
using TFWRCoach.Core.Progress;
using TFWRCoach.Core.Save;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class ProgressStoreTests
{
    [Fact]
    public void CompletesAndReloadsPerSave()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot();
            baseline.Inventory["Hay"] = 5;
            baseline.Unlocks["Loops"] = 1;

            store.ActivateLesson("/saves/A", "A", 3, baseline, "hash-a");
            store.CompleteLesson("/saves/A", "A", 3);
            store.ActivateLesson("/saves/B", "B", 1, baseline, "hash-b");

            var reloaded = new ProgressStore(path);
            Assert.True(reloaded.GetLesson("/saves/A", "A", 3)!.Completed);
            Assert.False(reloaded.GetLesson("/saves/B", "B", 1)!.Completed);
            Assert.Null(reloaded.GetLesson("/saves/B", "B", 3));

            var saved = reloaded.GetLesson("/saves/A", "A", 3)!;
            Assert.Equal(5, saved.ToBaselineSnapshot("/saves/A", "A").Item("Hay"));
            Assert.Equal(1, saved.ToBaselineSnapshot("/saves/A", "A").Unlock("Loops"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ResetLessonClearsCompletion()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            store.ActivateLesson("/saves/A", "A", 1, new SaveSnapshot(), "hash");
            store.CompleteLesson("/saves/A", "A", 1);
            store.ResetLesson("/saves/A", "A", 1);

            Assert.Null(store.GetLesson("/saves/A", "A", 1));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SaveIdsAreStableAndDistinct()
    {
        var a = ProgressStore.BuildSaveId("/saves/A", "A");
        var b = ProgressStore.BuildSaveId("/saves/A", "A");
        var c = ProgressStore.BuildSaveId("/saves/B", "B");

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void ReactivatingACompletedLessonDoesNotWipeIt()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot();
            baseline.Inventory["Hay"] = 5;
            store.ActivateLesson("/saves/A", "A", 1, baseline, "hash");
            store.CompleteLesson("/saves/A", "A", 1);

            var changed = new SaveSnapshot();
            changed.Inventory["Hay"] = 999;
            store.ActivateLesson("/saves/A", "A", 1, changed, "new-hash");

            var state = store.GetLesson("/saves/A", "A", 1)!;
            Assert.True(state.Completed);
            Assert.Equal(5, state.ToBaselineSnapshot("/saves/A", "A").Item("Hay"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ReplayClearsCompletionAndRefreshesBaseline()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            store.ActivateLesson("/saves/A", "A", 1, new SaveSnapshot(), "hash");
            store.CompleteLesson("/saves/A", "A", 1);

            var refreshed = new SaveSnapshot();
            refreshed.Inventory["Hay"] = 42;
            var state = store.ReplayLesson("/saves/A", "A", 1, refreshed, "new-hash");

            Assert.False(state.Completed);
            Assert.Equal(42, state.ToBaselineSnapshot("/saves/A", "A").Item("Hay"));
            Assert.Equal("new-hash", state.BaselineCodeHash);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BaselineRoundTripPreservesInventoryRecognition()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 5;
            store.ActivateLesson("/saves/A", "A", 1, baseline, "hash");

            var reloaded = new ProgressStore(path);
            var restored = reloaded.GetLesson("/saves/A", "A", 1)!.ToBaselineSnapshot("/saves/A", "A");
            Assert.True(restored.InventoryRecognized);

            var current = new SaveSnapshot { InventoryRecognized = true };
            current.Inventory["Hay"] = 15;
            var report = new CodeReport();
            var file = new CodeFileReport { FileName = "main.py" };
            file.Tokens.AddRange(CodeScanner.Tokenize("harvest()\n"));
            report.Files.Add(file);
            var evaluation = new LessonEvaluator().Evaluate(
                LessonCatalog.Get(1)!,
                new LessonContext { Baseline = restored, Current = current, Code = report, CodeChangedSinceBaseline = true });
            Assert.True(evaluation.Complete);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ActivatingAnUnfinishedLessonAgainDoesNotResetItsBaseline()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var first = new SaveSnapshot { InventoryRecognized = true };
            first.Inventory["Hay"] = 5;
            store.ActivateLesson("/saves/A", "A", 1, first, "hash");

            var second = new SaveSnapshot { InventoryRecognized = true };
            second.Inventory["Hay"] = 50;
            store.ActivateLesson("/saves/A", "A", 1, second, "hash2");

            var state = store.GetLesson("/saves/A", "A", 1)!;
            Assert.Equal(5, state.ToBaselineSnapshot("/saves/A", "A").Item("Hay"));
            Assert.Equal("hash", state.BaselineCodeHash);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void CorruptProgressRecoversFromBackup()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            store.ActivateLesson("/saves/A", "A", 1, new SaveSnapshot(), "hash");
            store.CompleteLesson("/saves/A", "A", 1);
            Assert.True(File.Exists(path + ".bak"));

            File.WriteAllText(path, "{corrupt");
            var reloaded = new ProgressStore(path);

            Assert.True(reloaded.GetLesson("/saves/A", "A", 1)!.Completed);
            Assert.NotNull(reloaded.LoadWarning);
            Assert.Contains("Recovered", reloaded.LoadWarning);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
