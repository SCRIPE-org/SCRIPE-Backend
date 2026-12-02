using System.Text.Json;
using FluentValidation;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Validator for UpdateIdentityProviderCommand. Length limits mirror the persisted column sizes.
/// </summary>
public sealed class UpdateIdentityProviderCommandValidator
    : AbstractValidator<UpdateIdentityProviderCommand>
{
    private const string SlugPattern = "^[a-zA-Z0-9][a-zA-Z0-9_-]*$";

    private static readonly string[] Protocols = ["oidc", "oauth2", "saml"];

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateIdentityProviderCommandValidator"/> class.
    /// </summary>
    public UpdateIdentityProviderCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(100).When(v => v.Name != null);
        RuleFor(v => v.Slug)
            .NotEmpty()
            .MaximumLength(50)
            .Matches(SlugPattern)
            .When(v => v.Slug != null);
        RuleFor(v => v.Protocol)
            .Must(p => p is null || Protocols.Contains(p.Trim().ToLowerInvariant()))
            .WithMessage("Protocol must be one of: oidc, oauth2, saml.");
        RuleFor(v => v.ClientId).MaximumLength(200).When(v => v.ClientId != null);
        RuleFor(v => v.ClientSecret).MaximumLength(200).When(v => v.ClientSecret != null);
        RuleFor(v => v.Scopes).MaximumLength(1000).When(v => v.Scopes != null);
        RuleFor(v => v.SamlCertificate).MaximumLength(16000).When(v => v.SamlCertificate != null);
        RuleFor(v => v.ClaimMappingJson)
            .MaximumLength(4000)
            .Must(BeValidJsonObject)
            .WithMessage("ClaimMappingJson must be a valid JSON object.")
            .When(v => !string.IsNullOrWhiteSpace(v.ClaimMappingJson));

        RuleFor(v => v.Authority)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("Authority must be an absolute http(s) URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.Authority));
        RuleFor(v => v.AuthorizationEndpoint)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("AuthorizationEndpoint must be an absolute http(s) URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.AuthorizationEndpoint));
        RuleFor(v => v.TokenEndpoint)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("TokenEndpoint must be an absolute http(s) URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.TokenEndpoint));
        RuleFor(v => v.UserInformationEndpoint)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("UserInformationEndpoint must be an absolute http(s) URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.UserInformationEndpoint));
        RuleFor(v => v.RedirectUri)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("RedirectUri must be an absolute http(s) URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.RedirectUri));
        RuleFor(v => v.SamlSsoUrl)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("SamlSsoUrl must be an absolute http(s) URL.")
            .When(v => !string.IsNullOrWhiteSpace(v.SamlSsoUrl));
        RuleFor(v => v.SamlIdpEntityId).MaximumLength(500).When(v => v.SamlIdpEntityId != null);

        RuleFor(v => v.IconUrl).MaximumLength(500).When(v => v.IconUrl != null);
        RuleFor(v => v.ButtonColor).MaximumLength(50).When(v => v.ButtonColor != null);
        RuleFor(v => v.ButtonLabel).MaximumLength(200).When(v => v.ButtonLabel != null);
    }

    private static bool BeHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static bool BeValidJsonObject(string? value)
    {
        try
        {
            using var doc = JsonDocument.Parse(value!);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
