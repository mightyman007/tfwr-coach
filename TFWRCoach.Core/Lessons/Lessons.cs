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
                case CodeCheckKind.Any:
                    return Alternatives.Any(a => a.IsSatisfied(report, codeChanged));
                default:
                    return false;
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
            var baselineLevel = context.Baseline.Unlock(_unlock);
            var satisfied = level >= _minLevel;
            var detail = baselineLevel >= _minLevel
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

            var satisfied = _fallback.IsSatisfied(context.Code, context.CodeChangedSinceBaseline);
            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = satisfied,
                Detail = "save.json exposes no position/world state; using code fallback: " + _fallback.Describe()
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
            return new GoalResult
            {
                Id = Id,
                Label = Label,
                Satisfied = satisfied,
                Detail = _check.Describe()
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
                "lesson-3")
        };

        public static LessonDefinition? Get(int id)
        {
            return All.FirstOrDefault(l => l.Id == id);
        }
    }
}
