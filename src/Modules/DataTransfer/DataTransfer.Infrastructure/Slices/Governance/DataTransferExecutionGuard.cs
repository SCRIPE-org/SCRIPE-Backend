namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// <see cref="AsyncLocal{T}"/> re-entrancy protection preventing recursive orchestration loops
/// between transactional document generation, report execution, and bulk data exchange pipelines.
/// </summary>
internal static class DataTransferExecutionGuard
{
    private static readonly AsyncLocal<bool> TransactionalDocumentActive = new();
    private static readonly AsyncLocal<bool> ReportExecutionActive = new();
    private static readonly AsyncLocal<bool> DataExchangeExecutionActive = new();

    public static bool TryEnterTransactionalDocument(out IDisposable? scope) =>
        TryEnter(TransactionalDocumentActive, out scope);

    public static bool TryEnterReportExecution(out IDisposable? scope) =>
        TryEnter(ReportExecutionActive, out scope);

    public static bool TryEnterDataExchangeExecution(out IDisposable? scope) =>
        TryEnter(DataExchangeExecutionActive, out scope);

    private static bool TryEnter(AsyncLocal<bool> slot, out IDisposable? scope)
    {
        if (slot.Value)
        {
            scope = null;
            return false;
        }

        slot.Value = true;
        scope = new ResetScope(slot);
        return true;
    }

    private sealed class ResetScope(AsyncLocal<bool> slot) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                slot.Value = false;
            }
        }
    }
}
