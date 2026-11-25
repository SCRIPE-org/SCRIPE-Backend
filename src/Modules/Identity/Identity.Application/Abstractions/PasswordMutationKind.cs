namespace Identity.Application.Abstractions;

/// <summary>
/// Categorizes the caller flow triggering a password mutation via <see cref="IPasswordMutationService"/>
/// so auditing, notifications, session revocation, and <c>MustChangePassword</c> transitions remain consistent.
/// </summary>
public enum PasswordMutationKind
{
    /// <summary>Authenticated administrator or user rotating their own password.</summary>
    SelfChange = 0,

    /// <summary>Authenticated principal completing a mandatory post-login <c>MustChangePassword</c> rotation.</summary>
    ForceChange = 1,

    /// <summary>Unauthenticated recovery completed with a verified email OTP challenge.</summary>
    PasswordResetOtp = 2,

    /// <summary>Unauthenticated recovery completed with a verified magic-link recovery token.</summary>
    PasswordResetMagicLink = 3,

    /// <summary>Invited administrator or user activating their account via a setup token.</summary>
    AccountActivation = 4,

    /// <summary>Privileged administrator resetting another administrator's password.</summary>
    AdminReset = 5,

    /// <summary>Privileged administrator manually activating/provisioning an administrator's password.</summary>
    ManualSetup = 6,

    /// <summary>Initial account registration / tenant provisioning recording baseline password history.</summary>
    AccountCreation = 7
}
