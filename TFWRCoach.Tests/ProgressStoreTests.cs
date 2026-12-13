using System;
using System.IO;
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
}
