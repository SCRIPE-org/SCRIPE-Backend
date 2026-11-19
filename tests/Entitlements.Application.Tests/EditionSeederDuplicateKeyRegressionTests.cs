using System.Text.RegularExpressions;
using AstraFlow.Assertions;

namespace Entitlements.Application.Tests;

/// <summary>
/// Stage-2 regression guard (2.5): detects duplicate feature-key assignments inside
/// EditionSeeder.cs's dictionary-initializer blocks by parsing the C# SOURCE TEXT.
///
/// C#'s indexer-initializer syntax (["Key"] = value) does not error on a duplicate key —
/// the later assignment silently wins at compile time (F-10: this shipped
/// Analytics.Dashboards.MaxPerTenant = 0 to Pro-tier tenants instead of the intended 5).
/// Inspecting the resulting runtime Dictionary can never catch this — duplicates are
/// already collapsed by the time the dictionary exists — so this test reads the .cs file
/// as text instead.
/// </summary>
public sealed partial class EditionSeederDuplicateKeyRegressionTests
{
    private static readonly Regex MethodDeclaration = MyRegex();

    private static readonly Regex DictionaryStart = MyRegex1();

    private static readonly Regex KeyAssignment = MyRegex2();

    [Fact]
    public void FeatureValueDictionaries_MustNotContainDuplicateKeysWithinTheSameBlock()
    {
        var path = RepoSourceLocator.Find(
            "src",
            "Modules",
            "Entitlements",
            "Entitlements.Infrastructure",
            "Persistence",
            "Seeding",
            "EditionSeeder.cs"
        );

        var source = File.ReadAllText(path);

        var methodMatches = MethodDeclaration
            .Matches(source)
            .Select(m => (Name: m.Groups[1].Value, Index: m.Index))
            .OrderBy(m => m.Index)
            .ToList();

        var violations = new List<string>();
        var blocksScanned = 0;

        foreach (Match dictMatch in DictionaryStart.Matches(source))
        {
            blocksScanned++;
            var openBraceIndex = dictMatch.Index + dictMatch.Length - 1;
            var closeBraceIndex = FindMatchingBrace(source, openBraceIndex);

            var block = source.Substring(openBraceIndex + 1, closeBraceIndex - openBraceIndex - 1);
            var blockOffset = openBraceIndex + 1;

            var methodName =
                methodMatches.LastOrDefault(m => m.Index < dictMatch.Index).Name
                ?? "<unknown method>";

            var seen = new Dictionary<string, int>();
            foreach (Match keyMatch in KeyAssignment.Matches(block))
            {
                var key = keyMatch.Groups[1].Value;
                var absoluteIndex = blockOffset + keyMatch.Index;
                var line = CountLines(source, absoluteIndex);

                if (seen.TryGetValue(key, out var firstLine))
                {
                    violations.Add(
                        $"{methodName}(): key \"{key}\" assigned more than once "
                            + $"(first at line {firstLine}, again at line {line}) — C# silently "
                            + "keeps only the last value in an indexer-initializer."
                    );
                }
                else
                {
                    seen[key] = line;
                }
            }
        }

        // Sanity check: fail loudly if the regex stops matching EditionSeeder's shape
        // (e.g. after a refactor) instead of silently scanning zero blocks and passing vacuously.
        blocksScanned
            .Should()
            .BeGreaterThanOrEqualTo(
                5,
                "EditionSeeder.cs is expected to contain at least the Free/Standard/Enterprise "
                    + "values dictionaries plus the Free/Standard override dictionaries"
            );

        violations
            .Should()
            .BeEmpty(
                "EditionSeeder.cs dictionary-initializer blocks must not contain duplicate "
                    + "[\"Key\"] = value assignments — duplicates silently overwrite earlier "
                    + $"values with no compiler error. Violations found:\n{string.Join("\n", violations)}"
            );
    }

    private static int CountLines(string source, int index)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (source[i] == '\n')
                line++;
        }
        return line;
    }

    private static int FindMatchingBrace(string source, int openBraceIndex)
    {
        var depth = 0;
        var inString = false;

        for (var i = openBraceIndex; i < source.Length; i++)
        {
            var c = source[i];

            if (inString)
            {
                if (c == '\\')
                {
                    i++; // skip the escaped character
                }
                else if (c == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (c == '"')
            {
                inString = true;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                    return i;
            }
        }

        throw new InvalidOperationException(
            "Unbalanced braces while scanning an EditionSeeder.cs dictionary-initializer block."
        );
    }

    [GeneratedRegex(
        @"(?:public|private)\s+static\s+[\w<>,\.\?\[\]\s]+?\s+(Get\w+)\s*\(",
        RegexOptions.Compiled
    )]
    private static partial Regex MyRegex();

    [GeneratedRegex(@"Dictionary<\s*string\s*,\s*string\s*>\s*\{", RegexOptions.Compiled)]
    private static partial Regex MyRegex1();

    [GeneratedRegex(@"\[\s*""((?:[^""\\]|\\.)+)""\s*\]\s*=", RegexOptions.Compiled)]
    private static partial Regex MyRegex2();
}
