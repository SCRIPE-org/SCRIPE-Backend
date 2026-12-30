using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Passkey;

/// <summary>
/// Regression tests verifying PK-05 hardening: unified 200-char DeviceName limits across
/// entity, DTO DataAnnotations, and FluentValidation rules; localized error responses in
/// Passkey/Sudo handlers and <see cref="SudoService"/>; and EN/AR resource key parity.
/// </summary>
public sealed class PasskeyValidationAndLocalizationTests
{
    [Fact]
    public void UserPasskeyAndDtos_ShouldEnforce200CharDeviceNameMaxLength()
    {
        typeof(UserPasskey)
            .GetProperty(nameof(UserPasskey.DeviceName))!
            .GetCustomAttribute<MaxLengthAttribute>()!
            .Length.Should()
            .Be(200);

        // Positional records MUST carry validation attributes on the primary constructor
        // parameter rather than `[property: ...]`, which ASP.NET Core MVC rejects at runtime.
        static ParameterInfo GetRecordParam(Type recordType, string paramName) =>
            recordType.GetConstructors()[0].GetParameters().Single(p => p.Name == paramName);

        GetRecordParam(
                typeof(BeginPasskeyRegistrationRequest),
                nameof(BeginPasskeyRegistrationRequest.DeviceName)
            )
            .GetCustomAttribute<MaxLengthAttribute>()!
            .Length.Should()
            .Be(200);
        typeof(BeginPasskeyRegistrationRequest)
            .GetProperty(nameof(BeginPasskeyRegistrationRequest.DeviceName))!
            .GetCustomAttribute<ValidationAttribute>()
            .Should()
            .BeNull();

        var completeDeviceParam = GetRecordParam(
            typeof(CompletePasskeyRegistrationRequest),
            nameof(CompletePasskeyRegistrationRequest.DeviceName)
        );
        completeDeviceParam.GetCustomAttribute<RequiredAttribute>().Should().NotBeNull();
        completeDeviceParam.GetCustomAttribute<MaxLengthAttribute>()!.Length.Should().Be(200);
        typeof(CompletePasskeyRegistrationRequest)
            .GetProperty(nameof(CompletePasskeyRegistrationRequest.DeviceName))!
            .GetCustomAttribute<ValidationAttribute>()
            .Should()
            .BeNull();

        var renameParam = GetRecordParam(
            typeof(RenamePasskeyRequest),
            nameof(RenamePasskeyRequest.NewName)
        );
        renameParam.GetCustomAttribute<RequiredAttribute>().Should().NotBeNull();
        renameParam.GetCustomAttribute<MaxLengthAttribute>()!.Length.Should().Be(200);
        typeof(RenamePasskeyRequest)
            .GetProperty(nameof(RenamePasskeyRequest.NewName))!
            .GetCustomAttribute<ValidationAttribute>()
            .Should()
            .BeNull();

        var okName = new string('A', 200);
        var tooLongName = new string('A', 201);

        new BeginPasskeyRegistrationCommandValidator()
            .Validate(new BeginPasskeyRegistrationCommand(okName, "hybrid"))
            .IsValid.Should()
            .BeTrue();
        new BeginPasskeyRegistrationCommandValidator()
            .Validate(new BeginPasskeyRegistrationCommand(tooLongName, "hybrid"))
            .IsValid.Should()
            .BeFalse();

        new CompletePasskeyRegistrationCommandValidator()
            .Validate(new CompletePasskeyRegistrationCommand("att", "cli", okName))
            .IsValid.Should()
            .BeTrue();
        new CompletePasskeyRegistrationCommandValidator()
            .Validate(new CompletePasskeyRegistrationCommand("att", "cli", tooLongName))
            .IsValid.Should()
            .BeFalse();

        new RenamePasskeyCommandValidator()
            .Validate(new RenamePasskeyCommand("enc-id", okName))
            .IsValid.Should()
            .BeTrue();
        new RenamePasskeyCommandValidator()
            .Validate(new RenamePasskeyCommand("enc-id", tooLongName))
            .IsValid.Should()
            .BeFalse();
    }

