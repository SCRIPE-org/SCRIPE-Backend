namespace TestCommon.Authorization;

/// <summary>
/// Declares that the test method it decorates proves an authorization <b>refusal</b> in
/// <see cref="CoveredType"/> -- that is, the test drives that type with a caller lacking the
/// authority the type demands, and asserts the type refuses.
///
/// <para>
/// This attribute exists so the refusal coverage can be <i>counted</i>. The completeness gate
/// (<c>AuthorizationRefusalCoverageTests</c> in <c>tests/AuthorizationGates.Tests</c>)
/// enumerates every production type that gates a refusal on the caller's authority, collects
/// every <see cref="CoveredType"/> declared here, and fails the build naming the difference.
/// Without a machine-readable link, "which handlers have a refusal test" is a question only a
/// human audit can answer -- and the audit that produced this harness found the answer was
/// "none, in any module", precisely because nothing was counting.
/// </para>
///
/// <para>
/// <b>The link is a <c>typeof</c> on purpose.</b> A string handler name would rot silently: rename
/// the handler and the coverage claim keeps pointing at nothing while the gate reports the new name
/// as uncovered and the old claim as satisfied. A <c>typeof</c> reference cannot survive a rename or
/// a deletion -- the test project stops compiling, which is the correct outcome for a coverage
/// claim whose subject no longer exists.
/// </para>
///
/// <para>
/// <b>Only put this on a test that fails when the guard is deleted.</b> That is the entire value
/// of the claim. A test that asserts a status code two different refusals both produce, or that
/// grants the permission and only ever checks the happy path, satisfies the gate while proving
/// nothing -- which is worse than absent coverage, because the gate then certifies a bypass.
/// Pair every refusal with a positive control that reaches past the same gate, so the refusal is
/// attributable to the guard rather than to any of the handler's other failure modes.
/// </para>
///
/// <example>
/// <code>
/// [Fact]
/// [AuthorizationRefusal(typeof(DeleteTenantCommandHandler),
///     "tenants.cascade_delete is required before a tenant with children is destroyed")]
/// public async Task CascadeDelete_ShouldRefuse_WithoutTheCascadePermission() { ... }
/// </code>
/// </example>
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class AuthorizationRefusalAttribute : Attribute
{
    /// <param name="coveredType">
    /// The production type whose refusal this test proves -- a request handler, or a controller
    /// that checks the caller's authority in an action body rather than by attribute.
    /// </param>
    /// <param name="refusal">
    /// What is refused and on what authority, in one line, e.g.
    /// <c>"medias.view gates protected media that is not a low-trust avatar/branding asset"</c>.
    /// Read by humans auditing the claim, never by the gate.
    /// </param>
    public AuthorizationRefusalAttribute(Type coveredType, string refusal)
    {
        CoveredType = coveredType;
        Refusal = refusal;
    }

    /// <summary>The production type whose refusal path this test exercises.</summary>
    public Type CoveredType { get; }

    /// <summary>One-line description of the refusal being proved.</summary>
    public string Refusal { get; }
}
