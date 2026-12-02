using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Core.Infrastructure.Security;

/// <summary>
/// Persists ASP.NET Core Data Protection XML key-ring entries in a shared Redis list with XXE-safe XML parsing.
/// </summary>
public sealed class RedisDataProtectionXmlRepository : IXmlRepository
{
    private readonly IConnectionMultiplexer _connectionMultiplexer;
    private readonly RedisKey _redisKey;
    private readonly ILogger<RedisDataProtectionXmlRepository>? _logger;

    /// <summary>
    /// Initializes a Redis-backed XML repository sharing a Data Protection key-ring across API replicas.
    /// </summary>
    public RedisDataProtectionXmlRepository(
        IConnectionMultiplexer connectionMultiplexer,
        string redisKey,
        ILogger<RedisDataProtectionXmlRepository>? logger = null
    )
    {
        _connectionMultiplexer =
            connectionMultiplexer ?? throw new ArgumentNullException(nameof(connectionMultiplexer));
        if (string.IsNullOrWhiteSpace(redisKey))
            throw new ArgumentException(
                "Redis Data Protection key must not be empty.",
                nameof(redisKey)
            );

        _redisKey = redisKey;
        _logger = logger;
    }

    /// <summary>
    /// Builds the namespaced Redis key using the configured Cache:InstanceName prefix and DataProtection:RedisKey.
    /// </summary>
    public static string BuildRedisKey(string? instanceName, string? redisKey)
    {
        var normalizedSuffix = string.IsNullOrWhiteSpace(redisKey)
            ? "dataprotection:keys"
            : redisKey.Trim().TrimStart(':');

        if (string.IsNullOrWhiteSpace(instanceName))
            return normalizedSuffix;

        return string.Concat(instanceName.Trim(), normalizedSuffix);
    }

    /// <summary>
    /// Reads all persisted XML key-ring entries from Redis using DTD-prohibited XML parsing.
    /// </summary>
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var database = _connectionMultiplexer.GetDatabase();
        var values = database.ListRange(_redisKey);
        if (values.Length == 0)
            return [];

        var elements = new List<XElement>(values.Length);
        foreach (var value in values)
        {
            if (value.IsNullOrEmpty)
                continue;

            elements.Add(ParseXmlSafely((string)value!));
        }

        return elements.AsReadOnly();
    }

    /// <summary>
    /// Appends a newly generated (encrypted) XML key-ring entry to the shared Redis list.
    /// </summary>
    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);

        var serialized = element.ToString(SaveOptions.DisableFormatting);
        _connectionMultiplexer.GetDatabase().ListRightPush(_redisKey, serialized);
        _logger?.LogInformation(
            "Stored Data Protection XML key-ring entry {FriendlyName} in Redis.",
            friendlyName
        );
    }

    private static XElement ParseXmlSafely(string xml)
    {
        using var stringReader = new StringReader(xml);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        using var reader = XmlReader.Create(stringReader, settings);
        return XElement.Load(reader);
    }
}
