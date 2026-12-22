using System;
using System.IO;
using System.Linq;
using TFWRCoach.Core.Code;
using TFWRCoach.Core.Lessons;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class CodeScannerTests
{
    private static CodeReport ReportFor(string source)
    {
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = source };
        file.Tokens.AddRange(CodeScanner.Tokenize(source));
        report.Files.Add(file);
        return report;
    }

    [Fact]
    public void HasCallWithArgMatchesAllowedEntityArgument()
    {
        // Precondition.
        var report = ReportFor("plant(Entities.Bush)\nplant(Entities.Grass)\n");

        // Under test.
        var bush = report.HasCallWithArg("plant", "Entities.Bush");
        var grass = report.HasCallWithArg("plant", "Entities.Grass");
        var tree = report.HasCallWithArg("plant", "Entities.Tree");

        // Postcondition.
        Assert.True(bush);
        Assert.True(grass);
        Assert.False(tree);
    }

    [Fact]
    public void HasCallWithArgIgnoresCommentsStringsAndDefinitions()
    {
        // Precondition.
        var report = ReportFor("""
        # plant(Entities.Carrot)
        text = "plant(Entities.Carrot)"
        def plant(Entities.Carrot):
            pass
        plant(Entities.Tree)
        """);

        // Under test.
        var carrot = report.HasCallWithArg("plant", "Entities.Carrot");

        // Postcondition.
        Assert.False(carrot);
    }

    [Fact]
    public void HasCallWithArgMatchesMoveDirectionsAndUseItemWater()
    {
        // Precondition.
        var report = ReportFor("""
        move(North)
        move("South")
        move(direction)
        use_item(Items.Water, 2)
        use_item(Items.Fertilizer)
        """);

        // Under test.
        var north = report.HasCallWithArg("move", "North", "East", "South", "West");
        var water = report.HasCallWithArg("use_item", "Items.Water");

        // Postcondition.
        Assert.True(north);
        Assert.True(water);
        Assert.False(report.HasCallWithArg("move", "South"));
        Assert.True(report.HasCallWithArg("use_item", "Items.Fertilizer"));
        Assert.False(report.HasCallWithArg("use_item", "Items.Carrot"));
    }

    [Fact]
    public void HasCallWithArgRejectsWrongCaseConstants()
    {
        // Precondition.
        var report = ReportFor("move(north)\nplant(entities.carrot)\n");

        // Under test / Postcondition.
        Assert.False(report.HasCallWithArg("move", "North"));
        Assert.False(report.HasCallWithArg("plant", "Entities.Carrot"));
    }

    [Fact]
    public void AnyCodeCheckUsesEitherAlternative()
    {
        // Precondition.
        var report = ReportFor("value = get_pos_x()\n");
        var check = CodeCheck.Any(CodeCheck.Call("get_world_size"), CodeCheck.Call("get_pos_x"));

        // Under test.
        var satisfied = check.IsSatisfied(report, codeChanged: false);

        // Postcondition.
        Assert.True(satisfied);
        Assert.True(CodeCheck.Any(CodeCheck.Call("get_world_size"), CodeCheck.Call("get_pos_y"))
            .IsSatisfied(report, codeChanged: false) == false);
    }

    [Fact]
    public void FindsSimpleAssignmentAndShowsLine()
    {
        // Precondition.
        var report = ReportFor("# count = 5\ncount = 0\n");

        // Under test.
        var sites = report.FindAssignmentSites().ToList();

        // Postcondition.
        Assert.True(report.HasAssignment());
        Assert.Contains("main.py:2", sites.Select(s => s.FileName + ":" + s.Line));
    }

    [Fact]
    public void AssignmentRejectsComparisonsKeywordArgsCompoundAndForTargets()
    {
        // Precondition.
        var comparisons = ReportFor("if count == 1:\n    pass\nif count != 2:\n    pass\nif count <= 3:\n    pass\nif count >= 4:\n    pass\n");
        var keywordArg = ReportFor("def f(x=1):\n    return g(y=2)\n");
        var compound = ReportFor("count += 1\ncount -= 1\n");
        var forLoop = ReportFor("for x in range(3):\n    pass\n");

        // Under test / Postcondition.
        Assert.False(comparisons.HasAssignment());
        Assert.False(keywordArg.HasAssignment());
        Assert.False(compound.HasAssignment());
        Assert.False(forLoop.HasAssignment());
    }

    [Fact]
    public void FindsSubscriptAssignmentAndAssignmentAfterUnbalancedParen()
    {
        // Precondition.
        var subscript = ReportFor("a[0] = 1\n");
        var unbalanced = ReportFor("f(\ncount = 0\n");

        // Under test / Postcondition.
        Assert.True(subscript.HasAssignment());
        Assert.True(unbalanced.HasAssignment());
    }

    [Fact]
    public void AssignmentIgnoresLambdaDefaultArguments()
    {
        // Precondition.
        var report = ReportFor("fn = lambda x=1: x\n");

        // Under test.
        var sites = report.FindAssignmentSites().ToList();

        // Postcondition.
        Assert.Contains("main.py:1", sites.Select(s => s.FileName + ":" + s.Line));
        Assert.Single(sites);
    }

    [Fact]
    public void SetLiteralIsNotADictionaryLiteral()
    {
        // Precondition.
        var setLiteral = ReportFor("values = {1, 2}\n");
        var dictLiteral = ReportFor("values = {\"a\": 1}\n");

        // Under test / Postcondition.
        Assert.False(setLiteral.HasDictLiteral());
        Assert.True(dictLiteral.HasDictLiteral());
    }

    [Fact]
    public void FindsDefinedFunctionAndCallButNotDefinitionOrRecursionAlone()
    {
        // Precondition.
        var definitionOnly = ReportFor("def celebrate():\n    do_a_flip()\n");
        var recursionOnly = ReportFor("def foo():\n    foo()\n");
        var called = ReportFor("def foo():\n    pass\nfoo()\n");

        // Under test.
        var calledSites = called.FindDefinedFunctionCallSites().ToList();

        // Postcondition.
        Assert.False(definitionOnly.HasDefinedFunctionCall());
        Assert.False(recursionOnly.HasDefinedFunctionCall());
        Assert.True(called.HasDefinedFunctionCall());
        Assert.Contains("main.py:3", calledSites.Select(s => s.FileName + ":" + s.Line));
    }

    [Fact]
    public void FindsDefinedFunctionCalledFromAnotherFile()
    {
        // Precondition.
        var report = new CodeReport();
        var helper = new CodeFileReport { FileName = "helpers.py" };
        helper.Tokens.AddRange(CodeScanner.Tokenize("def harvest_n(n):\n    pass\n"));
        report.Files.Add(helper);
        var main = new CodeFileReport { FileName = "main.py" };
        main.Tokens.AddRange(CodeScanner.Tokenize("harvest_n(3)\n"));
        report.Files.Add(main);

        // Under test.
        var sites = report.FindDefinedFunctionCallSites().ToList();

        // Postcondition.
        Assert.True(report.HasDefinedFunctionCall());
        Assert.Contains("main.py:1", sites.Select(s => s.FileName + ":" + s.Line));
    }

    [Fact]
    public void FindsKeywordsOutsideCommentsAndStrings()
    {
        var tokens = CodeScanner.Tokenize("""
        # while this is a comment
        message = "while in a string"
        while True:
            harvest()
        """);
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = "" };
        file.Tokens.AddRange(tokens);
        report.Files.Add(file);

        Assert.True(report.HasKeyword("while"));
        Assert.True(report.HasCall("harvest"));
        Assert.Single(report.FindTokens(CodeTokenKind.Identifier, "while"));
    }

    [Fact]
    public void DetectsCallsListsDictsAndModulo()
    {
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = "" };
        file.Tokens.AddRange(CodeScanner.Tokenize("""
        crops = [Entities.Carrot, Entities.Pumpkin]
        lookup = {"a": 1}
        value = (get_pos_x() + get_pos_y()) % 2
        plant(Entities.Carrot)
        """));
        report.Files.Add(file);

        Assert.True(report.HasListLiteral());
        Assert.True(report.HasDictLiteral());
        Assert.True(report.HasModulo());
        Assert.True(report.HasCall("plant"));
        Assert.True(report.HasCall("get_pos_x"));
    }

    [Fact]
    public void ScansDirectoryAndHashesFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tfwr-coach-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "main.py"), "while True:\n    harvest()\n");
            File.WriteAllText(Path.Combine(dir, "helpers.py"), "def farm():\n    pass\n");
            File.WriteAllText(Path.Combine(dir, "__builtins__.py"), "def harvest():\n    pass\n");

            var report = new CodeScanner().ScanDirectory(dir);

            Assert.Equal(2, report.Files.Count);
            Assert.True(report.HasKeyword("while"));
            Assert.True(report.HasKeyword("def"));
            Assert.True(report.HasCall("harvest"));
            Assert.False(string.IsNullOrWhiteSpace(report.CombinedHash));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void TripleQuotedStringDoesNotExposeKeywords()
    {
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = "" };
        file.Tokens.AddRange(CodeScanner.Tokenize("text = \"\"\"\nwhile harvest\n\"\"\"\ndo_a_flip()\n"));
        report.Files.Add(file);

        Assert.False(report.HasKeyword("while"));
        Assert.True(report.HasCall("do_a_flip"));
    }

    [Fact]
    public void IndexingIsNotAListLiteral()
    {
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = "" };
        file.Tokens.AddRange(CodeScanner.Tokenize("value = crops[0]\n"));
        report.Files.Add(file);

        Assert.False(report.HasListLiteral());
    }

    [Fact]
    public void ListsAfterInAndReturnAreStillListLiterals()
    {
        foreach (var code in new[] { "for x in [1, 2]:\n    pass\n", "def f():\n    return [1, 2]\n" })
        {
            var report = new CodeReport();
            var file = new CodeFileReport { FileName = "main.py", Text = "" };
            file.Tokens.AddRange(CodeScanner.Tokenize(code));
            report.Files.Add(file);
            Assert.True(report.HasListLiteral());
        }
    }

    [Fact]
    public void FunctionDefinitionIsNotACall()
    {
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = "" };
        file.Tokens.AddRange(CodeScanner.Tokenize("def harvest():\n    pass\nharvest()\n"));
        report.Files.Add(file);

        Assert.True(report.HasCall("harvest"));
        Assert.Single(report.FindCallSites("harvest"));
    }

    [Fact]
    public void UnclosedSingleQuoteDoesNotSwallowFollowingLines()
    {
        var report = new CodeReport();
        var file = new CodeFileReport { FileName = "main.py", Text = "" };
        file.Tokens.AddRange(CodeScanner.Tokenize("message = 'oops\nharvest()\n"));
        report.Files.Add(file);

        Assert.True(report.HasCall("harvest"));
    }
}