    [Fact]
    public async Task PasskeyAndSudoHandlers_ShouldResolveLocalizedMessagesViaILocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => $"AR:{c[0]}");
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => $"AR:{c[0]}");
        l.NotFound(Arg.Any<string>()).Returns(c => $"AR:notFound:{c[0]}");

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns((Guid?)null);
        currentUser.IsOperationalUser.Returns(false);

        var regBegin = new BeginPasskeyRegistrationHandler(
            currentUser,
            Substitute.For<IUserRepository>(),
            Substitute.For<IUserPasskeyRepository>(),
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            NullLogger<BeginPasskeyRegistrationHandler>.Instance,
            localizer: l
        );
        var regBeginErr = await regBegin.Handle(
            new BeginPasskeyRegistrationCommand(),
            CancellationToken.None
        );
        regBeginErr.Error.Message.Should().Be("AR:auth.notAuthenticated");

        var regComplete = new CompletePasskeyRegistrationHandler(
            currentUser,
            Substitute.For<IUserPasskeyRepository>(),
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IIdEncryptionService>(),
            NullLogger<CompletePasskeyRegistrationHandler>.Instance,
            localizer: l
        );
        var regCompleteErr = await regComplete.Handle(
            new CompletePasskeyRegistrationCommand("att", "cli", "YubiKey"),
            CancellationToken.None
        );
        regCompleteErr.Error.Message.Should().Be("AR:auth.notAuthenticated");

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("bad-tenant").Returns((Guid?)null);
        var authBegin = new BeginPasskeyAuthenticationHandler(
            Substitute.For<IUserRepository>(),
            Substitute.For<IUserPasskeyRepository>(),
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            NullLogger<BeginPasskeyAuthenticationHandler>.Instance,
            idEncryption: idEnc,
            localizer: l
        );
        var authBeginErr = await authBegin.Handle(
            new BeginPasskeyAuthenticationCommand("admin@test", "bad-tenant"),
            CancellationToken.None
        );
        authBeginErr.Error.Message.Should().Be("AR:auth.invalidTenantId");

        var bioHandler = new BiometricSudoVerifyHandler(
            currentUser,
            Substitute.For<IUserPasskeyRepository>(),
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<ISudoService>(),
            Substitute.For<IAuditService>(),
            NullLogger<BiometricSudoVerifyHandler>.Instance,
            localizer: l
        );
        var bioErr = await bioHandler.Handle(
            new BiometricSudoVerifyCommand("c", "a", "j", "s"),
            CancellationToken.None
        );
        bioErr.Error.Message.Should().Be("AR:auth.notAuthenticated");

        var sudoCmdHandler = new VerifySudoCommandHandler(
            Substitute.For<ISudoService>(),
            currentUser,
            l
        );
        var sudoCmdErr = await sudoCmdHandler.Handle(
            new VerifySudoCommand(new VerifySudoRequest("password", Password: "x")),
            CancellationToken.None
        );
        sudoCmdErr.Error.Message.Should().Be("AR:sudo.userAuthRequired");

        var sudoStatusHandler = new GetSudoStatusQueryHandler(
            Substitute.For<ISudoService>(),
            currentUser,
            l
        );
        var statusErr = await sudoStatusHandler.Handle(
            new GetSudoStatusQuery(),
            CancellationToken.None
        );
        statusErr.Error.Message.Should().Be("AR:sudo.userAuthRequired");

        // Verify SudoService also localizes its domain error responses via ILocalizer.
        var userId = Guid.NewGuid();
        var authUser = Substitute.For<ICurrentUser>();
        authUser.Id.Returns(userId);
        authUser.IsOperationalUser.Returns(true);
        authUser.IsImpersonating.Returns(true);
        var sudoSvc = new SudoService(
            new MemoryDistributedCache(
                Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())
            ),
            Substitute.For<IUserRepository>(),
            Substitute.For<IUserPasskeyRepository>(),
            Substitute.For<IWebAuthnChallengeRepository>(),
            Substitute.For<ITenantRepository>(),
            Substitute.For<IPasswordHasher>(),
            Substitute.For<ITfaService>(),
            Substitute.For<IWebAuthnService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            authUser,
            Substitute.For<IAuditService>(),
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions { Secret = "sudo-unit-test-signing-key-32-chars!" }
            ),
            NullLogger<SudoService>.Instance,
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity([new Claim("jti", "sid-loc")], "Test")
                    ),
                },
            },
            localizer: l
        );
        var impErr = await sudoSvc.VerifyAndIssueAsync(
            userId,
            new VerifySudoRequest("password", Password: "pw")
        );
        impErr.Error.Message.Should().Be("AR:sudo.impersonationForbidden");
    }

    [Fact]
    public void IdentityResources_ShouldMaintainEnArKeyParity_ForPasskeyAndSudoNamespaces()
    {
        var resourcesDir = Path.GetFullPath(
            Path.Combine(
                AppContext.BaseDirectory,
                "..",
                "..",
                "..",
                "..",
                "..",
                "src",
                "Modules",
                "Identity",
                "Identity.Application",
                "Resources"
            )
        );
        using var enDoc = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(resourcesDir, "en.json"))
        );
        using var arDoc = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(resourcesDir, "ar.json"))
        );

        foreach (var section in new[] { "passkey", "sudo" })
        {
            var enKeys = enDoc
                .RootElement.GetProperty(section)
                .EnumerateObject()
                .Select(p => p.Name)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();
            var arKeys = arDoc
                .RootElement.GetProperty(section)
                .EnumerateObject()
                .Select(p => p.Name)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();

            arKeys.Should().Equal(enKeys);
        }
    }
}
