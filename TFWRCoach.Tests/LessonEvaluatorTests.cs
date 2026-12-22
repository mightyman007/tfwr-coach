using System.Collections.Generic;
using TFWRCoach.Core.Code;
using TFWRCoach.Core.Lessons;
using TFWRCoach.Core.Save;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class LessonEvaluatorTests
{
    private readonly LessonEvaluator _evaluator = new();

    private static LessonContext Context(
        double baselineHay,
        double currentHay,
        string code,
        bool codeChanged = true)
    {
        var baseline = new SaveSnapshot();
        baseline.Inventory["Hay"] = baselineHay;
        baseline.InventoryRecognized = true;
        var current = new SaveSnapshot();
        current.Inventory["Hay"] = currentHay;
        current.InventoryRecognized = true;

        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = code };
        file.Tokens.AddRange(CodeScanner.Tokenize(code));
        report.Files.Add(file);

        return new LessonContext
        {
            Baseline = baseline,
            Current = current,
            Code = report,
            CodeChangedSinceBaseline = codeChanged
        };
    }

    [Fact]
    public void LessonThreeCompletesWithWhileAndTenHay()
    {
        var lesson = LessonCatalog.Get(3)!;
        var result = _evaluator.Evaluate(lesson, Context(0, 10, "while True:\n    harvest()\n"));

        Assert.True(result.Complete);
        Assert.All(result.Goals, g => Assert.True(g.Satisfied, g.Detail));
    }

    [Fact]
    public void PreExistingHayDoesNotCount()
    {
        var lesson = LessonCatalog.Get(3)!;
        var result = _evaluator.Evaluate(lesson, Context(100, 105, "while True:\n    harvest()\n"));

        Assert.False(result.Complete);
        Assert.False(result.Goals.Single(g => g.Id == "state-hay").Satisfied);
    }

    [Fact]
    public void UnrecognizedInventoryCannotCompleteAStateGoal()
    {
        var lesson = LessonCatalog.Get(1)!;
        var context = Context(0, 500, "harvest()\n");
        context.Baseline.InventoryRecognized = false;
        context.Current.InventoryRecognized = true;

        var result = _evaluator.Evaluate(lesson, context);

        Assert.False(result.Complete);
        Assert.Contains("unavailable", result.Goals.Single(g => g.Id == "state-hay").Detail);
    }

    [Fact]
    public void MissingWhileLoopFails()
    {
        var lesson = LessonCatalog.Get(3)!;
        var result = _evaluator.Evaluate(lesson, Context(0, 10, "harvest()\n"));

        Assert.False(result.Complete);
        Assert.False(result.Goals.Single(g => g.Id == "code-while").Satisfied);
    }

    [Fact]
    public void LessonOneNeedsHarvestCallAndDelta()
    {
        var lesson = LessonCatalog.Get(1)!;
        var passing = _evaluator.Evaluate(lesson, Context(0, 1, "harvest()\n"));
        var failing = _evaluator.Evaluate(lesson, Context(0, 0, "do_a_flip()\n"));

        Assert.True(passing.Complete);
        Assert.False(failing.Complete);
    }

    [Fact]
    public void GainsIgnoreSpendingInEvaluation()
    {
        var lesson = LessonCatalog.Get(3)!;
        var context = Context(100, 50, "while True:\n    harvest()\n");
        context.Gains = new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["hay"] = 10 };

        var result = _evaluator.Evaluate(lesson, context);

        Assert.True(result.Complete);
        Assert.True(result.Goals.Single(g => g.Id == "state-hay").Satisfied);
        Assert.Contains("gained +10", result.Goals.Single(g => g.Id == "state-hay").Detail);
    }

    [Fact]
    public void CatalogHasUniqueLessons()
    {
        var ids = new HashSet<int>();
        foreach (var lesson in LessonCatalog.All)
        {
            Assert.True(ids.Add(lesson.Id));
            Assert.NotEmpty(lesson.Goals);
            Assert.NotEmpty(lesson.Hints);
            Assert.False(string.IsNullOrWhiteSpace(lesson.CourseHash));
        }
    }
}
