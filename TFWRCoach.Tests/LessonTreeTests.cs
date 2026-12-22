using System.Linq;
using TFWRCoach.Core.Lessons;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class LessonTreeTests
{
    [Fact]
    public void BuildGroupsAll23LessonsIntoOrderedPartBranches()
    {
        // Precondition.
        var lessons = LessonCatalog.All;

        // Under test.
        var branches = LessonTree.Build(lessons);

        // Postcondition.
        Assert.Equal(8, branches.Count);
        Assert.Equal(new[] { 1 }, branches[0].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7 }, branches[1].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 8, 9 }, branches[2].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 10, 11 }, branches[3].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 12, 13, 14, 15 }, branches[4].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 16, 17 }, branches[5].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 18, 19, 20, 21 }, branches[6].Lessons.Select(l => l.Id));
        Assert.Equal(new[] { 22, 23 }, branches[7].Lessons.Select(l => l.Id));
        Assert.Equal("Part 0 · Start here", branches[0].Part);
        Assert.Equal("Part 7 · Endgame", branches[7].Part);
    }

    [Fact]
    public void BuildOrdersReversedInputAndKeepsPartBranchesTogether()
    {
        // Precondition.
        var reversed = LessonCatalog.All.Reverse().ToList();

        // Under test.
        var branches = LessonTree.Build(reversed);

        // Postcondition.
        Assert.Equal(8, branches.Count);
        Assert.Equal(23, branches.Sum(b => b.Lessons.Count));
        Assert.Equal(Enumerable.Range(1, 23), branches.SelectMany(b => b.Lessons).Select(l => l.Id));
        Assert.All(branches, b => Assert.All(b.Lessons, l => Assert.Equal(b.Part, l.Part)));
    }

    [Fact]
    public void BuildReturnsEmptyListForNoLessons()
    {
        // Precondition.
        var lessons = Enumerable.Empty<LessonDefinition>();

        // Under test.
        var branches = LessonTree.Build(lessons);

        // Postcondition.
        Assert.Empty(branches);
    }
}
