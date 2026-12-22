using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    private static SaveSnapshot SnapshotWithUnlock(string unlock, int level)
    {
        var snapshot = new SaveSnapshot { UnlocksRecognized = true, InventoryRecognized = true };
        if (level > 0)
        {
            snapshot.Unlocks[unlock] = level;
        }
        return snapshot;
    }

    [Fact]
    public void UnlockGoalReportsPreExistingUnlockAsAlreadyUnlocked()
    {
        // Precondition.
        var baseline = SnapshotWithUnlock("expand", 5);
        var current = SnapshotWithUnlock("expand", 5);
        var goal = new UnlockGoal("unlock-expand", "Unlock Expand", "expand");

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = baseline, Current = current });

        // Postcondition.
        Assert.True(result.Satisfied);
        Assert.Contains("already unlocked", result.Detail);
    }

    [Fact]
    public void UnlockGoalRequiresMinLevelAfterBaseline()
    {
        // Precondition.
        var baseline = SnapshotWithUnlock("expand", 0);
        var locked = SnapshotWithUnlock("expand", 0);
        var unlocked = SnapshotWithUnlock("expand", 1);
        var goal = new UnlockGoal("unlock-expand", "Unlock Expand", "expand");

        // Under test.
        var failed = goal.Evaluate(new LessonContext { Baseline = baseline, Current = locked });
        var passed = goal.Evaluate(new LessonContext { Baseline = baseline, Current = unlocked });

        // Postcondition.
        Assert.False(failed.Satisfied);
        Assert.True(passed.Satisfied);
        Assert.Contains("0 -> 1", passed.Detail);
    }

    [Fact]
    public void UnlockGoalShowsUnavailableWhenUnlocksUnrecognized()
    {
        // Precondition.
        var snapshot = new SaveSnapshot { UnlocksRecognized = false };
        var goal = new UnlockGoal("unlock-expand", "Unlock Expand", "expand");

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot });

        // Postcondition.
        Assert.False(result.Satisfied);
        Assert.Contains("unavailable", result.Detail);
    }

    [Fact]
    public void UnlockGoalDoesNotShowFakeZeroBaselineWhenBaselineUnlocksUnrecognized()
    {
        // Precondition.
        var baseline = SnapshotWithUnlock("expand", 0);
        baseline.UnlocksRecognized = false;
        var current = SnapshotWithUnlock("expand", 5);
        var goal = new UnlockGoal("unlock-expand", "Unlock Expand", "expand");

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = baseline, Current = current });

        // Postcondition.
        Assert.True(result.Satisfied);
        Assert.DoesNotContain("0 -> 5", result.Detail);
        Assert.Contains("baseline", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnlockGoalReadsSuffixUnlockNamesFromRealFixture()
    {
        // Precondition.
        var fixture = System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures", "save-real-schema.json");
        var snapshot = new SaveParser().ParseFile(fixture);

        // Under test.
        var results = new[]
        {
            new UnlockGoal("e", "Expand", "expand").Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot }),
            new UnlockGoal("p", "Plant", "plant").Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot }),
            new UnlockGoal("s", "Senses", "senses").Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot }),
            new UnlockGoal("c", "Carrots", "carrots").Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot }),
            new UnlockGoal("w", "Watering", "watering").Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot })
        };

        // Postcondition.
        Assert.All(results, r => Assert.True(r.Satisfied, r.Detail));
    }

    [Fact]
    public void AnyItemDeltaGoalIsSatisfiedByAnyAllowedItemGain()
    {
        // Precondition.
        var baseline = new SaveSnapshot { InventoryRecognized = true };
        baseline.Inventory["Hay"] = 100;
        baseline.Inventory["Wood"] = 100;
        var current = new SaveSnapshot { InventoryRecognized = true };
        current.Inventory["Hay"] = 100;
        current.Inventory["Wood"] = 104;
        var goal = new AnyItemDeltaGoal("harvest", "Harvest something", 1, "Hay", "Wood", "Carrot");
        var context = new LessonContext
        {
            Baseline = baseline,
            Current = current,
            Gains = new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase)
            {
                ["hay"] = 0,
                ["wood"] = 4
            }
        };

        // Under test.
        var result = goal.Evaluate(context);

        // Postcondition.
        Assert.True(result.Satisfied);
        Assert.Contains("wood", result.Detail);
    }

    [Fact]
    public void AnyItemDeltaGoalIgnoresPreExistingStock()
    {
        // Precondition.
        var baseline = new SaveSnapshot { InventoryRecognized = true };
        baseline.Inventory["Hay"] = 1000;
        var current = new SaveSnapshot { InventoryRecognized = true };
        current.Inventory["Hay"] = 1000;
        var goal = new AnyItemDeltaGoal("harvest", "Harvest something", 1, "Hay", "Wood");
        var context = new LessonContext
        {
            Baseline = baseline,
            Current = current,
            Gains = new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase)
        };

        // Under test.
        var result = goal.Evaluate(context);

        // Postcondition.
        Assert.False(result.Satisfied);
    }

    [Fact]
    public void WorldPositionGoalFallsBackToCodeWhenStateMissing()
    {
        // Precondition.
        var goal = new WorldPositionGoal(
            "world",
            "Measure the world or position",
            CodeCheck.Any(CodeCheck.Call("get_world_size"), CodeCheck.Call("get_pos_x"), CodeCheck.Call("get_pos_y")));
        var context = Context(0, 1000, "while steps < get_world_size():\n    move(North)\n");
        context.Baseline.WorldSize = null;
        context.Current.WorldSize = null;

        // Under test.
        var result = goal.Evaluate(context);

        // Postcondition.
        Assert.True(result.Satisfied);
        Assert.Contains("fallback", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WorldPositionGoalUsesStateWhenAvailable()
    {
        // Precondition.
        var goal = new WorldPositionGoal("world", "World size or position changed", CodeCheck.Call("get_world_size"));
        var context = Context(0, 1000, "get_world_size()\n");
        context.Baseline.WorldSize = 5;
        context.Baseline.DroneX = 0;
        context.Baseline.DroneY = 0;
        context.Current.WorldSize = 7;
        context.Current.DroneX = 0;
        context.Current.DroneY = 0;

        // Under test.
        var result = goal.Evaluate(context);

        // Postcondition.
        Assert.True(result.Satisfied);
        Assert.Contains("world", result.Detail);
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

    private static LessonContext LessonContext(
        string code,
        string[] unlocks,
        Dictionary<string, double>? gains = null,
        bool preUnlocked = true)
    {
        var baseline = new SaveSnapshot { InventoryRecognized = true, UnlocksRecognized = true };
        var current = new SaveSnapshot { InventoryRecognized = true, UnlocksRecognized = true };
        foreach (var unlock in unlocks)
        {
            if (preUnlocked)
            {
                baseline.Unlocks[unlock] = 4;
            }

            current.Unlocks[unlock] = 4;
        }

        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = code };
        file.Tokens.AddRange(CodeScanner.Tokenize(code));
        report.Files.Add(file);

        return new LessonContext
        {
            Baseline = baseline,
            Current = current,
            Code = report,
            CodeChangedSinceBaseline = true,
            Gains = gains ?? new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase)
        };
    }

    [Fact]
    public void LessonFourSolutionCompletes()
    {
        var lesson = LessonCatalog.Get(4)!;
        var context = LessonContext(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "lesson4_solution.py")),
            new[] { "expand" });

        var result = _evaluator.Evaluate(lesson, context);

        Assert.True(result.Complete, string.Join(" | ", result.Goals.Select(g => g.Detail)));
        Assert.Contains("fallback", result.Goals.Single(g => g.Id == "world-position").Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LessonFourRejectsQuotedDirectionAndMissingMove()
    {
        var lesson = LessonCatalog.Get(4)!;
        var quoted = _evaluator.Evaluate(lesson, LessonContext("move(\"North\")\nprint(get_world_size())\n", new[] { "expand" }));
        var missing = _evaluator.Evaluate(lesson, LessonContext("print(get_world_size())\n", new[] { "expand" }));

        Assert.False(quoted.Complete);
        Assert.False(quoted.Goals.Single(g => g.Id == "code-move").Satisfied);
        Assert.False(missing.Goals.Single(g => g.Id == "code-move").Satisfied);
    }

    [Fact]
    public void LessonFourRejectsPreExistingCodeWithoutChange()
    {
        var lesson = LessonCatalog.Get(4)!;
        var context = LessonContext(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "lesson4_solution.py")),
            new[] { "expand" });
        context.CodeChangedSinceBaseline = false;

        var result = _evaluator.Evaluate(lesson, context);

        Assert.False(result.Complete);
        Assert.False(result.Goals.Single(g => g.Id == "world-position").Satisfied);
        Assert.Contains("changed", result.Goals.Single(g => g.Id == "world-position").Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LessonFiveSolutionCompletes()
    {
        var lesson = LessonCatalog.Get(5)!;
        var context = LessonContext(
            "while True:\n    harvest()\n    plant(Entities.Bush)\n",
            new[] { "plant" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["wood"] = 3 });

        var result = _evaluator.Evaluate(lesson, context);

        Assert.True(result.Complete, string.Join(" | ", result.Goals.Select(g => g.Detail)));
    }

    [Fact]
    public void LessonFiveRejectsWrongEntityAndPreExistingWood()
    {
        var lesson = LessonCatalog.Get(5)!;
        var wrong = _evaluator.Evaluate(
            lesson,
            LessonContext("plant(Entities.Tree)\n", new[] { "plant" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["wood"] = 3 }));
        var noGain = _evaluator.Evaluate(
            lesson,
            LessonContext("plant(Entities.Grass)\n", new[] { "plant" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase)));

        Assert.False(wrong.Goals.Single(g => g.Id == "code-plant").Satisfied);
        Assert.False(noGain.Goals.Single(g => g.Id == "state-wood").Satisfied);
    }

    [Fact]
    public void LessonSixSolutionCompletes()
    {
        var lesson = LessonCatalog.Get(6)!;
        var context = LessonContext(
            "while True:\n    if can_harvest():\n        harvest()\n    elif get_entity_type() == Entities.Bush:\n        do_a_flip()\n",
            new[] { "senses" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["hay"] = 1 });

        var result = _evaluator.Evaluate(lesson, context);

        Assert.True(result.Complete, string.Join(" | ", result.Goals.Select(g => g.Detail)));
    }

    [Fact]
    public void LessonSixRejectsCommentsAndMissingSenseCalls()
    {
        var lesson = LessonCatalog.Get(6)!;
        var context = LessonContext(
            "# if can_harvest()\ntext = \"get_entity_type()\"\n",
            new[] { "senses" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["hay"] = 1 });

        var result = _evaluator.Evaluate(lesson, context);

        Assert.False(result.Complete);
        Assert.False(result.Goals.Single(g => g.Id == "code-if").Satisfied);
        Assert.False(result.Goals.Single(g => g.Id == "code-can-harvest").Satisfied);
        Assert.False(result.Goals.Single(g => g.Id == "code-entity-type").Satisfied);
    }

    [Fact]
    public void LessonSixAcceptsWoodOrCarrotHarvestAndRejectsNoGain()
    {
        var lesson = LessonCatalog.Get(6)!;
        var code = "if can_harvest():\n    harvest()\nprint(get_entity_type())\n";
        var wood = _evaluator.Evaluate(
            lesson,
            LessonContext(code, new[] { "senses" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["wood"] = 1 }));
        var none = _evaluator.Evaluate(
            lesson,
            LessonContext(code, new[] { "senses" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase)));

        Assert.True(wood.Goals.Single(g => g.Id == "state-harvest").Satisfied);
        Assert.False(none.Goals.Single(g => g.Id == "state-harvest").Satisfied);
    }

    [Fact]
    public void LessonSevenSolutionCompletes()
    {
        var lesson = LessonCatalog.Get(7)!;
        var context = LessonContext(
            "while True:\n    if get_ground_type() == Grounds.Grassland:\n        till()\n    if get_water() < 0.5:\n        use_item(Items.Water)\n    if can_harvest():\n        harvest()\n    plant(Entities.Carrot)\n",
            new[] { "carrots", "watering" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["carrot"] = 3 });

        var result = _evaluator.Evaluate(lesson, context);

        Assert.True(result.Complete, string.Join(" | ", result.Goals.Select(g => g.Detail)));
    }

    [Fact]
    public void LessonSevenRejectsWrongPlantWrongWaterAndMissingUnlock()
    {
        var lesson = LessonCatalog.Get(7)!;
        var wrongPlant = _evaluator.Evaluate(
            lesson,
            LessonContext("till()\nplant(Entities.Bush)\nuse_item(Items.Water)\n", new[] { "carrots", "watering" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["carrot"] = 3 }));
        var wrongWater = _evaluator.Evaluate(
            lesson,
            LessonContext("till()\nplant(Entities.Carrot)\nuse_item(Items.Fertilizer)\n", new[] { "carrots", "watering" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["carrot"] = 3 }));
        var noWateringUnlock = _evaluator.Evaluate(
            lesson,
            LessonContext("till()\nplant(Entities.Carrot)\nget_water()\n", new[] { "carrots" },
                new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["carrot"] = 3 }));

        Assert.False(wrongPlant.Goals.Single(g => g.Id == "code-plant-carrot").Satisfied);
        Assert.False(wrongWater.Goals.Single(g => g.Id == "code-water").Satisfied);
        Assert.False(noWateringUnlock.Goals.Single(g => g.Id == "unlock-watering").Satisfied);
    }

    [Fact]
    public void LessonSevenRejectsPreExistingCarrots()
    {
        var lesson = LessonCatalog.Get(7)!;
        var context = LessonContext(
            "till()\nplant(Entities.Carrot)\nget_water()\n",
            new[] { "carrots", "watering" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase));

        var result = _evaluator.Evaluate(lesson, context);

        Assert.False(result.Goals.Single(g => g.Id == "state-carrot").Satisfied);
    }

    [Fact]
    public void CodeGoalShowsMatchedFileAndLine()
    {
        // Precondition.
        var lesson = LessonCatalog.Get(5)!;
        var context = LessonContext(
            "# note\nplant(Entities.Bush)\n",
            new[] { "plant" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["wood"] = 3 });

        // Under test.
        var result = _evaluator.Evaluate(lesson, context);

        // Postcondition.
        var goal = result.Goals.Single(g => g.Id == "code-plant");
        Assert.True(goal.Satisfied);
        Assert.Contains("main.py:2", goal.Detail);
    }

    [Fact]
    public void CodeGoalShowsKeywordLineAndNotFoundForMissingCheck()
    {
        // Precondition.
        var lesson = LessonCatalog.Get(6)!;
        var foundContext = LessonContext(
            "print(1)\nif can_harvest():\n    harvest()\nprint(get_entity_type())\n",
            new[] { "senses" },
            new Dictionary<string, double>(System.StringComparer.OrdinalIgnoreCase) { ["hay"] = 1 });
        var missingContext = LessonContext("# if can_harvest()\n", new[] { "senses" });

        // Under test.
        var found = _evaluator.Evaluate(lesson, foundContext);
        var missing = _evaluator.Evaluate(lesson, missingContext);

        // Postcondition.
        Assert.Contains("main.py:2", found.Goals.Single(g => g.Id == "code-if").Detail);
        Assert.Contains("not found", missing.Goals.Single(g => g.Id == "code-if").Detail);
    }

    [Fact]
    public void UnlockedCountDeltaGoalRequiresIncreaseAfterBaseline()
    {
        // Precondition.
        var baseline = new SaveSnapshot { UnlocksRecognized = true };
        baseline.Unlocks["loops"] = 1;
        var current = new SaveSnapshot { UnlocksRecognized = true };
        current.Unlocks["loops"] = 1;
        current.Unlocks["plant"] = 1;
        current.Unlocks["carrots"] = 1;
        current.Unlocks["speed"] = 1;
        var goal = new UnlockedCountDeltaGoal("unlocked", "Unlock 3 more things", 3);

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = baseline, Current = current });

        // Postcondition.
        Assert.True(result.Satisfied);
        Assert.Contains("1 -> 4", result.Detail);
    }

    [Fact]
    public void UnlockedCountDeltaGoalUnavailableWhenUnlocksUnrecognized()
    {
        // Precondition.
        var snapshot = new SaveSnapshot { UnlocksRecognized = false };
        var goal = new UnlockedCountDeltaGoal("unlocked", "Unlock 3 more things", 3);

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = snapshot, Current = snapshot });

        // Postcondition.
        Assert.False(result.Satisfied);
        Assert.Contains("unavailable", result.Detail);
    }

    [Fact]
    public void UnlockedCountDeltaGoalIgnoresNonUnlockEntries()
    {
        // Precondition.
        var baseline = new SaveSnapshot { UnlocksRecognized = true };
        baseline.Unlocks["loops"] = 1;
        var current = new SaveSnapshot { UnlocksRecognized = true };
        current.Unlocks["loops"] = 1;
        current.Unlocks["north"] = 1;
        current.Unlocks["true"] = 1;
        current.Unlocks["entities"] = 1;
        var goal = new UnlockedCountDeltaGoal("unlocked", "Unlock 1 more thing", 1);

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = baseline, Current = current });

        // Postcondition.
        Assert.False(result.Satisfied);
    }

    [Fact]
    public void UnlockedCountDeltaGoalCountsUpgradeLevels()
    {
        // Precondition.
        var baseline = new SaveSnapshot { UnlocksRecognized = true };
        baseline.Unlocks["loops"] = 1;
        baseline.Unlocks["speed"] = 5;
        var current = new SaveSnapshot { UnlocksRecognized = true };
        current.Unlocks["loops"] = 1;
        current.Unlocks["speed"] = 8;
        var goal = new UnlockedCountDeltaGoal("unlocked", "Unlock 3 upgrade levels", 3);

        // Under test.
        var result = goal.Evaluate(new LessonContext { Baseline = baseline, Current = current });

        // Postcondition.
        Assert.True(result.Satisfied);
    }
}
