using System.Security.Cryptography;
using System.Text;

namespace Core.Infrastructure.Security;

/// <summary>
/// DelegatingHandler that automatically adds HMAC-SHA256 signed headers to every outgoing
/// internal service-to-service HTTP request. Validated server-side by <see cref="InternalServiceOnlyFilter"/>.
///
/// The canonical string matches AWS Signature V4 principles:
///   "METHOD\nPATH\nNONCE\nTIMESTAMP"
///
/// This ensures a signature issued for GET /internal/permissions cannot be replayed
/// against POST /internal/features (cross-endpoint replay protection).
///
/// Registration in DI:
/// <code>
///   services.AddTransient(_ => new InternalServiceRequestSigner(internalKey));
///   services.AddHttpClient&lt;IFeatureChecker, HttpFeatureChecker&gt;(client => { ... })
///           .AddHttpMessageHandler&lt;InternalServiceRequestSigner&gt;()
///           .AddStandardResilienceHandler();
/// </code>
/// </summary>
public sealed class InternalServiceRequestSigner : DelegatingHandler
{
    private readonly string _sharedSecret;

    public InternalServiceRequestSigner(string sharedSecret)
    {
        _sharedSecret = sharedSecret;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        // Build a fresh nonce + timestamp for every request (prevents pre-computation and replay)
        var nonce = Guid.NewGuid().ToString("N");
        var timestamp = DateTimeOffset.UtcNow.ToString("O"); // ISO 8601 round-trip

        // Canonical string: METHOD\nPATH_AND_QUERY\nBODY_SHA256\nNONCE\nTIMESTAMP  (same as InternalServiceOnlyFilter)
        var method = (request.Method.Method ?? "GET").ToUpperInvariant();
        var pathAndQuery = request.RequestUri switch
        {
            null => "/",
            { IsAbsoluteUri: true } uri => uri.PathAndQuery,
            var rel => rel.OriginalString.StartsWith('/')
                ? rel.OriginalString
                : "/" + rel.OriginalString,
        };
        var bodyBytes = request.Content is not null
            ? await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false)
            : [];
        var bodySha256 = Convert.ToHexString(SHA256.HashData(bodyBytes)).ToLowerInvariant();
        var canonical = InternalServiceOnlyFilter.BuildCanonical(
            method,
            pathAndQuery,
            bodySha256,
            nonce,
            timestamp
        );

        // Compute HMAC-SHA256 of the canonical string using the shared secret
        var keyBytes = Encoding.UTF8.GetBytes(_sharedSecret);
        var messageBytes = Encoding.UTF8.GetBytes(canonical);
        var hmac = Convert.ToBase64String(HMACSHA256.HashData(keyBytes, messageBytes));

        // Remove any stale copies and attach the fresh signed headers
        request.Headers.Remove(InternalServiceOnlyFilter.HmacHeader);
        request.Headers.Remove(InternalServiceOnlyFilter.TimestampHeader);
        request.Headers.Remove(InternalServiceOnlyFilter.NonceHeader);

        request.Headers.TryAddWithoutValidation(InternalServiceOnlyFilter.HmacHeader, hmac);
        request.Headers.TryAddWithoutValidation(
            InternalServiceOnlyFilter.TimestampHeader,
            timestamp
        );
        request.Headers.TryAddWithoutValidation(InternalServiceOnlyFilter.NonceHeader, nonce);

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
