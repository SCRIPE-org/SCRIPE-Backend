using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Identity.Application.Tests.Architecture;

/// <summary>
/// Provides deterministic C# source-scanning helpers for
/// <see cref="IdentitySingleResponsibilityAndStructureGateTests"/> without requiring compiled reflection loads.
/// </summary>
internal static partial class IdentityStructureGateScanner
{
    private static readonly Regex NamespaceBlockRegex = NamespaceBlockRegexImpl();
    private static readonly Regex TypeDeclPrefixRegex = TypeDeclPrefixRegexImpl();
    private static readonly Regex RequestHandlerRegex = RequestHandlerRegexImpl();
    private static readonly Regex BusinessThrowRegex = BusinessThrowRegexImpl();
    private static readonly Regex ControllerClassRegex = ControllerClassRegexImpl();
    private static readonly Regex SealedControllerRegex = SealedControllerRegexImpl();

    /// <summary>
    /// Locates the SCRIPE-Backend repository root directory above the current test assembly base path.
    /// </summary>
    /// <returns>Absolute path to <c>SCRIPE-Backend</c>.</returns>
    public static string LocateBackendRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (
                File.Exists(Path.Combine(current.FullName, "SCRIPE.Backend.slnx"))
                || Directory.Exists(Path.Combine(current.FullName, "src", "Modules", "Identity"))
            )
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Unable to locate SCRIPE-Backend root directory above '{AppContext.BaseDirectory}'."
        );
    }

    /// <summary>
    /// Enumerates C# source files under <paramref name="directory"/> excluding build outputs and optional migrations.
    /// </summary>
    /// <param name="directory">Root directory to scan.</param>
    /// <param name="excludeMigrations">True to skip <c>Migrations</c> folders.</param>
    /// <returns>Sorted full file paths.</returns>
    public static IReadOnlyList<string> EnumerateSourceFiles(
        string directory,
        bool excludeMigrations = false
    )
    {
        if (!Directory.Exists(directory))
        {
            return Array.Empty<string>();
        }

        var results = new List<string>();
        foreach (
            var file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
        )
        {
            if (!IsExcludedPath(file, excludeMigrations))
            {
                results.Add(file);
            }
        }

        results.Sort(StringComparer.OrdinalIgnoreCase);
        return results;
    }

    /// <summary>
    /// Returns top-level type names declared at file scope or directly inside a block-scoped namespace (<c>BE-001</c>).
    /// </summary>
    /// <param name="source">Raw C# source text.</param>
    /// <returns>List of declared top-level type names.</returns>
    public static IReadOnlyList<string> GetTopLevelTypeNames(string source)
    {
        var code = StripCommentsAndLiterals(source);
        var namespaceDepth = NamespaceBlockRegex.IsMatch(code) ? 1 : 0;
        var names = new List<string>();
        var braceDepth = 0;

        for (var i = 0; i < code.Length; i++)
        {
            var c = code[i];
            if (c == '{')
            {
                braceDepth++;
                continue;
            }

            if (c == '}')
            {
                if (braceDepth > 0)
                {
                    braceDepth--;
                }

                continue;
            }

            if (
                braceDepth > namespaceDepth
                || (c != 'c' && c != 'r' && c != 's' && c != 'i' && c != 'e' && c != 'd')
            )
            {
                continue;
            }

            var lineStart = code.LastIndexOf('\n', i) + 1;
            var candidate = code.AsSpan(i);
            if (!LooksLikeTypeKeywordAtStart(candidate, out var keywordLen))
            {
                continue;
            }

            var prefix = code.AsSpan(lineStart, i - lineStart);
            if (!TypeDeclPrefixRegex.IsMatch(prefix.ToString()))
            {
                continue;
            }

            var afterKeyword = candidate.Slice(keywordLen).TrimStart();
            var nameEnd = 0;
            while (
                nameEnd < afterKeyword.Length
                && (char.IsLetterOrDigit(afterKeyword[nameEnd]) || afterKeyword[nameEnd] == '_')
            )
            {
                nameEnd++;
            }

            if (nameEnd > 0)
            {
                names.Add(afterKeyword.Slice(0, nameEnd).ToString());
            }
        }

        return names;
    }

    /// <summary>
    /// Evaluates whether a handler file obeys <c>Result</c>/<c>Result&lt;T&gt;</c> return and no-throw contracts.
    /// </summary>
    /// <param name="source">Raw C# handler source text.</param>
    /// <param name="fileName">Handler filename used to classify command vs query handlers.</param>
    /// <param name="allowedRawQueryHandlerNames">Explicitly allowed raw-DTO public query handler class names.</param>
    /// <returns>Failure reason string, or <c>null</c> when compliant.</returns>
    public static string? CheckHandlerCompliance(
        string source,
        string fileName,
        IReadOnlySet<string> allowedRawQueryHandlerNames
    )
    {
        var code = StripCommentsAndLiterals(source);
        if (BusinessThrowRegex.IsMatch(code))
        {
            return "throws business exception instead of returning Result failure";
        }

        var handlerMatch = RequestHandlerRegex.Match(code);
        if (
            !handlerMatch.Success
            || code.Contains("IStreamRequestHandler<", StringComparison.Ordinal)
        )
        {
            return null;
        }

        var responseType = ExtractSecondGenericArgument(
            code,
            handlerMatch.Index + handlerMatch.Length
        );
        if (string.IsNullOrEmpty(responseType))
        {
            return "implements IRequestHandler without Result return type";
        }

        if (
            responseType == "Result"
            || responseType.StartsWith("Result<", StringComparison.Ordinal)
        )
        {
            return null;
        }

        if (
            fileName.EndsWith("QueryHandler.cs", StringComparison.Ordinal)
            && allowedRawQueryHandlerNames.Contains(Path.GetFileNameWithoutExtension(fileName))
        )
        {
            return null;
        }

        return $"returns '{responseType}' instead of Result/Result<T>";
    }

    /// <summary>
    /// Checks whether a controller source file declares an unsealed <c>*Controller</c> class.
    /// </summary>
    /// <param name="source">Raw C# controller source text.</param>
    /// <returns><c>true</c> if an unsealed controller class declaration is present.</returns>
    public static bool HasUnsealedControllerClass(string source)
    {
        var code = StripCommentsAndLiterals(source);
        return ControllerClassRegex.IsMatch(code) && !SealedControllerRegex.IsMatch(code);
    }

    private static bool IsExcludedPath(string filePath, bool excludeMigrations)
    {
        var isBuildArtifact =
            filePath.Contains("\\bin\\", StringComparison.OrdinalIgnoreCase)
            || filePath.Contains("\\obj\\", StringComparison.OrdinalIgnoreCase)
            || filePath.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || filePath.Contains("/obj/", StringComparison.OrdinalIgnoreCase);

        if (isBuildArtifact)
        {
            return true;
        }

        return excludeMigrations
            && (
                filePath.Contains("\\Migrations\\", StringComparison.OrdinalIgnoreCase)
                || filePath.Contains("/Migrations/", StringComparison.OrdinalIgnoreCase)
            );
    }

    [GeneratedRegex(@"^\s*namespace\s+[\w.]+\s*\{", RegexOptions.Multiline)]
    private static partial Regex NamespaceBlockRegexImpl();

    [GeneratedRegex(
        @"^\s*(?:(?:public|internal|private|protected|file|sealed|abstract|static|partial|readonly|ref|unsafe|new)\s+)*$"
    )]
    private static partial Regex TypeDeclPrefixRegexImpl();

    [GeneratedRegex(@"\bIRequestHandler\s*<")]
    private static partial Regex RequestHandlerRegexImpl();

    [GeneratedRegex(
        @"\bthrow\s+new\s+(?:InvalidOperationException|ArgumentException|BusinessException|ApplicationException)\b"
    )]
    private static partial Regex BusinessThrowRegexImpl();

    [GeneratedRegex(@"\bclass\s+\w+Controller\b")]
    private static partial Regex ControllerClassRegexImpl();

    [GeneratedRegex(@"\bsealed\s+(?:partial\s+)?class\s+\w+Controller\b")]
    private static partial Regex SealedControllerRegexImpl();
}
