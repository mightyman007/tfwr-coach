using System.Collections.Generic;
using System.Linq;

namespace TFWRCoach.Core.Lessons
{
    public sealed class LessonTreeBranch
    {
        public LessonTreeBranch(string part, IReadOnlyList<LessonDefinition> lessons)
        {
            Part = part;
            Lessons = lessons;
        }

        public string Part { get; }
        public IReadOnlyList<LessonDefinition> Lessons { get; }
    }

    public static class LessonTree
    {
        public static IReadOnlyList<LessonTreeBranch> Build(IEnumerable<LessonDefinition> lessons)
        {
            var ordered = (lessons ?? Enumerable.Empty<LessonDefinition>())
                .OrderBy(l => l.Id)
                .ToList();
            var branches = new List<LessonTreeBranch>();
            var currentPart = "";
            List<LessonDefinition>? currentLessons = null;

            foreach (var lesson in ordered)
            {
                if (currentLessons == null ||
                    !string.Equals(lesson.Part, currentPart, System.StringComparison.Ordinal))
                {
                    currentPart = lesson.Part;
                    currentLessons = new List<LessonDefinition>();
                    branches.Add(new LessonTreeBranch(currentPart, currentLessons));
                }

                currentLessons.Add(lesson);
            }

            return branches;
        }
    }
}
