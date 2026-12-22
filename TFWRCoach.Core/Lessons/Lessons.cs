using System;
using System.Collections.Generic;
using System.Linq;
using TFWRCoach.Core.Code;
using TFWRCoach.Core.Save;

namespace TFWRCoach.Core.Lessons
{
    public enum CodeCheckKind
    {
        Keyword,
        Call,
        CallWithArg,
        ListLiteral,
        DictLiteral,
        Modulo,
        ChangedCode,
        Assignment,
        DefinedFunctionCall,
        Any
    }

    public sealed class CodeCheck
    {
        public CodeCheckKind Kind { get; }
        public string Value { get; }
        public IReadOnlyList<string> Arguments { get; }
        public IReadOnlyList<CodeCheck> Alternatives { get; }

        private CodeCheck(
            CodeCheckKind kind,
            string value = "",
            IReadOnlyList<string>? arguments = null,
            IReadOnlyList<CodeCheck>? alternatives = null)
        {
            Kind = kind;
            Value = value;
            Arguments = arguments ?? Array.Empty<string>();
            Alternatives = alternatives ?? Array.Empty<CodeCheck>();
        }

        public static CodeCheck Keyword(string keyword) => new CodeCheck(CodeCheckKind.Keyword, keyword);
        public static CodeCheck Call(string name) => new CodeCheck(CodeCheckKind.Call, name);
        public static CodeCheck CallWithArg(string name, params string[] allowedArgs) =>
            new CodeCheck(CodeCheckKind.CallWithArg, name, allowedArgs);
        public static CodeCheck ListLiteral() => new CodeCheck(CodeCheckKind.ListLiteral);
        public static CodeCheck DictLiteral() => new CodeCheck(CodeCheckKind.DictLiteral);
        public static CodeCheck Modulo() => new CodeCheck(CodeCheckKind.Modulo);
        public static CodeCheck ChangedCode() => new CodeCheck(CodeCheckKind.ChangedCode);
        public static CodeCheck Assignment() => new CodeCheck(CodeCheckKind.Assignment);
        public static CodeCheck DefinedFunctionCall() => new CodeCheck(CodeCheckKind.DefinedFunctionCall);
        public static CodeCheck Any(params CodeCheck[] alternatives) =>
            new CodeCheck(CodeCheckKind.Any, alternatives: alternatives);

        public bool IsSatisfied(CodeReport report, bool codeChanged)
        {
            switch (Kind)
            {
                case CodeCheckKind.Keyword:
                    return report.HasKeyword(Value);
                case CodeCheckKind.Call:
                    return report.HasCall(Value);
                case CodeCheckKind.CallWithArg:
                    return report.HasCallWithArg(Value, Arguments.ToArray());
                case CodeCheckKind.ListLiteral:
                    return report.HasListLiteral();
                case CodeCheckKind.DictLiteral:
                    return report.HasDictLiteral();
                case CodeCheckKind.Modulo:
                    return report.HasModulo();
                case CodeCheckKind.ChangedCode:
                    return codeChanged;
                case CodeCheckKind.Assignment:
                    return report.HasAssignment();
                case CodeCheckKind.DefinedFunctionCall:
                    return report.HasDefinedFunctionCall();
                case CodeCheckKind.Any:
                    return Alternatives.Any(a => a.IsSatisfied(report, codeChanged));
                default:
                    return false;
            }
        }

        public IReadOnlyList<string> FindLocations(CodeReport report)
        {
            switch (Kind)
            {
                case CodeCheckKind.Keyword:
                    return report.FindKeywordSites(Value)
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.Call:
                    return report.FindCallSites(Value)
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.CallWithArg:
                    return report.FindCallSitesWithArg(Value, Arguments.ToArray())
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.ListLiteral:
                    return report.FindListLiteralSites()
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.DictLiteral:
                    return report.FindDictLiteralSites()
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.Modulo:
                    return report.FindPunctuationSites("%")
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.Assignment:
                    return report.FindAssignmentSites()
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.DefinedFunctionCall:
                    return report.FindDefinedFunctionCallSites()
                        .Select(site => site.FileName + ":" + site.Line)
                        .Distinct()
                        .ToList();
                case CodeCheckKind.Any:
                    return Alternatives.SelectMany(a => a.FindLocations(report))
                        .Distinct()
                        .ToList();
                default:
                    return Array.Empty<string>();
            }
        }

        public string Describe()
        {
            switch (Kind)
            {
                case CodeCheckKind.Keyword:
                    return "uses `" + Value + "`";
                case CodeCheckKind.Call:
                    return "calls `" + Value + "()`";
                case CodeCheckKind.CallWithArg:
                    var calls = Arguments.Select(a => "`" + Value + "(" + a + ")`");
                    return Arguments.Count == 1
                        ? "calls " + calls.First()
                        : "calls " + string.Join(" or ", calls);
                case CodeCheckKind.ListLiteral:
                    return "uses a list";
                case CodeCheckKind.DictLiteral:
                    return "uses a dictionary";
                case CodeCheckKind.Modulo:
                    return "uses the `%` operator";
                case CodeCheckKind.ChangedCode:
                    return "code changed since the lesson started";
                case CodeCheckKind.Assignment:
                    return "assigns a variable with `=`";
                case CodeCheckKind.DefinedFunctionCall:
                    return "defines a function with `def` and calls it";
                case CodeCheckKind.Any:
                    return string.Join(" or ", Alternatives.Select(a => a.Describe()));
                default:
                    return Kind.ToString();
            }
        }
    }

