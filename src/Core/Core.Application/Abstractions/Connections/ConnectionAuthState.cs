namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Authorization authority dimension of a connector connection per CON-DEC-06.
/// </summary>
public enum ConnectionAuthState
{
    /// <summary>Authorization handshake has not yet completed.</summary>
    Pending = 0,

    /// <summary>Valid authorized grant exists for the bound external account.</summary>
    Authorized = 1,

    /// <summary>Grant expired or rotated; same-account re-authorization is required.</summary>
    ReauthRequired = 2,

    /// <summary>Grant was explicitly revoked and cannot authorize traffic.</summary>
    Revoked = 3,
}
