namespace API.Controllers.Venue;

/// <summary>
/// Request payload for exchanging a guest portal URL fragment token into an authenticated cookie session.
/// </summary>
/// <param name="Token">Raw guest bearer token extracted client-side from the URL fragment.</param>
public sealed record ExchangeGuestSessionApiRequest(string Token);
