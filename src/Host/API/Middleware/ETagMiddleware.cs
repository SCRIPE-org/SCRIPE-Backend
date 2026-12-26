using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace API.Middleware;

/// <summary>
/// Middleware to add ETag headers for response caching.
/// Wraps <see cref="FieldProjectionMiddleware"/> so ETags hash the final FLS-projected payload.
/// Uses a bounded buffer that streams straight to the underlying response once a download header,
/// non-200 status, or body size over 5 MB is observed, and always restores <see cref="HttpResponse.Body"/>.
/// Uses SHA256 instead of MD5 for security compliance.
/// </summary>
public sealed class ETagMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ETagMiddleware> _logger;

    // P0.6: Skip ETag computation and buffering for responses larger than 5MB
    internal const long MaxETagBodySize = 5 * 1024 * 1024;

    public ETagMiddleware(RequestDelegate next, ILogger<ETagMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Only apply to GET requests
        if (context.Request.Method != HttpMethod.Get.Method)
        {
            await _next(context);
            return;
        }

        // P0.6: Skip for event streams and WebSocket upgrades
        if (
            context.Request.Headers.Accept.ToString().Contains("text/event-stream")
            || context.WebSockets.IsWebSocketRequest
        )
        {
            await _next(context);
            return;
        }

        // Pre-skip when a download or >5 MB Content-Length is already declared before _next runs
        if (
            context.Response.Headers.ContainsKey("Content-Disposition")
            || context.Response.ContentLength > MaxETagBodySize
        )
        {
            await _next(context);
            return;
        }

        var originalStream = context.Response.Body;
        await using var boundedStream = new BoundedETagBufferStream(
            originalStream,
            context.Response,
            MaxETagBodySize
        );
        context.Response.Body = boundedStream;

        try
        {
            await _next(context);

            // Only apply to successful responses with content within size limit
            if (
                !boundedStream.IsBypassed
                && !context.Response.HasStarted
                && context.Response.StatusCode == StatusCodes.Status200OK
                && boundedStream.BufferedLength > 0
                && !context.Response.Headers.ContainsKey("Content-Disposition")
            )
            {
                // P0.6: Use SHA256 (MD5 is not FIPS-compliant in some environments)
                var hash = SHA256.HashData(boundedStream.BufferedMemory.Span);
                var etag = $"\"{Convert.ToHexString(hash)[..16]}\""; // First 16 hex chars (64 bits)
                context.Response.Headers.ETag = etag;

                // Check If-None-Match header
                if (
                    context.Request.Headers.TryGetValue("If-None-Match", out var requestETag)
                    && requestETag == etag
                )
                {
                    context.Response.StatusCode = StatusCodes.Status304NotModified;
                    context.Response.ContentLength = 0;
                    return;
                }
            }

            await boundedStream.WriteBufferedToOriginalAsync(context.RequestAborted);
        }
        finally
        {
            context.Response.Body = originalStream;
        }
    }

    private sealed class BoundedETagBufferStream : Stream
    {
        private readonly Stream _originalStream;
        private readonly HttpResponse _response;
        private readonly long _maxBytes;
        private MemoryStream? _buffer = new();
        private bool _bypass;

        public BoundedETagBufferStream(Stream originalStream, HttpResponse response, long maxBytes)
        {
            _originalStream = originalStream;
            _response = response;
            _maxBytes = maxBytes;
        }

        public bool IsBypassed => _bypass;
        public long BufferedLength => _buffer?.Length ?? 0;

        public ReadOnlyMemory<byte> BufferedMemory =>
            _buffer is null
                ? ReadOnlyMemory<byte>.Empty
                : new ReadOnlyMemory<byte>(_buffer.GetBuffer(), 0, (int)_buffer.Length);

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _bypass ? _originalStream.Length : (_buffer?.Length ?? 0);

        public override long Position
        {
            get => _bypass ? _originalStream.Position : (_buffer?.Position ?? 0);
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
            if (_bypass)
                _originalStream.Flush();
        }

        public override Task FlushAsync(CancellationToken cancellationToken) =>
            _bypass ? _originalStream.FlushAsync(cancellationToken) : Task.CompletedTask;

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (ShouldBypass(count))
            {
                SwitchToBypass();
                _originalStream.Write(buffer, offset, count);
                return;
            }

            _buffer!.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (ShouldBypass(buffer.Length))
            {
                SwitchToBypass();
                _originalStream.Write(buffer);
                return;
            }

            _buffer!.Write(buffer);
        }

        public override async Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        )
        {
            if (ShouldBypass(count))
            {
                await SwitchToBypassAsync(cancellationToken);
                await _originalStream.WriteAsync(buffer.AsMemory(offset, count), cancellationToken);
                return;
            }

            _buffer!.Write(buffer, offset, count);
        }

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            if (ShouldBypass(buffer.Length))
            {
                await SwitchToBypassAsync(cancellationToken);
                await _originalStream.WriteAsync(buffer, cancellationToken);
                return;
            }

            _buffer!.Write(buffer.Span);
        }

        public async Task WriteBufferedToOriginalAsync(CancellationToken cancellationToken)
        {
            if (!_bypass && _buffer is not null && _buffer.Length > 0)
            {
                await _originalStream.WriteAsync(BufferedMemory, cancellationToken);
            }
        }

        private bool ShouldBypass(int incomingLength) =>
            _bypass
            || _response.StatusCode != StatusCodes.Status200OK
            || _response.Headers.ContainsKey("Content-Disposition")
            || (_response.ContentLength.HasValue && _response.ContentLength.Value > _maxBytes)
            || (_buffer is not null && _buffer.Length + incomingLength > _maxBytes);

        private void SwitchToBypass()
        {
            if (_bypass)
                return;

            _bypass = true;
            if (_buffer is not null)
            {
                if (_buffer.Length > 0)
                {
                    _originalStream.Write(_buffer.GetBuffer(), 0, (int)_buffer.Length);
                }

                _buffer.Dispose();
                _buffer = null;
            }
        }

        private async Task SwitchToBypassAsync(CancellationToken cancellationToken)
        {
            if (_bypass)
                return;

            _bypass = true;
            if (_buffer is not null)
            {
                if (_buffer.Length > 0)
                {
                    await _originalStream.WriteAsync(BufferedMemory, cancellationToken);
                }

                await _buffer.DisposeAsync();
                _buffer = null;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _buffer?.Dispose();
                _buffer = null;
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            if (_buffer is not null)
            {
                await _buffer.DisposeAsync();
                _buffer = null;
            }

            await base.DisposeAsync();
        }
    }
}
