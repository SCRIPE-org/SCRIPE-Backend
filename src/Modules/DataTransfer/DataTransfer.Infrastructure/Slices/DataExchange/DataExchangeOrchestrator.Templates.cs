using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Single-entity and multi-tab localized template workbook generation
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Generates a localized single-entity or multi-sheet template workbook for download.
    /// </summary>
    /// <param name="entityKey">Primary entity key.</param>
    /// <param name="format">Requested output format (xlsx, csv, or tsv).</param>
    /// <param name="locale">Requested header localization (en or ar).</param>
    /// <param name="multiSheet">Whether to build a topologically ordered multi-tab workbook.</param>
    /// <param name="entityKeys">Optional explicit list of entity keys for multi-sheet generation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Binary template artifact, or a validation/not-found/forbidden failure result.</returns>
    public async Task<Result<DataExchangeBinaryFile>> GenerateTemplateAsync(
        string entityKey,
        string format,
        string locale,
        bool multiSheet,
        IReadOnlyList<string>? entityKeys,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
            return Result.Failure<DataExchangeBinaryFile>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange Studio is not enabled for this edition."
                )
            );

        if (multiSheet)
        {
            if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.MultiSheetMigration", ct))
                return Result.Failure<DataExchangeBinaryFile>(
                    Error.Forbidden(
                        "FeatureDisabled",
                        "Multi-Sheet Migration Workbooks are not enabled for this edition."
                    )
                );

            if (!HasPerm("datatransfer.migrations.execute"))
                return Result.Failure<DataExchangeBinaryFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        "Missing permission datatransfer.migrations.execute."
                    )
                );
        }

        var fmt = ParseFormat(format);
        if (multiSheet && fmt != SpreadsheetFormat.Xlsx)
            fmt = SpreadsheetFormat.Xlsx;

        var requestedKeys = multiSheet && entityKeys is { Count: > 0 } ? entityKeys : [entityKey];

        var specs = new List<MultiTabTemplateSheetSpec>();
        var descriptors = new Dictionary<string, DataExchangeEntityDescriptor>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var key in requestedKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var providerResult = ResolveProviderResult(key);
            if (providerResult.IsFailure)
                return Result.Failure<DataExchangeBinaryFile>(providerResult.Error);

            var provider = providerResult.Value;
            var (desc, _) = await BuildEffectiveDescriptorAsync(tenantId, provider, ct);
            if (
                !string.IsNullOrWhiteSpace(desc.RequiredFeatureKey)
                && !await IsFeatureEnabledAsync(tenantId, desc.RequiredFeatureKey, ct)
            )
            {
                return Result.Failure<DataExchangeBinaryFile>(
                    Error.Forbidden(
                        "FeatureDisabled",
                        $"Feature '{desc.RequiredFeatureKey}' is not enabled for this tenant."
                    )
                );
            }

            if (!HasPerm(desc.RequiredImportPermission))
                return Result.Failure<DataExchangeBinaryFile>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        $"Missing required import permission '{desc.RequiredImportPermission}' for '{key}'."
                    )
                );

            descriptors[key] = desc;
            var tabName = MakeSafeSheetName(desc.DisplayNameEn);
            var schemaFingerprint = SpreadsheetStreamEngine.ComputeSchemaFingerprint(desc.Columns);
            specs.Add(new MultiTabTemplateSheetSpec(tabName, key, desc, schemaFingerprint));
        }

        var sortResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
            specs,
            s => s.EntityKey,
            descriptors
        );
        if (sortResult.IsFailure)
            return Result.Failure<DataExchangeBinaryFile>(sortResult.Error);

        using var ms = new MemoryStream();
        await _streamEngine.WriteMultiTabTemplateAsync(ms, fmt, sortResult.Value, locale, ct);

        var ext = FormatToExtension(fmt);
        var contentType = FormatToContentType(fmt);
        var baseName = multiSheet
            ? "scripe-migration-template"
            : $"{entityKey.Replace('.', '-')}-template";
        return Result.Success(
            new DataExchangeBinaryFile(ms.ToArray(), contentType, $"{baseName}.{ext}")
        );
    }

    private static string MakeSafeSheetName(string title)
    {
        var clean = new string(
            title.Where(c => c is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':')).ToArray()
        ).Trim();
        if (string.IsNullOrWhiteSpace(clean))
            return "Data";
        return clean.Length <= 31 ? clean : clean[..31];
    }
}