    public sealed class GoalResult
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public bool Satisfied { get; set; }
        public string Detail { get; set; } = "";
    }

    public sealed class LessonContext
    {
        public SaveSnapshot Baseline { get; set; } = new SaveSnapshot();
        public SaveSnapshot Current { get; set; } = new SaveSnapshot();
        public CodeReport Code { get; set; } = new CodeReport();
        public bool CodeChangedSinceBaseline { get; set; }
        public Dictionary<string, double>? Gains { get; set; }
    }

    public abstract class GoalDefinition
    {
        protected GoalDefinition(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }
        public string Label { get; }
        public abstract GoalResult Evaluate(LessonContext context);
    }

    public sealed class StateDeltaGoal : GoalDefinition
    {
        private readonly string _item;
        private readonly double _minDelta;

        public StateDeltaGoal(string id, string label, string item, double minDelta)
            : base(id, label)
        {
            _item = item;
            _minDelta = minDelta;
        }

        public override GoalResult Evaluate(LessonContext context)
        {
            if (!context.Baseline.InventoryRecognized || !context.Current.InventoryRecognized)
            {
                return new GoalResult
                {
                    Id = Id,
                    Label = Label,
                    Satisfied = false,
                    Detail = "state unavailable (inventory not recognized)"
                };
            }

            var current = context.Current.Item(_item);
            double gained;
            if (context.Gains != null)
            {
                var key = SaveSnapshot.Normalize(_item);
                gained = context.Gains.TryGetValue(key, out var value) ? value : 0d;
            }
            else
            {
                gained = current - context.Baseline.Item(_item);
            }

            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = gained >= _minDelta,
                Detail = $"{_item}: gained +{gained:0.#} / need +{_minDelta:0.#} (now {current:0.#})"
            };
        }
    }

    public sealed class UnlockGoal : GoalDefinition
    {
        private readonly string _unlock;
        private readonly int _minLevel;

        public UnlockGoal(string id, string label, string unlock, int minLevel = 1)
            : base(id, label)
        {
            _unlock = unlock;
            _minLevel = minLevel;
        }

        public override GoalResult Evaluate(LessonContext context)
        {
            if (!context.Current.UnlocksRecognized)
            {
                return new GoalResult
                {
                    Id = Id,
                    Label = Label,
                    Satisfied = false,
                    Detail = "state unavailable (unlocks not recognized)"
                };
            }

            var level = context.Current.Unlock(_unlock);
            var baselineRecognized = context.Baseline.UnlocksRecognized;
            var baselineLevel = baselineRecognized ? context.Baseline.Unlock(_unlock) : 0;
            var satisfied = level >= _minLevel;
            var detail = !baselineRecognized
                ? $"{_unlock}: level {level} / need {_minLevel} (baseline unlocks unavailable)"
                : baselineLevel >= _minLevel
                    ? $"{_unlock}: level {level} / need {_minLevel} (already unlocked at lesson start: {baselineLevel})"
                    : $"{_unlock}: level {baselineLevel} -> {level} / need {_minLevel}";
            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = satisfied,
                Detail = detail
            };
        }
    }

    public sealed class AnyItemDeltaGoal : GoalDefinition
    {
        private readonly string[] _items;
        private readonly double _minDelta;

        public AnyItemDeltaGoal(string id, string label, double minDelta, params string[] items)
            : base(id, label)
        {
            _items = items;
            _minDelta = minDelta;
        }

        public override GoalResult Evaluate(LessonContext context)
        {
            if (!context.Baseline.InventoryRecognized || !context.Current.InventoryRecognized)
            {
                return new GoalResult
                {
                    Id = Id,
                    Label = Label,
                    Satisfied = false,
                    Detail = "state unavailable (inventory not recognized)"
                };
            }

            var details = new List<string>();
            var satisfied = false;
            foreach (var item in _items)
            {
                var key = SaveSnapshot.Normalize(item);
                double gained;
                if (context.Gains != null)
                {
                    gained = LookupGain(context.Gains, key);
                }
                else
                {
                    gained = context.Current.Item(item) - context.Baseline.Item(item);
                }

                if (gained >= _minDelta)
                {
                    satisfied = true;
                }

                details.Add($"{item.ToLowerInvariant()} +{gained:0.#}");
            }

            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = satisfied,
                Detail = string.Join(", ", details) + $" / need +{_minDelta:0.#} on any"
            };
        }

        private static double LookupGain(Dictionary<string, double> gains, string key)
        {
            if (gains.TryGetValue(key, out var direct))
            {
                return direct;
            }

            foreach (var pair in gains)
            {
                if (string.Equals(SaveSnapshot.Normalize(pair.Key), key, StringComparison.OrdinalIgnoreCase))
                {
                    return pair.Value;
                }
            }

            return 0d;
        }
    }

    public sealed class WorldPositionGoal : GoalDefinition
    {
        private readonly CodeCheck _fallback;

        public WorldPositionGoal(string id, string label, CodeCheck fallback)
            : base(id, label)
        {
            _fallback = fallback;
        }

        public override GoalResult Evaluate(LessonContext context)
        {
            var hasBaselineState = context.Baseline.WorldSize.HasValue ||
                                   context.Baseline.DroneX.HasValue ||
                                   context.Baseline.DroneY.HasValue;
            var hasCurrentState = context.Current.WorldSize.HasValue ||
                                  context.Current.DroneX.HasValue ||
                                  context.Current.DroneY.HasValue;
            if (hasBaselineState && hasCurrentState)
            {
                var worldChanged = context.Current.WorldSize != context.Baseline.WorldSize;
                var positionChanged = context.Current.DroneX != context.Baseline.DroneX ||
                                      context.Current.DroneY != context.Baseline.DroneY;
                return new GoalResult
                {
                    Id = Id,
                    Label = Label,
                    Satisfied = worldChanged || positionChanged,
                    Detail = $"world {context.Baseline.WorldSize?.ToString() ?? "?"} -> " +
                             $"{context.Current.WorldSize?.ToString() ?? "?"}; " +
                             $"pos ({context.Baseline.DroneX?.ToString() ?? "?"},{context.Baseline.DroneY?.ToString() ?? "?"}) -> " +
                             $"({context.Current.DroneX?.ToString() ?? "?"},{context.Current.DroneY?.ToString() ?? "?"})"
                };
            }

            var matches = _fallback.IsSatisfied(context.Code, context.CodeChangedSinceBaseline);
            var satisfied = context.CodeChangedSinceBaseline && matches;
            var detail = "save.json exposes no position/world state; code fallback " +
                         (!matches
                             ? "missing " + _fallback.Describe()
                             : !context.CodeChangedSinceBaseline
                                 ? "found " + _fallback.Describe() + " but code has not changed since lesson start"
                                 : "matched " + _fallback.Describe());
            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = satisfied,
                Detail = detail
            };
        }
    }

    public sealed class UnlockedCountDeltaGoal : GoalDefinition
    {
        private readonly int _minDelta;

        public UnlockedCountDeltaGoal(string id, string label, int minDelta)
            : base(id, label)
        {
            _minDelta = minDelta;
        }

        public override GoalResult Evaluate(LessonContext context)
        {
            if (!context.Current.UnlocksRecognized || !context.Baseline.UnlocksRecognized)
            {
                return new GoalResult
                {
                    Id = Id,
                    Label = Label,
                    Satisfied = false,
                    Detail = "state unavailable (unlocks not recognized)"
                };
            }

            var baselineCount = context.Baseline.UnlockedLevelCount();
            var currentCount = context.Current.UnlockedLevelCount();
            var delta = currentCount - baselineCount;
            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = delta >= _minDelta,
                Detail = $"unlocked levels {baselineCount} -> {currentCount} (need +{_minDelta})"
            };
        }
    }

    public sealed class CodeGoal : GoalDefinition
    {
        private readonly CodeCheck _check;

        public CodeGoal(string id, string label, CodeCheck check)
            : base(id, label)
        {
            _check = check;
        }

        public override GoalResult Evaluate(LessonContext context)
        {
            var satisfied = _check.IsSatisfied(context.Code, context.CodeChangedSinceBaseline);
            var detail = _check.Describe();
            var locations = _check.FindLocations(context.Code);
            if (satisfied && locations.Count > 0)
            {
                var shown = string.Join(", ", locations.Take(3));
                if (locations.Count > 3)
                {
                    shown += ", +" + (locations.Count - 3) + " more";
                }

                detail += " (" + shown + ")";
            }
            else if (!satisfied)
            {
                detail += _check.Kind == CodeCheckKind.ChangedCode ? " (code unchanged)" : " (not found)";
            }

            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = satisfied,
                Detail = detail
            };
        }
    }

    public sealed class LessonDefinition
    {
        public LessonDefinition(
            int id,
            string part,
            string title,
            string recap,
            string task,
            IReadOnlyList<string> hints,
            IReadOnlyList<GoalDefinition> goals,
            string courseHash)
        {
            Id = id;
            Part = part;
            Title = title;
            Recap = recap;
            Task = task;
            Hints = hints;
            Goals = goals;
            CourseHash = courseHash;
        }

        public int Id { get; }
        public string Part { get; }
        public string Title { get; }
        public string Recap { get; }
        public string Task { get; }
        public IReadOnlyList<string> Hints { get; }
        public IReadOnlyList<GoalDefinition> Goals { get; }
        public string CourseHash { get; }
    }

    public sealed class LessonEvaluation
    {
        public int LessonId { get; set; }
        public bool Complete { get; set; }
        public List<GoalResult> Goals { get; } = new List<GoalResult>();
        public string Summary => Goals.Count == 0
            ? "No goals."
            : $"{Goals.Count(g => g.Satisfied)}/{Goals.Count} goals";
    }

    public sealed class LessonEvaluator
    {
        public LessonEvaluation Evaluate(LessonDefinition lesson, LessonContext context)
        {
            var evaluation = new LessonEvaluation { LessonId = lesson.Id };
            foreach (var goal in lesson.Goals)
            {
                evaluation.Goals.Add(goal.Evaluate(context));
            }

            evaluation.Complete = evaluation.Goals.Count > 0 && evaluation.Goals.All(g => g.Satisfied);
            return evaluation;
        }
    }

    public static class LessonCatalog
    {
        public static IReadOnlyList<LessonDefinition> All { get; } = new List<LessonDefinition>
        {
            new LessonDefinition(
                1,
                "Part 0 · Start here",
                "Setup and how to learn",
                "Open the game, meet the code window, and run your first instruction.",
                "Run a program that harvests at least one hay.",
                new[]
                {
                    "The function is `harvest()`, all lowercase.",
                    "Press Execute, watch the drone, then press Stop before editing."
                },
                new GoalDefinition[]
                {
                    new CodeGoal("code-harvest", "Write a harvest() call", CodeCheck.Call("harvest")),
                    new StateDeltaGoal("state-hay", "Harvest at least 1 hay", "Hay", 1)
                },
                "lesson-1"),

            new LessonDefinition(
                2,
                "Part 1 · First automation",
                "Your first commands",
                "Programs are ordered sequences of function calls. Comments are ignored notes.",
                "Harvest twice, do a flip, and pet the piggy.",
                new[]
                {
                    "Instructions run from top to bottom.",
                    "Arguments go inside the parentheses; `do_a_flip()` takes none."
                },
                new GoalDefinition[]
                {
                    new CodeGoal("code-harvest", "Use harvest()", CodeCheck.Call("harvest")),
                    new CodeGoal("code-flip", "Use do_a_flip()", CodeCheck.Call("do_a_flip")),
                    new CodeGoal("code-piggy", "Use pet_the_piggy()", CodeCheck.Call("pet_the_piggy")),
                    new StateDeltaGoal("state-hay", "Harvest at least 2 hay", "Hay", 2)
                },
                "lesson-2"),

            new LessonDefinition(
                3,
                "Part 1 · First automation",
                "Loops",
                "A while loop repeats a block. The game runs infinite loops safely, with a delay between iterations.",
                "Write a loop that harvests at least 10 hay.",
                new[]
                {
                    "`while True:` runs forever; press Stop when the goal is met.",
                    "The loop body must be indented under the while line."
                },
                new GoalDefinition[]
                {
                    new CodeGoal("code-while", "Use a while loop", CodeCheck.Keyword("while")),
                    new StateDeltaGoal("state-hay", "Harvest at least 10 hay", "Hay", 10)
                },
                "lesson-3"),

            new LessonDefinition(
                4,
                "Part 1 · First automation",
                "Expand and the grid",
                "Expand unlocks movement on a wrapping grid. Directions are constants, not strings.",
                "Unlock Expand, move in a direction, and bound a walk with the world size or position.",
                new[]
                {
                    "Buy Expand in the unlock tree; it enlarges the farm and unlocks movement.",
                    "Use `move(North)`/`move(East)`/`move(South)`/`move(West)` without quotes, and `get_world_size()` to bound walks."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-expand", "Unlock Expand", "expand"),
                    new CodeGoal(
                        "code-move",
                        "Move with move(North/East/South/West)",
                        CodeCheck.CallWithArg("move", "North", "East", "South", "West")),
                    new WorldPositionGoal(
                        "world-position",
                        "Measure the world or sense position",
                        CodeCheck.Any(
                            CodeCheck.Call("get_world_size"),
                            CodeCheck.Call("get_pos_x"),
                            CodeCheck.Call("get_pos_y")))
                },
                "lesson-4"),

            new LessonDefinition(
                5,
                "Part 1 · First automation",
                "Planting and the first farm",
                "Plant spends resources to grow an entity under the drone, and only works on an empty tile.",
                "Unlock Plant, plant a bush or grass, and harvest at least 3 wood.",
                new[]
                {
                    "Buy Plant, then call `plant(Entities.Bush)` or `plant(Entities.Grass)`.",
                    "Harvest bushes for wood and replant in a loop; planting on an occupied tile fails harmlessly."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-plant", "Unlock Plant", "plant"),
                    new CodeGoal(
                        "code-plant",
                        "Plant a bush or grass",
                        CodeCheck.CallWithArg("plant", "Entities.Bush", "Entities.Grass")),
                    new StateDeltaGoal("state-wood", "Harvest at least 3 wood", "Wood", 3)
                },
                "lesson-5"),

            new LessonDefinition(
                6,
                "Part 1 · First automation",
                "Senses, operators, and conditionals",
                "Senses exposes `can_harvest()`, `get_entity_type()`, ground and position. Use `if` / `elif` to choose a branch.",
                "Unlock Senses, check `can_harvest()` and `get_entity_type()` in an `if`, and harvest at least one crop.",
                new[]
                {
                    "Buy Senses and Operators, then check readiness with `if can_harvest():` before harvesting or flipping.",
                    "`get_entity_type()` returns `Entities.Bush`, `Entities.Grass`, or `None`; compare it with `==`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-senses", "Unlock Senses", "senses"),
                    new CodeGoal("code-if", "Use if / elif", CodeCheck.Keyword("if")),
                    new CodeGoal("code-can-harvest", "Call can_harvest()", CodeCheck.Call("can_harvest")),
                    new CodeGoal("code-entity-type", "Call get_entity_type()", CodeCheck.Call("get_entity_type")),
                    new AnyItemDeltaGoal(
                        "state-harvest",
                        "Harvest at least 1 crop (hay, wood, or carrot)",
                        1,
                        "Hay",
                        "Wood",
                        "Carrot")
                },
                "lesson-6"),

            new LessonDefinition(
                7,
                "Part 1 · First automation",
                "Carrots, water, and growth",
                "Carrots need tilled soil. `till()` toggles ground, `get_water()` reads moisture, and `use_item(Items.Water)` refills it.",
                "Unlock Carrots and Watering, till soil, plant carrots, check or refill water, and harvest at least 3 carrots.",
                new[]
                {
                    "Buy Carrots and Watering in the unlock tree. If `get_ground_type() == Grounds.Grassland`, call `till()`.",
                    "Read `get_water()`, water with `use_item(Items.Water)` below 0.5, and replant with `plant(Entities.Carrot)` after harvest."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-carrots", "Unlock Carrots", "carrots"),
                    new UnlockGoal("unlock-watering", "Unlock Watering", "watering"),
                    new CodeGoal("code-till", "Till soil with till()", CodeCheck.Call("till")),
                    new CodeGoal(
                        "code-plant-carrot",
                        "Plant a carrot",
                        CodeCheck.CallWithArg("plant", "Entities.Carrot")),
                    new CodeGoal(
                        "code-water",
                        "Use get_water() or use_item(Items.Water)",
                        CodeCheck.Any(
                            CodeCheck.Call("get_water"),
                            CodeCheck.CallWithArg("use_item", "Items.Water"))),
                    new StateDeltaGoal("state-carrot", "Harvest at least 3 carrots", "Carrot", 3)
                },
                "lesson-7"),

            new LessonDefinition(
                8,
                "Part 2 · Programming foundations",
                "Variables",
                "Variables store values under names. Assign with `=`, then update a counter in a `while` loop.",
                "Unlock Variables, use an assignment and a `while` loop, and harvest at least 1 hay.",
                new[]
                {
                    "Buy Variables in the unlock tree.",
                    "Set a counter like `count = 0` and update it with `count = count + 1` until the loop condition stops."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-variables", "Unlock Variables", "variables"),
                    new CodeGoal("code-assign", "Assign a variable with =", CodeCheck.Assignment()),
                    new CodeGoal("code-while", "Use a while loop", CodeCheck.Keyword("while")),
                    new StateDeltaGoal("state-hay", "Harvest at least 1 hay", "Hay", 1),
                    new CodeGoal("code-changed", "Change your code for this lesson", CodeCheck.ChangedCode())
                },
                "lesson-8"),

            new LessonDefinition(
                9,
                "Part 2 · Programming foundations",
                "Functions",
                "`def` defines a reusable block; call it by name. Parameters pass values and `return` sends a result back.",
                "Unlock Functions, define a function and call it, and harvest at least one crop.",
                new[]
                {
                    "Put the `def name(...):` definition before the call, and declare it with `Functions` unlocked.",
                    "Call the function outside its own body so the code proves it is reusable."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-functions", "Unlock Functions", "functions"),
                    new CodeGoal(
                        "code-function",
                        "Define a function with def and call it",
                        CodeCheck.DefinedFunctionCall()),
                    new AnyItemDeltaGoal(
                        "state-resource",
                        "Harvest at least 1 crop (hay, wood, or carrot)",
                        1,
                        "Hay",
                        "Wood",
                        "Carrot"),
                    new CodeGoal("code-changed", "Change your code for this lesson", CodeCheck.ChangedCode())
                },
                "lesson-9"),

            new LessonDefinition(
                10,
                "Part 3 · The working farm",
                "Trees, wood, and spacing",
                "Trees yield more wood than bushes but grow slower when adjacent. Use `%` to space them in a checkerboard.",
                "Unlock Trees, plant Trees, use `%` for spacing, and harvest at least 3 wood.",
                new[]
                {
                    "Buy Trees, then plant with `plant(Entities.Tree)` on soil or grassland.",
                    "Space trees with `(get_pos_x() + get_pos_y()) % 2 == 0` and harvest/replant in a loop."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-trees", "Unlock Trees", "trees"),
                    new CodeGoal(
                        "code-plant-tree",
                        "Plant a tree",
                        CodeCheck.CallWithArg("plant", "Entities.Tree")),
                    new CodeGoal("code-modulo", "Use the % operator for spacing", CodeCheck.Modulo()),
                    new StateDeltaGoal("state-wood", "Harvest at least 3 wood", "Wood", 3)
                },
                "lesson-10"),

            new LessonDefinition(
                11,
                "Part 3 · The working farm",
                "Lists and full-field harvesting",
                "Lists hold several values; `for` loops iterate over lists and `range()`. Nested loops sweep the whole field.",
                "Unlock Lists, use a list literal and a `for` loop, and harvest at least 3 hay.",
                new[]
                {
                    "Buy Lists in the unlock tree.",
                    "Create a list like `directions = [North, East, South, West]` and sweep rows/columns with `for x in range(size):`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-lists", "Unlock Lists", "lists"),
                    new CodeGoal("code-list", "Use a list literal", CodeCheck.ListLiteral()),
                    new CodeGoal("code-for", "Use a for loop", CodeCheck.Keyword("for")),
                    new StateDeltaGoal("state-hay", "Harvest at least 3 hay", "Hay", 3)
                },
                "lesson-11"),

            new LessonDefinition(
                12,
                "Part 4 · Advanced crops",
                "Pumpkins and fusion",
                "Pumpkins grow on soil and fuse into mega pumpkins. `measure()` reports the fused patch size.",
                "Unlock Pumpkins and Fertilizer, plant pumpkins, use `measure()`, and harvest at least 9 pumpkins.",
                new[]
                {
                    "Till soil, plant with `plant(Entities.Pumpkin)`, and leave tiles free of dead pumpkins.",
                    "Wait until `measure()` reports the fused patch size (for example >= 9) before harvesting the whole patch."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-pumpkins", "Unlock Pumpkins", "pumpkins"),
                    new UnlockGoal("unlock-fertilizer", "Unlock Fertilizer", "fertilizer"),
                    new CodeGoal(
                        "code-plant-pumpkin",
                        "Plant a pumpkin",
                        CodeCheck.CallWithArg("plant", "Entities.Pumpkin")),
                    new CodeGoal("code-measure", "Use measure()", CodeCheck.Call("measure")),
                    new StateDeltaGoal("state-pumpkin", "Harvest at least 9 pumpkins", "Pumpkin", 9)
                },
                "lesson-12"),

            new LessonDefinition(
                13,
                "Part 4 · Advanced crops",
                "Sunflowers and power",
                "Sunflowers grow on soil; `measure()` reads petals up to 15. Ten max-petal sunflowers give a 5× Power bonus.",
                "Unlock Sunflowers, plant sunflowers, use `measure()`, and harvest at least 1 power.",
                new[]
                {
                    "Till soil and plant with `plant(Entities.Sunflower)`.",
                    "Reroll low-petal sunflowers using `measure() != 15`; keep the 15-petal ones for the field bonus."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-sunflowers", "Unlock Sunflowers", "sunflowers"),
                    new CodeGoal(
                        "code-plant-sunflower",
                        "Plant a sunflower",
                        CodeCheck.CallWithArg("plant", "Entities.Sunflower")),
                    new CodeGoal("code-measure", "Use measure() to read petals", CodeCheck.Call("measure")),
                    new StateDeltaGoal("state-power", "Harvest at least 1 power", "Power", 1)
                },
                "lesson-13"),

            new LessonDefinition(
                14,
                "Part 4 · Advanced crops",
                "Cactus and sorting",
                "Cacti chain-harvest when sorted in ascending rows and columns. `measure()` reads sizes and `swap()` exchanges neighbors.",
                "Unlock Cactus, plant cacti, use `measure()` and `swap()`, and harvest at least 4 cactus.",
                new[]
                {
                    "Buy Cactus, till soil, and plant with `plant(Entities.Cactus)`.",
                    "Bubble-sort rows then columns by comparing `measure()` with `measure(East)`/`measure(North)` and calling `swap(...)`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-cactus", "Unlock Cactus", "cactus"),
                    new CodeGoal(
                        "code-plant-cactus",
                        "Plant a cactus",
                        CodeCheck.CallWithArg("plant", "Entities.Cactus")),
                    new CodeGoal("code-swap", "Sort with swap()", CodeCheck.Call("swap")),
                    new CodeGoal("code-measure", "Read cactus sizes with measure()", CodeCheck.Call("measure")),
                    new StateDeltaGoal("state-cactus", "Harvest at least 4 cactus", "Cactus", 4)
                },
                "lesson-14"),

            new LessonDefinition(
                15,
                "Part 4 · Advanced crops",
                "Polyculture",
                "Polyculture plants request specific companions. `get_companion()` returns a requested entity and tile coordinate.",
                "Unlock Polyculture, use `get_companion()`, and harvest at least 1 crop.",
                new[]
                {
                    "Buy Polyculture, then call `get_companion()` on growing plants.",
                    "Store `(entity, (x, y))` requests in a list and fulfill them when your sweep reaches the requested tile."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-polyculture", "Unlock Polyculture", "polyculture"),
                    new CodeGoal("code-companion", "Read a companion request", CodeCheck.Call("get_companion")),
                    new AnyItemDeltaGoal(
                        "state-resource",
                        "Harvest at least 1 crop (carrot, pumpkin, or cactus)",
                        1,
                        "Carrot",
                        "Pumpkin",
                        "Cactus")
                },
                "lesson-15"),

            new LessonDefinition(
                16,
                "Part 5 · Special economies",
                "Mazes and pathfinding",
                "Grow a maze with a bush and Weird Substance. `can_move(direction)` senses walls and `Entities.Treasure` marks the goal.",
                "Unlock Mazes, use `can_move()` and `measure()`, harvest `Entities.Treasure`, and earn at least 1 gold.",
                new[]
                {
                    "Buy Mazes, then grow a maze with `plant(Entities.Bush)` and `use_item(Items.Weird_Substance, ...)`.",
                    "Follow a wall: try right, straight, left, backward using `can_move()` until `get_entity_type() == Entities.Treasure`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-mazes", "Unlock Mazes", "mazes"),
                    new CodeGoal("code-can-move", "Check walls with can_move()", CodeCheck.Call("can_move")),
                    new CodeGoal("code-measure", "Use measure()", CodeCheck.Call("measure")),
                    new CodeGoal("code-treasure", "Check for Entities.Treasure", CodeCheck.Keyword("Treasure")),
                    new StateDeltaGoal("state-gold", "Find at least 1 gold", "Gold", 1)
                },
                "lesson-16"),

            new LessonDefinition(
                17,
                "Part 5 · Special economies",
                "Dinosaurs and bones",
                "Equip `Hats.Dinosaur_Hat` to start the minigame. Apples extend the run and produce bones; `measure()` returns the apple position.",
                "Unlock Dinosaurs, use `Hats.Dinosaur_Hat` and `measure()`, and collect at least 1 bone.",
                new[]
                {
                    "Buy Dinosaurs; `change_hat(Hats.Dinosaur_Hat)` starts the run and another hat stops it.",
                    "Harvest a blocking tail segment before moving, and use `measure()` to locate the apple."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-dinosaurs", "Unlock Dinosaurs", "dinosaurs"),
                    new CodeGoal("code-hat", "Equip Hats.Dinosaur_Hat", CodeCheck.Keyword("Dinosaur_Hat")),
                    new CodeGoal("code-measure", "Use measure() for the apple", CodeCheck.Call("measure")),
                    new StateDeltaGoal("state-bone", "Collect at least 1 bone", "Bone", 1)
                },
                "lesson-17"),

            new LessonDefinition(
                18,
                "Part 6 · Scale & automation",
                "Megafarm and multi-drone",
                "Unlock Megafarm to spawn workers. `spawn_drone()` returns a handle; `wait_for()` or `has_finished()` coordinates workers.",
                "Unlock Megafarm, call `spawn_drone()`, and coordinate with `wait_for()` or `has_finished()`.",
                new[]
                {
                    "Buy Megafarm, define a worker function, and pass it to `spawn_drone(worker)`.",
                    "Wait for the handle with `wait_for(handle)`, or poll `has_finished(handle)`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-megafarm", "Unlock Megafarm", "megafarm"),
                    new CodeGoal("code-spawn-drone", "Spawn a worker with spawn_drone()", CodeCheck.Call("spawn_drone")),
                    new CodeGoal(
                        "code-wait",
                        "Use wait_for() or has_finished()",
                        CodeCheck.Any(CodeCheck.Call("wait_for"), CodeCheck.Call("has_finished"))),
                    new CodeGoal("code-changed", "Change your code for this lesson", CodeCheck.ChangedCode())
                },
                "lesson-18"),

            new LessonDefinition(
                19,
                "Part 6 · Scale & automation",
                "Dictionaries, utilities, and imports",
                "Dictionaries map keys to values. Utilities like `min`/`max`/`abs`/`len` help, and `import` reuses code from another file.",
                "Unlock Dictionaries, Utilities, and Import; use a dictionary literal and an `import`.",
                new[]
                {
                    "Buy Dictionaries, Utilities, and Import.",
                    "Create `goals = {\"hay\": 100, \"wood\": 50}` and split helpers into a module called with `import`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-dictionaries", "Unlock Dictionaries", "dictionaries"),
                    new UnlockGoal("unlock-utilities", "Unlock Utilities", "utilities"),
                    new UnlockGoal("unlock-import", "Unlock Import", "import"),
                    new CodeGoal("code-dict", "Use a dictionary literal", CodeCheck.DictLiteral()),
                    new CodeGoal("code-import", "Import another file", CodeCheck.Keyword("import")),
                    new CodeGoal("code-changed", "Change your code for this lesson", CodeCheck.ChangedCode())
                },
                "lesson-19"),

            new LessonDefinition(
                20,
                "Part 6 · Scale & automation",
                "Costs and auto-unlock",
                "`get_cost()` reads an unlock's price and `unlock()` buys it from code. Auto-unlock lets scripts purchase upgrades.",
                "Unlock Costs and Auto_Unlock, use `get_cost()` and `unlock()`, and unlock at least 3 new things.",
                new[]
                {
                    "Buy Costs and Auto_Unlock, then read `cost = get_cost(tech)` and farm until you can afford each item.",
                    "Retry `unlock(tech)` if the price changes between the cost check and the purchase."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-costs", "Unlock Costs", "costs"),
                    new UnlockGoal("unlock-auto-unlock", "Unlock Auto_Unlock", "auto_unlock"),
                    new CodeGoal("code-get-cost", "Read costs with get_cost()", CodeCheck.Call("get_cost")),
                    new CodeGoal("code-unlock", "Buy an unlock with unlock()", CodeCheck.Call("unlock")),
                    new UnlockedCountDeltaGoal("state-unlocked-count", "Unlock at least 3 new things", 3)
                },
                "lesson-20"),

            new LessonDefinition(
                21,
                "Part 6 · Scale & automation",
                "Timing, simulation, and debugging",
                "`get_time()` and `get_tick_count()` measure runtime. `simulate()` runs a file headlessly; Debug tools slow execution and shrink the grid.",
                "Unlock Timing, Simulation, and Debug; use `get_time()`/`get_tick_count()` and `simulate()`, and change your code.",
                new[]
                {
                    "Buy Timing, Simulation, and Debug.",
                    "Wrap a benchmark with `start = get_time()` and test a file headlessly with `simulate(\"file.py\", ...)`."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-timing", "Unlock Timing", "timing"),
                    new UnlockGoal("unlock-simulation", "Unlock Simulation", "simulation"),
                    new UnlockGoal("unlock-debug", "Unlock Debug", "debug"),
                    new CodeGoal(
                        "code-time",
                        "Measure time with get_time() or get_tick_count()",
                        CodeCheck.Any(CodeCheck.Call("get_time"), CodeCheck.Call("get_tick_count"))),
                    new CodeGoal("code-simulate", "Run a headless simulation", CodeCheck.Call("simulate")),
                    new CodeGoal("code-changed", "Change your code for this lesson", CodeCheck.ChangedCode())
                },
                "lesson-21"),

            new LessonDefinition(
                22,
                "Part 7 · Endgame",
                "Leaderboard and optimization",
                "The Leaderboard runs timed reset challenges. `leaderboard_run()` starts a board from code without destroying your save.",
                "Unlock Leaderboard, call `leaderboard_run()`, and change your code for the lesson.",
                new[]
                {
                    "Buy Leaderboard, then start a board with `leaderboard_run(Leaderboards.Fastest_Reset, \"script.py\", 1)`.",
                    "Measure a baseline, change one thing, and compare the numbers."
                },
                new GoalDefinition[]
                {
                    new UnlockGoal("unlock-leaderboard", "Unlock Leaderboard", "leaderboard"),
                    new CodeGoal(
                        "code-leaderboard",
                        "Start a timed run with leaderboard_run()",
                        CodeCheck.Call("leaderboard_run")),
                    new CodeGoal("code-changed", "Change your code for this lesson", CodeCheck.ChangedCode())
                },
                "lesson-22"),

            new LessonDefinition(
                23,
                "Part 7 · Endgame",
                "Graduation project: full automation",
                "Combine configuration, resource farms, an unlock engine, and a main loop that buys its own upgrades.",
                "Use `unlock()`, crop and loop constructs, and unlock at least 3 new things after starting this lesson.",
                new[]
                {
                    "Keep an unlock target list and a mixed farm that grows the resources each target needs.",
                    "Retry `unlock()` when the cost changes between checks, and keep the automation loop running."
                },
                new GoalDefinition[]
                {
                    new CodeGoal("code-unlock", "Buy upgrades with unlock()", CodeCheck.Call("unlock")),
                    new CodeGoal(
                        "code-loop",
                        "Automate with a loop (while or for)",
                        CodeCheck.Any(CodeCheck.Keyword("while"), CodeCheck.Keyword("for"))),
                    new CodeGoal("code-plant", "Grow crops with plant()", CodeCheck.Call("plant")),
                    new UnlockedCountDeltaGoal("state-unlocked-count", "Unlock at least 3 new things", 3)
                },
                "lesson-23")
        };

        public static LessonDefinition? Get(int id)
        {
            return All.FirstOrDefault(l => l.Id == id);
        }
    }
}
