namespace Identity.Application.Abstractions;

/// <summary>
/// Result returned when issuing a new OTP code, pairing the plaintext delivery code
/// with the persisted <c>OtpCode</c> record identifier for transactional binding.
/// </summary>
public sealed record OtpIssueResult(string Code, Guid OtpId);
