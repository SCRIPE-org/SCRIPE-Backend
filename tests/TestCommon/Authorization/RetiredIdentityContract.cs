namespace TestCommon.Authorization;

/// <summary>
/// Exact pre-cutover inputs for rejection and migration tests only.
/// Keeping the original spelling here prevents a rename from testing live inputs as invalid.
/// </summary>
public static class RetiredIdentityContract
{
    public const string PrincipalType = "admin";
    public const string SubjectType = "Admin";
    public const string MixedCaseSubjectType = "aDmIn";
    public const string AuthPath = "/api/v1/auth/" + PrincipalType;
    public const string ViewPermission = PrincipalType + "s.view";
}
