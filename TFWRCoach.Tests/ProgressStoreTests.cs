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
    public void ResetSaveClearsOnlyTargetSaveLessons()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            store.ActivateLesson("/saves/A", "A", 1, new SaveSnapshot(), "hash");
            store.CompleteLesson("/saves/A", "A", 1);
            store.ActivateLesson("/saves/B", "B", 1, new SaveSnapshot(), "hash");
            store.CompleteLesson("/saves/B", "B", 1);

            store.ResetSave("/saves/A", "A");

            var reloaded = new ProgressStore(path);
            Assert.Null(reloaded.GetLesson("/saves/A", "A", 1));
            Assert.True(reloaded.GetLesson("/saves/B", "B", 1)!.Completed);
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
    public void BaselineRoundTripPreservesUnlockRecognition()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true, UnlocksRecognized = true };
            baseline.Unlocks["expand"] = 5;
            store.ActivateLesson("/saves/A", "A", 4, baseline, "hash");

            var reloaded = new ProgressStore(path);
            var restored = reloaded.GetLesson("/saves/A", "A", 4)!.ToBaselineSnapshot("/saves/A", "A");
            Assert.True(restored.UnlocksRecognized);
            Assert.Equal(5, restored.Unlock("expand"));

            var legacy = reloaded.GetLesson("/saves/A", "A", 4)!;
            legacy.BaselineUnlocksRecognized = false;
            Assert.True(legacy.ToBaselineSnapshot("/saves/A", "A").UnlocksRecognized);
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

    [Fact]
    public void GainsCountIncreasesAndIgnoreSpending()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 100;
            store.ActivateLesson("/saves/A", "A", 1, baseline, "hash");

            var earned = new SaveSnapshot { InventoryRecognized = true };
            earned.Inventory["Hay"] = 110;
            store.UpdateGains("/saves/A", "A", 1, earned);
            Assert.Equal(10, store.GetLesson("/saves/A", "A", 1)!.CumulativeGains["hay"]);

            var spent = new SaveSnapshot { InventoryRecognized = true };
            spent.Inventory["Hay"] = 50;
            store.UpdateGains("/saves/A", "A", 1, spent);
            var state = store.GetLesson("/saves/A", "A", 1)!;
            Assert.Equal(10, state.CumulativeGains["hay"]);
            Assert.Equal(50, state.LastInventory["hay"]);

            var earnedAgain = new SaveSnapshot { InventoryRecognized = true };
            earnedAgain.Inventory["Hay"] = 55;
            store.UpdateGains("/saves/A", "A", 1, earnedAgain);
            Assert.Equal(15, store.GetLesson("/saves/A", "A", 1)!.CumulativeGains["hay"]);

            var reloaded = new ProgressStore(path);
            Assert.Equal(15, reloaded.GetLesson("/saves/A", "A", 1)!.CumulativeGains["hay"]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SpendingBeforeReachingGoalDoesNotReduceProgress()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 100;
            store.ActivateLesson("/saves/A", "A", 3, baseline, "hash");

            var afterSpend = new SaveSnapshot { InventoryRecognized = true };
            afterSpend.Inventory["Hay"] = 40;
            store.UpdateGains("/saves/A", "A", 3, afterSpend);
            Assert.Equal(0, store.GetLesson("/saves/A", "A", 3)!.CumulativeGains.GetValueOrDefault("hay"));

            var afterHarvest = new SaveSnapshot { InventoryRecognized = true };
            afterHarvest.Inventory["Hay"] = 50;
            var state = store.UpdateGains("/saves/A", "A", 3, afterHarvest)!;
            Assert.Equal(10, state.CumulativeGains["hay"]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SyncLessonInventoryDropsAwayGains()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 100;
            store.ActivateLesson("/saves/A", "A", 3, baseline, "hash");

            var whileViewing = new SaveSnapshot { InventoryRecognized = true };
            whileViewing.Inventory["Hay"] = 104;
            store.UpdateGains("/saves/A", "A", 3, whileViewing);
            Assert.Equal(4, store.GetLesson("/saves/A", "A", 3)!.CumulativeGains["hay"]);

            var away = new SaveSnapshot { InventoryRecognized = true };
            away.Inventory["Hay"] = 150;
            Assert.True(store.SyncLessonInventory("/saves/A", "A", 3, away));
            var state = store.GetLesson("/saves/A", "A", 3)!;
            Assert.Equal(4, state.CumulativeGains["hay"]);
            Assert.Equal(150, state.LastInventory["hay"]);

            var next = new SaveSnapshot { InventoryRecognized = true };
            next.Inventory["Hay"] = 153;
            store.UpdateGains("/saves/A", "A", 3, next);
            Assert.Equal(7, store.GetLesson("/saves/A", "A", 3)!.CumulativeGains["hay"]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FailedResetSaveRollsBackInMemory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        var blocker = path + ".tmp";
        try
        {
            var store = new ProgressStore(path);
            store.ActivateLesson("/saves/A", "A", 1, new SaveSnapshot(), "hash");
            store.CompleteLesson("/saves/A", "A", 1);
            Directory.CreateDirectory(blocker);

            Assert.ThrowsAny<Exception>(() => store.ResetSave("/saves/A", "A"));

            Assert.True(store.GetLesson("/saves/A", "A", 1)!.Completed);
        }
        finally
        {
            if (Directory.Exists(blocker))
            {
                Directory.Delete(blocker);
            }

            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SelectedLessonPersistsPerSave()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            store.SetSelectedLesson("/saves/A", "A", 2);
            store.SetSelectedLesson("/saves/B", "B", 3);

            var reloaded = new ProgressStore(path);
            Assert.Equal(2, reloaded.GetSelectedLesson("/saves/A", "A"));
            Assert.Equal(3, reloaded.GetSelectedLesson("/saves/B", "B"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ForceReactivateReplacesUnrecognizedBaseline()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var bad = new SaveSnapshot { InventoryRecognized = false };
            store.ActivateLesson("/saves/A", "A", 1, bad, "hash");

            var good = new SaveSnapshot { InventoryRecognized = true };
            good.Inventory["Hay"] = 77;
            store.ActivateLesson("/saves/A", "A", 1, good, "hash2", force: true);

            var state = store.GetLesson("/saves/A", "A", 1)!;
            Assert.True(state.BaselineInventoryRecognized);
            Assert.Equal(77, state.ToBaselineSnapshot("/saves/A", "A").Item("Hay"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void GainsContinueAfterReloadWithoutSync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 100;
            store.ActivateLesson("/saves/A", "A", 3, baseline, "hash");

            var first = new SaveSnapshot { InventoryRecognized = true };
            first.Inventory["Hay"] = 110;
            store.UpdateGains("/saves/A", "A", 3, first);
            Assert.Equal(10, store.GetLesson("/saves/A", "A", 3)!.CumulativeGains["hay"]);

            var reloaded = new ProgressStore(path);
            var second = new SaveSnapshot { InventoryRecognized = true };
            second.Inventory["Hay"] = 125;
            reloaded.UpdateGains("/saves/A", "A", 3, second);

            var state = reloaded.GetLesson("/saves/A", "A", 3)!;
            Assert.Equal(25, state.CumulativeGains["hay"]);
            Assert.True(state.LastInventoryInitialized);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LegacyProgressWithEmptyLastInventoryDoesNotCountExistingStock()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 100;
            store.ActivateLesson("/saves/A", "A", 1, baseline, "hash");

            var state = store.GetLesson("/saves/A", "A", 1)!;
            state.LastInventory.Clear();
            state.LastInventoryInitialized = false;
            store.Save();

            var reloaded = new ProgressStore(path);
            var current = new SaveSnapshot { InventoryRecognized = true };
            current.Inventory["Hay"] = 500;
            reloaded.UpdateGains("/saves/A", "A", 1, current);

            var updated = reloaded.GetLesson("/saves/A", "A", 1)!;
            Assert.False(updated.CumulativeGains.ContainsKey("hay"));
            Assert.Equal(500, updated.LastInventory["hay"]);
            Assert.True(updated.LastInventoryInitialized);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FailedGainSaveRollsBackInMemory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-progress-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "progress.json");
        var blocker = path + ".tmp";
        try
        {
            var store = new ProgressStore(path);
            var baseline = new SaveSnapshot { InventoryRecognized = true };
            baseline.Inventory["Hay"] = 100;
            store.ActivateLesson("/saves/A", "A", 1, baseline, "hash");

            Directory.CreateDirectory(blocker);
            var current = new SaveSnapshot { InventoryRecognized = true };
            current.Inventory["Hay"] = 150;
            Assert.ThrowsAny<Exception>(() => store.UpdateGains("/saves/A", "A", 1, current));

            var state = store.GetLesson("/saves/A", "A", 1)!;
            Assert.False(state.CumulativeGains.ContainsKey("hay"));
            Assert.Equal(100, state.LastInventory["hay"]);

            Directory.Delete(blocker);
            store.UpdateGains("/saves/A", "A", 1, current);
            Assert.Equal(50, store.GetLesson("/saves/A", "A", 1)!.CumulativeGains["hay"]);
        }
        finally
        {
            if (Directory.Exists(blocker))
            {
                Directory.Delete(blocker);
            }

            Directory.Delete(dir, recursive: true);
        }
    }
}
