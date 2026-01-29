using System.Threading.Channels;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// In-memory email queue for background processing.
/// </summary>
public sealed class EmailQueue : IEmailQueue
{
    private readonly Channel<EmailMessage> _queue;

    public EmailQueue()
    {
        // Bounded channel prevents memory issues if emails pile up
        var options = new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.Wait };
        _queue = Channel.CreateBounded<EmailMessage>(options);
    }

    public async ValueTask QueueEmailAsync(EmailMessage message, CancellationToken ct = default)
    {
        await _queue.Writer.WriteAsync(message, ct);
    }

    public async ValueTask<EmailMessage?> DequeueAsync(CancellationToken ct)
    {
        try
        {
            return await _queue.Reader.ReadAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}
