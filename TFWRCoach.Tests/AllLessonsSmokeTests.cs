using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TFWRCoach.Core.Code;
using TFWRCoach.Core.Lessons;
using TFWRCoach.Core.Save;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class AllLessonsSmokeTests
{
    private readonly LessonEvaluator _evaluator = new();

    private static readonly Dictionary<int, string[]> RequiredUnlocks = new()
    {
        [4] = new[] { "expand" },
        [5] = new[] { "plant" },
        [6] = new[] { "senses" },
        [7] = new[] { "carrots", "watering" },
        [8] = new[] { "variables" },
        [9] = new[] { "functions" },
        [10] = new[] { "trees" },
        [11] = new[] { "lists" },
        [12] = new[] { "pumpkins", "fertilizer" },
        [13] = new[] { "sunflowers" },
        [14] = new[] { "cactus" },
        [15] = new[] { "polyculture" },
        [16] = new[] { "mazes" },
        [17] = new[] { "dinosaurs" },
        [18] = new[] { "megafarm" },
        [19] = new[] { "dictionaries", "utilities", "import" },
        [20] = new[] { "costs", "auto_unlock" },
        [21] = new[] { "timing", "simulation", "debug" },
        [22] = new[] { "leaderboard" }
    };

    private static readonly Dictionary<int, Dictionary<string, double>> Gains = new()
    {
        [1] = new() { ["hay"] = 1 },
        [2] = new() { ["hay"] = 2 },
        [3] = new() { ["hay"] = 10 },
        [5] = new() { ["wood"] = 3 },
        [6] = new() { ["hay"] = 1 },
        [7] = new() { ["carrot"] = 3 },
        [8] = new() { ["hay"] = 1 },
        [9] = new() { ["hay"] = 1 },
        [10] = new() { ["wood"] = 3 },
        [11] = new() { ["hay"] = 3 },
        [12] = new() { ["pumpkin"] = 9 },
        [13] = new() { ["power"] = 1 },
        [14] = new() { ["cactus"] = 4 },
        [15] = new() { ["carrot"] = 1 },
        [16] = new() { ["gold"] = 1 },
        [17] = new() { ["bone"] = 1 }
    };

    private static LessonContext ContextFor(int lessonId, string code)
    {
        var baseline = new SaveSnapshot { InventoryRecognized = true, UnlocksRecognized = true };
        var current = new SaveSnapshot { InventoryRecognized = true, UnlocksRecognized = true };
        if (RequiredUnlocks.TryGetValue(lessonId, out var required))
        {
            foreach (var unlock in required)
            {
                baseline.Unlocks[unlock] = 1;
                current.Unlocks[unlock] = 1;
            }
        }

        if (lessonId == 20)
        {
            baseline.Unlocks["loops"] = 1;
            current.Unlocks["loops"] = 1;
            current.Unlocks["speed"] = 1;
            current.Unlocks["grass"] = 1;
            current.Unlocks["senses"] = 1;
        }

        if (lessonId == 23)
        {
            baseline.Unlocks["loops"] = 1;
            current.Unlocks["loops"] = 1;
            current.Unlocks["speed"] = 1;
            current.Unlocks["plant"] = 1;
            current.Unlocks["carrots"] = 1;
        }

        var gains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (Gains.TryGetValue(lessonId, out var lessonGains))
        {
            foreach (var pair in lessonGains)
            {
                gains[pair.Key] = pair.Value;
            }
        }

        var report = new CodeReport();
        var file = new CodeFileReport { FileName = $"L{lessonId:00}.py", Text = code };
        file.Tokens.AddRange(CodeScanner.Tokenize(code));
        report.Files.Add(file);

        return new LessonContext
        {
            Baseline = baseline,
            Current = current,
            Code = report,
            CodeChangedSinceBaseline = true,
            Gains = gains
        };
    }

    [Fact]
    public void AllLessonSolutionFixturesComplete()
    {
        for (var id = 1; id <= 23; id++)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "solutions", $"L{id:00}.py");
            Assert.True(File.Exists(path), "Missing solution fixture: " + path);
            var code = File.ReadAllText(path);
            var lesson = LessonCatalog.Get(id);
            Assert.NotNull(lesson);

            var result = _evaluator.Evaluate(lesson!, ContextFor(id, code));

            Assert.True(
                result.Complete,
                $"Lesson {id} failed: " +
                string.Join(" | ", result.Goals.Where(g => !g.Satisfied).Select(g => g.Id + ": " + g.Detail)));
        }
    }

    [Theory]
    [InlineData(18)]
    [InlineData(19)]
    public void ExistingSolutionWithoutCodeChangeDoesNotComplete(int lessonId)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "solutions", $"L{lessonId:00}.py");
        var context = ContextFor(lessonId, File.ReadAllText(path));
        context.CodeChangedSinceBaseline = false;

        var result = _evaluator.Evaluate(LessonCatalog.Get(lessonId)!, context);

        Assert.False(result.Complete);
        Assert.False(result.Goals.Single(g => g.Id == "code-changed").Satisfied);
    }

    [Theory]
    [InlineData(8, "while True:\n    harvest()\n", "code-assign")]
    [InlineData(9, "def foo():\n    foo()\n", "code-function")]
    [InlineData(10, "plant(Entities.Bush)\nprint(1 % 2)\n", "code-plant-tree")]
    [InlineData(11, "for i in range(3):\n    harvest()\n", "code-list")]
    [InlineData(12, "plant(Entities.Carrot)\nmeasure()\n", "code-plant-pumpkin")]
    [InlineData(13, "plant(Entities.Carrot)\nmeasure()\n", "code-plant-sunflower")]
    [InlineData(14, "plant(Entities.Cactus)\nmeasure()\n", "code-swap")]
    [InlineData(15, "plant(Entities.Carrot)\n", "code-companion")]
    [InlineData(16, "print(measure())\nprint(Entities.Treasure)\n", "code-can-move")]
    [InlineData(17, "change_hat(Hats.Straw_Hat)\nmeasure()\n", "code-hat")]
    [InlineData(18, "def flip_worker():\n    do_a_flip()\n", "code-spawn-drone")]
    [InlineData(19, "values = [1, 2]\n", "code-import")]
    [InlineData(20, "unlock(Unlocks.Speed)\n", "code-get-cost")]
    [InlineData(21, "print(get_time())\n", "code-simulate")]
    [InlineData(22, "print(1)\n", "code-leaderboard")]
    [InlineData(23, "unlock(Unlocks.Speed)\n", "code-loop")]
    public void WrongCodeDoesNotSatisfyExpectedGoal(int lessonId, string code, string expectedGoalId)
    {
        var lesson = LessonCatalog.Get(lessonId);
        Assert.NotNull(lesson);

        var result = _evaluator.Evaluate(lesson!, ContextFor(lessonId, code));

        Assert.False(result.Complete);
        Assert.False(result.Goals.Single(g => g.Id == expectedGoalId).Satisfied);
    }
}
