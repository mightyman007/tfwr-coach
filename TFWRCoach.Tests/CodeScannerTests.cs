using System;
using System.IO;
using TFWRCoach.Core.Code;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class CodeScannerTests
{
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
