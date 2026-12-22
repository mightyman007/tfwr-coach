using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TFWRCoach.Core.Code
{
    public enum CodeTokenKind
    {
        Identifier,
        Number,
        String,
        Comment,
        Punctuation,
        Newline,
        Other
    }

    public sealed class CodeToken
    {
        public CodeTokenKind Kind { get; set; }
        public string Text { get; set; } = "";
        public int Line { get; set; }
        public int Column { get; set; }
    }

    public sealed class CodeFileReport
    {
        public string Path { get; set; } = "";
        public string FileName { get; set; } = "";
        public string Hash { get; set; } = "";
        public string Text { get; set; } = "";
        public List<CodeToken> Tokens { get; } = new List<CodeToken>();
    }

    public sealed class CodeReport
    {
        public List<CodeFileReport> Files { get; } = new List<CodeFileReport>();
        public List<string> Warnings { get; } = new List<string>();
        public string CombinedHash { get; set; } = "";
        public bool HasReadErrors { get; set; }

        public IEnumerable<CodeToken> AllTokens =>
            Files.SelectMany(f => f.Tokens);

        public bool HasKeyword(string keyword)
        {
            return FindTokens(CodeTokenKind.Identifier, keyword).Any();
        }

        public bool HasCall(string name)
        {
            foreach (var file in Files)
            {
                var tokens = Significant(file);
                for (var i = 0; i < tokens.Count - 1; i++)
                {
                    if (IsCallAt(tokens, i, name))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public IEnumerable<(string FileName, int Line)> FindKeywordSites(string keyword)
        {
            foreach (var file in Files)
            {
                foreach (var token in file.Tokens)
                {
                    if (token.Kind == CodeTokenKind.Identifier &&
                        string.Equals(token.Text, keyword, StringComparison.Ordinal))
                    {
                        yield return (file.FileName, token.Line);
                    }
                }
            }
        }

        public IEnumerable<(string FileName, int Line, string Text)> FindCallSitesWithArg(
            string name,
            params string[] allowedArgs)
        {
            if (allowedArgs == null || allowedArgs.Length == 0)
            {
                yield break;
            }

            foreach (var file in Files)
            {
                var tokens = Significant(file);
                for (var i = 0; i < tokens.Count - 1; i++)
                {
                    if (!IsCallAt(tokens, i, name))
                    {
                        continue;
                    }

                    var argument = ReadFirstArgument(tokens, i + 1);
                    if (argument.Count == 0)
                    {
                        continue;
                    }

                    foreach (var allowed in allowedArgs)
                    {
                        if (MatchesArgument(argument, allowed))
                        {
                            yield return (file.FileName, tokens[i].Line, tokens[i].Text);
                            break;
                        }
                    }
                }
            }
        }

        public bool HasCallWithArg(string name, params string[] allowedArgs)
        {
            if (allowedArgs == null || allowedArgs.Length == 0)
            {
                return false;
            }

            return FindCallSitesWithArg(name, allowedArgs).Any();
        }

        private static bool IsCallAt(List<CodeToken> tokens, int index, string name)
        {
            return tokens[index].Kind == CodeTokenKind.Identifier &&
                   string.Equals(tokens[index].Text, name, StringComparison.Ordinal) &&
                   tokens[index + 1].Kind == CodeTokenKind.Punctuation &&
                   tokens[index + 1].Text == "(" &&
                   !IsDefinitionName(tokens, index);
        }

        private static List<CodeToken> ReadFirstArgument(List<CodeToken> tokens, int openParenIndex)
        {
            var argument = new List<CodeToken>();
            var depth = 0;
            for (var i = openParenIndex + 1; i < tokens.Count; i++)
            {
                var token = tokens[i];
                var isPunctuation = token.Kind == CodeTokenKind.Punctuation;
                if (isPunctuation && (token.Text == "(" || token.Text == "[" || token.Text == "{"))
                {
                    depth++;
                    argument.Add(token);
                    continue;
                }

                if (isPunctuation && (token.Text == ")" || token.Text == "]" || token.Text == "}"))
                {
                    if (depth == 0)
                    {
                        break;
                    }

                    depth--;
                    argument.Add(token);
                    continue;
                }

                if (isPunctuation && token.Text == "," && depth == 0)
                {
                    break;
                }

                argument.Add(token);
            }

            return argument;
        }

        private static bool MatchesArgument(List<CodeToken> argument, string allowed)
        {
            if (string.IsNullOrWhiteSpace(allowed))
            {
                return false;
            }

            var parts = allowed.Split('.');
            if (parts.Length == 1)
            {
                return argument.Count == 1 &&
                       argument[0].Kind == CodeTokenKind.Identifier &&
                       string.Equals(argument[0].Text, parts[0], StringComparison.Ordinal);
            }

            if (parts.Length != 2)
            {
                return false;
            }

            return argument.Count == 3 &&
                   argument[0].Kind == CodeTokenKind.Identifier &&
                   string.Equals(argument[0].Text, parts[0], StringComparison.Ordinal) &&
                   argument[1].Kind == CodeTokenKind.Punctuation &&
                   argument[1].Text == "." &&
                   argument[2].Kind == CodeTokenKind.Identifier &&
                   string.Equals(argument[2].Text, parts[1], StringComparison.Ordinal);
        }

        public bool HasListLiteral()
        {
            return FindListLiteralSites().Any();
        }

        public IEnumerable<(string FileName, int Line)> FindListLiteralSites()
        {
            foreach (var file in Files)
            {
                var tokens = Significant(file);
                for (var i = 0; i < tokens.Count; i++)
                {
                    if (IsListLiteralAt(tokens, i))
                    {
                        yield return (file.FileName, tokens[i].Line);
                    }
                }
            }
        }

        private static bool IsListLiteralAt(List<CodeToken> tokens, int i)
        {
            if (tokens[i].Kind != CodeTokenKind.Punctuation || tokens[i].Text != "[")
            {
                return false;
            }

            if (i == 0)
            {
                return true;
            }

            var previous = tokens[i - 1];
            var wordBefore = previous.Kind == CodeTokenKind.Identifier ? previous.Text : "";
            var keywordBefore = wordBefore == "in" || wordBefore == "return" ||
                                wordBefore == "if" || wordBefore == "elif" ||
                                wordBefore == "while" || wordBefore == "for" ||
                                wordBefore == "and" || wordBefore == "or" ||
                                wordBefore == "not" || wordBefore == "else";
            var isIndexing = !keywordBefore && (
                previous.Kind == CodeTokenKind.Identifier ||
                previous.Kind == CodeTokenKind.Number ||
                previous.Kind == CodeTokenKind.String ||
                previous.Text == ")" ||
                previous.Text == "]" ||
                previous.Text == "}");
            return !isIndexing;
        }

        public bool HasDictLiteral()
        {
            return FindDictLiteralSites().Any();
        }

        public IEnumerable<(string FileName, int Line)> FindDictLiteralSites()
        {
            foreach (var file in Files)
            {
                var tokens = Significant(file);
                for (var i = 0; i < tokens.Count; i++)
                {
                    if (IsDictLiteralAt(tokens, i))
                    {
                        yield return (file.FileName, tokens[i].Line);
                    }
                }
            }
        }

        private static bool IsDictLiteralAt(List<CodeToken> tokens, int start)
        {
            if (tokens[start].Kind != CodeTokenKind.Punctuation || tokens[start].Text != "{")
            {
                return false;
            }

            var depth = 0;
            for (var i = start; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.Kind != CodeTokenKind.Punctuation)
                {
                    continue;
                }

                if (token.Text == "{" || token.Text == "(" || token.Text == "[")
                {
                    depth++;
                }
                else if (token.Text == "}" || token.Text == ")" || token.Text == "]")
                {
                    depth--;
                    if (depth == 0 && token.Text == "}")
                    {
                        return false;
                    }
                }
                else if (token.Text == ":" && depth == 1)
                {
                    return true;
                }
            }

            return false;
        }

        public bool HasModulo()
        {
            return FindPunctuationSites("%").Any();
        }

        public IEnumerable<(string FileName, int Line)> FindPunctuationSites(string text)
        {
            foreach (var file in Files)
            {
                foreach (var token in file.Tokens)
                {
                    if (token.Kind == CodeTokenKind.Punctuation &&
                        string.Equals(token.Text, text, StringComparison.Ordinal))
                    {
                        yield return (file.FileName, token.Line);
                    }
                }
            }
        }

        public bool HasAssignment()
        {
            return FindAssignmentSites().Any();
        }

        public IEnumerable<(string FileName, int Line)> FindAssignmentSites()
        {
            foreach (var file in Files)
            {
                var tokens = Significant(file);
                var parenDepth = 0;
                var lastLine = -1;
                for (var i = 0; i < tokens.Count; i++)
                {
                    var token = tokens[i];
                    if (token.Line != lastLine)
                    {
                        if (token.Column <= 1 && parenDepth > 0)
                        {
                            parenDepth = 0;
                        }

                        lastLine = token.Line;
                    }

                    if (token.Kind == CodeTokenKind.Punctuation)
                    {
                        if (token.Text == "(")
                        {
                            parenDepth++;
                        }
                        else if (token.Text == ")")
                        {
                            parenDepth = Math.Max(0, parenDepth - 1);
                        }

                        if (token.Text == "]")
                        {
                            if (IsAssignmentEqualsAt(tokens, i))
                            {
                                yield return (file.FileName, token.Line);
                            }
                        }

                        continue;
                    }

                    if (parenDepth != 0 || token.Kind != CodeTokenKind.Identifier ||
                        IsAssignmentBlockedWord(token.Text) ||
                        HasLambdaBeforeOnLine(tokens, i))
                    {
                        continue;
                    }

                    if (IsAssignmentEqualsAt(tokens, i))
                    {
                        yield return (file.FileName, token.Line);
                    }
                }
            }
        }

        private static bool IsAssignmentEqualsAt(List<CodeToken> tokens, int index)
        {
            if (index + 2 >= tokens.Count)
            {
                return false;
            }

            if (tokens[index + 1].Kind != CodeTokenKind.Punctuation || tokens[index + 1].Text != "=")
            {
                return false;
            }

            return !(tokens[index + 2].Kind == CodeTokenKind.Punctuation && tokens[index + 2].Text == "=");
        }

        private static bool HasLambdaBeforeOnLine(List<CodeToken> tokens, int index)
        {
            var line = tokens[index].Line;
            for (var j = index - 1; j >= 0 && tokens[j].Line == line; j--)
            {
                if (tokens[j].Kind == CodeTokenKind.Identifier && tokens[j].Text == "lambda")
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAssignmentBlockedWord(string text)
        {
            switch (text)
            {
                case "if":
                case "elif":
                case "else":
                case "while":
                case "for":
                case "def":
                case "return":
                case "import":
                case "from":
                case "pass":
                case "and":
                case "or":
                case "not":
                case "in":
                case "is":
                    return true;
                default:
                    return false;
            }
        }

        public bool HasDefinedFunctionCall()
        {
            return FindDefinedFunctionCallSites().Any();
        }

        public IEnumerable<(string FileName, int Line)> FindDefinedFunctionCallSites()
        {
            var definedNames = new HashSet<string>(StringComparer.Ordinal);
            var tokenCache = new Dictionary<CodeFileReport, List<CodeToken>>();
            var definitionRanges = new Dictionary<string, List<(CodeFileReport File, int Start, int End)>>(
                StringComparer.Ordinal);

            foreach (var file in Files)
            {
                var tokens = Significant(file);
                tokenCache[file] = tokens;
                for (var i = 0; i < tokens.Count - 1; i++)
                {
                    if (tokens[i].Kind != CodeTokenKind.Identifier ||
                        tokens[i].Text != "def" ||
                        tokens[i + 1].Kind != CodeTokenKind.Identifier)
                    {
                        continue;
                    }

                    var name = tokens[i + 1].Text;
                    definedNames.Add(name);
                    var indent = tokens[i].Column;
                    var defLine = tokens[i].Line;
                    var end = tokens.Count;
                    var bodyDepth = 0;
                    for (var j = i + 2; j < tokens.Count; j++)
                    {
                        var token = tokens[j];
                        if (token.Line > defLine && token.Column <= indent && bodyDepth == 0)
                        {
                            end = j;
                            break;
                        }

                        if (token.Kind == CodeTokenKind.Punctuation)
                        {
                            if (token.Text == "(" || token.Text == "[" || token.Text == "{")
                            {
                                bodyDepth++;
                            }
                            else if (token.Text == ")" || token.Text == "]" || token.Text == "}")
                            {
                                bodyDepth = Math.Max(0, bodyDepth - 1);
                            }
                        }
                    }

                    if (!definitionRanges.TryGetValue(name, out var ranges))
                    {
                        ranges = new List<(CodeFileReport, int, int)>();
                        definitionRanges[name] = ranges;
                    }

                    ranges.Add((file, i, end));
                }
            }

            foreach (var file in Files)
            {
                var tokens = tokenCache[file];
                for (var i = 0; i < tokens.Count - 1; i++)
                {
                    if (!IsCallAt(tokens, i, tokens[i].Kind == CodeTokenKind.Identifier ? tokens[i].Text : ""))
                    {
                        continue;
                    }

                    var name = tokens[i].Text;
                    if (!definedNames.Contains(name))
                    {
                        continue;
                    }

                    var insideOwnDefinition = false;
                    if (definitionRanges.TryGetValue(name, out var ranges))
                    {
                        foreach (var range in ranges)
                        {
                            if (range.File == file && i >= range.Start && i < range.End)
                            {
                                insideOwnDefinition = true;
                                break;
                            }
                        }
                    }

                    if (!insideOwnDefinition)
                    {
                        yield return (file.FileName, tokens[i].Line);
                    }
                }
            }
        }

        public IEnumerable<CodeToken> FindTokens(CodeTokenKind kind, string text)
        {
            return AllTokens.Where(t => t.Kind == kind && string.Equals(t.Text, text, StringComparison.Ordinal));
        }

        public IEnumerable<(string FileName, int Line, string Text)> FindCallSites(string name)
        {
            foreach (var file in Files)
            {
                var tokens = Significant(file);
                for (var i = 0; i < tokens.Count - 1; i++)
                {
                    if (tokens[i].Kind == CodeTokenKind.Identifier &&
                        string.Equals(tokens[i].Text, name, StringComparison.Ordinal) &&
                        tokens[i + 1].Kind == CodeTokenKind.Punctuation &&
                        tokens[i + 1].Text == "(" &&
                        !IsDefinitionName(tokens, i))
                    {
                        yield return (file.FileName, tokens[i].Line, tokens[i].Text);
                    }
                }
            }
        }

        private static List<CodeToken> Significant(CodeFileReport file)
        {
            return file.Tokens
                .Where(t => t.Kind != CodeTokenKind.Comment && t.Kind != CodeTokenKind.Newline)
                .ToList();
        }

        private static bool IsDefinitionName(List<CodeToken> tokens, int index)
        {
            return index > 0 &&
                   tokens[index - 1].Kind == CodeTokenKind.Identifier &&
                   string.Equals(tokens[index - 1].Text, "def", StringComparison.Ordinal);
        }
    }

    public sealed class CodeScanner
    {
        public CodeReport ScanDirectory(string directory)
        {
            var report = new CodeReport();
            if (!System.IO.Directory.Exists(directory))
            {
                return report;
            }

            var files = System.IO.Directory
                .GetFiles(directory, "*.py", System.IO.SearchOption.TopDirectoryOnly)
                .Where(f => !string.Equals(System.IO.Path.GetFileName(f), "__builtins__.py", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var file in files)
            {
                string text;
                try
                {
                    text = System.IO.File.ReadAllText(file);
                }
                catch (Exception ex)
                {
                    report.HasReadErrors = true;
                    report.Warnings.Add("Could not read " + System.IO.Path.GetFileName(file) + ": " + ex.GetType().Name);
                    continue;
                }

                var fileReport = new CodeFileReport
                {
                    Path = file,
                    FileName = System.IO.Path.GetFileName(file),
                    Text = text,
                    Hash = Hash(text)
                };
                fileReport.Tokens.AddRange(Tokenize(text));
                report.Files.Add(fileReport);
            }

            report.CombinedHash = Hash(string.Join("\n", report.Files.Select(f => f.FileName + ":" + f.Hash)));
            return report;
        }

        public static string Hash(string text)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
                var builder = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes)
                {
                    builder.Append(b.ToString("x2"));
                }

                return builder.ToString();
            }
        }

        public static List<CodeToken> Tokenize(string source)
        {
            var tokens = new List<CodeToken>();
            if (source == null)
            {
                return tokens;
            }

            var line = 1;
            var column = 1;
            var i = 0;

            while (i < source.Length)
            {
                var c = source[i];

                if (c == '\r')
                {
                    i++;
                    continue;
                }

                if (c == '\n')
                {
                    tokens.Add(new CodeToken { Kind = CodeTokenKind.Newline, Text = "\n", Line = line, Column = column });
                    line++;
                    column = 1;
                    i++;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    i++;
                    column++;
                    continue;
                }

                if (c == '#')
                {
                    var startLine = line;
                    var startColumn = column;
                    var start = i;
                    while (i < source.Length && source[i] != '\n')
                    {
                        i++;
                        column++;
                    }

                    tokens.Add(new CodeToken
                    {
                        Kind = CodeTokenKind.Comment,
                        Text = source.Substring(start, i - start),
                        Line = startLine,
                        Column = startColumn
                    });
                    continue;
                }

                if (c == '\'' || c == '"')
                {
                    var quote = c;
                    var triple = i + 2 < source.Length && source[i + 1] == quote && source[i + 2] == quote;
                    var startLine = line;
                    var startColumn = column;
                    var start = i;
                    i += triple ? 3 : 1;
                    column += triple ? 3 : 1;

                    while (i < source.Length)
                    {
                        if (triple && i + 2 < source.Length &&
                            source[i] == quote && source[i + 1] == quote && source[i + 2] == quote)
                        {
                            i += 3;
                            column += 3;
                            break;
                        }

                        if (!triple && source[i] == quote)
                        {
                            i++;
                            column++;
                            break;
                        }

                        if (source[i] == '\\' && i + 1 < source.Length)
                        {
                            i += 2;
                            column += 2;
                            continue;
                        }

                        if (source[i] == '\n')
                        {
                            if (!triple)
                            {
                                break;
                            }

                            line++;
                            column = 1;
                            i++;
                            continue;
                        }

                        i++;
                        column++;
                    }

                    tokens.Add(new CodeToken
                    {
                        Kind = CodeTokenKind.String,
                        Text = source.Substring(start, i - start),
                        Line = startLine,
                        Column = startColumn
                    });
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    var startLine = line;
                    var startColumn = column;
                    var start = i;
                    while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                    {
                        i++;
                        column++;
                    }

                    tokens.Add(new CodeToken
                    {
                        Kind = CodeTokenKind.Identifier,
                        Text = source.Substring(start, i - start),
                        Line = startLine,
                        Column = startColumn
                    });
                    continue;
                }

                if (char.IsDigit(c))
                {
                    var startLine = line;
                    var startColumn = column;
                    var start = i;
                    while (i < source.Length && (char.IsDigit(source[i]) || source[i] == '.' || source[i] == '_'))
                    {
                        i++;
                        column++;
                    }

                    tokens.Add(new CodeToken
                    {
                        Kind = CodeTokenKind.Number,
                        Text = source.Substring(start, i - start),
                        Line = startLine,
                        Column = startColumn
                    });
                    continue;
                }

                if ("()[]{}:,.+-*/%=<>!&|^~".IndexOf(c) >= 0)
                {
                    tokens.Add(new CodeToken
                    {
                        Kind = CodeTokenKind.Punctuation,
                        Text = c.ToString(),
                        Line = line,
                        Column = column
                    });
                    i++;
                    column++;
                    continue;
                }

                tokens.Add(new CodeToken
                {
                    Kind = CodeTokenKind.Other,
                    Text = c.ToString(),
                    Line = line,
                    Column = column
                });
                i++;
                column++;
            }

            return tokens;
        }
    }
}
