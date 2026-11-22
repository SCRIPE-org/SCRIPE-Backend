namespace Core.Infrastructure.Authentication;

/// <summary>
/// Authentication scheme constants for <c>scr_pat_...</c> Personal Access Tokens.
/// </summary>
public static class PersonalAccessTokenDefaults
{
    /// <summary>Authentication scheme name registered in ASP.NET Core authentication.</summary>
    public const string AuthenticationScheme = "PersonalAccessToken";

    /// <summary>Required prefix of every issued SCRIPE Personal Access Token.</summary>
    public const string TokenPrefix = "scr_pat_";
}
