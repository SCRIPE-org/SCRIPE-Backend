using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Fido2NetLib.Objects;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.User;
using Identity.Application.Mapping;
using Identity.Application.Options;
using Identity.Application.Services;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class Fido2PasskeyServiceTests
{
    private const string Origin = "https://portal.scripe.test";
    private const string RpId = "scripe.test";

    private static Fido2PasskeyService CreateService(WebAuthnOptions? optionsOverride = null)
    {
        var opts =
            optionsOverride
            ?? new WebAuthnOptions
            {
                RpId = RpId,
                RpName = "SCRIPE",
                Origin = Origin,
                Origins = [Origin, "http://localhost:3000"],
                AllowedRpIds = [RpId, "localhost"],
                Timeout = 60000,
                Attestation = "none",
                UserVerification = "required",
            };

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(new DefaultHttpContext());

        return new Fido2PasskeyService(
            new ConfigurationBuilder().Build(),
            accessor,
            NullLogger<Fido2PasskeyService>.Instance,
            Microsoft.Extensions.Options.Options.Create(opts)
        );
    }

    private static (
        byte[] CredentialId,
        ECDsa Ecdsa,
        string AttestationObjectB64Url,
        string ClientDataJsonB64Url
    ) CreateSyntheticRegistrationResponse(string optionsJson, string origin, Guid? aaguid = null)
    {
        using var doc = JsonDocument.Parse(optionsJson);
        var challengeB64Url = doc.RootElement.GetProperty("challenge").GetString()!;

        var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ecdsa.ExportParameters(false);
        var coseWriter = new CborWriter();
        coseWriter.WriteStartMap(5);
        coseWriter.WriteInt32(1);
        coseWriter.WriteInt32(2); // kty: EC2
        coseWriter.WriteInt32(3);
        coseWriter.WriteInt32(-7); // alg: ES256
        coseWriter.WriteInt32(-1);
        coseWriter.WriteInt32(1); // crv: P-256
        coseWriter.WriteInt32(-2);
        coseWriter.WriteByteString(p.Q.X!);
        coseWriter.WriteInt32(-3);
        coseWriter.WriteByteString(p.Q.Y!);
        coseWriter.WriteEndMap();
        var cosePubKey = coseWriter.Encode();

        var credId = RandomNumberGenerator.GetBytes(32);
        var rpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(RpId));
        var aaguidBytes = (
            aaguid ?? Guid.Parse("6028b017-b1d4-4c02-b4b3-afcdafc96bb2")
        ).ToByteArray(bigEndian: true);

        var authData = new List<byte>();
        authData.AddRange(rpIdHash);
        authData.Add(0x5D); // UP(1) | UV(4) | BE(8) | BS(16) | AT(64)
        authData.AddRange([0, 0, 0, 1]); // signCount = 1
        authData.AddRange(aaguidBytes);
        authData.Add((byte)((credId.Length >> 8) & 0xFF));
        authData.Add((byte)(credId.Length & 0xFF));
        authData.AddRange(credId);
        authData.AddRange(cosePubKey);

        var attWriter = new CborWriter();
        attWriter.WriteStartMap(3);
        attWriter.WriteTextString("fmt");
        attWriter.WriteTextString("none");
        attWriter.WriteTextString("attStmt");
        attWriter.WriteStartMap(0);
        attWriter.WriteEndMap();
        attWriter.WriteTextString("authData");
        attWriter.WriteByteString(authData.ToArray());
        attWriter.WriteEndMap();

        var clientData = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                type = "webauthn.create",
                challenge = challengeB64Url,
                origin,
            }
        );

        return (
            credId,
            ecdsa,
            WebAuthnChallengeHelper.ToBase64Url(attWriter.Encode()),
            WebAuthnChallengeHelper.ToBase64Url(clientData)
        );
    }

    private static (
        string AuthenticatorDataB64Url,
        string ClientDataJsonB64Url,
        string SignatureB64Url
    ) CreateSyntheticAssertionResponse(
        string optionsJson,
        string origin,
        ECDsa ecdsa,
        uint signCount,
        bool userPresent = true,
        bool userVerified = true
    )
    {
        using var doc = JsonDocument.Parse(optionsJson);
        var challengeB64Url = doc.RootElement.GetProperty("challenge").GetString()!;

        byte flags = 0x18; // BE(8) | BS(16)
        if (userPresent)
            flags |= 0x01;
        if (userVerified)
            flags |= 0x04;

        var rpIdHash = SHA256.HashData(Encoding.UTF8.GetBytes(RpId));
        var authData = new byte[37];
        Array.Copy(rpIdHash, authData, 32);
        authData[32] = flags;
        authData[33] = (byte)((signCount >> 24) & 0xFF);
        authData[34] = (byte)((signCount >> 16) & 0xFF);
        authData[35] = (byte)((signCount >> 8) & 0xFF);
        authData[36] = (byte)(signCount & 0xFF);

        var clientData = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                type = "webauthn.get",
                challenge = challengeB64Url,
                origin,
            }
        );
        var clientHash = SHA256.HashData(clientData);
        var toSign = new byte[authData.Length + clientHash.Length];
        Array.Copy(authData, toSign, authData.Length);
        Array.Copy(clientHash, 0, toSign, authData.Length, clientHash.Length);

        var signature = ecdsa.SignData(
            toSign,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence
        );

        return (
            WebAuthnChallengeHelper.ToBase64Url(authData),
            WebAuthnChallengeHelper.ToBase64Url(clientData),
            WebAuthnChallengeHelper.ToBase64Url(signature)
        );
    }

    [Theory]
    [InlineData("platform", "platform", "required", "platform")]
    [InlineData("hybrid", null, "required", "hybrid")]
    [InlineData(null, null, "required", "hybrid")]
    [InlineData("cross-platform", "cross-platform", "preferred", "cross-platform")]
    public async Task BeginRegistrationWithMode_ShouldConfigureAttachmentAndResidentKeyCorrectly(
        string? inputMode,
        string? expectedAttachment,
        string expectedResidentKey,
        string expectedCanonicalMode
    )
    {
        var sut = CreateService();

        var result = await sut.BeginRegistrationWithModeAsync(
            Guid.NewGuid(),
            "admin.user",
            "Admin User",
            Array.Empty<byte[]>(),
            mode: inputMode,
            origin: Origin
        );

        result.AttachmentMode.Should().Be(expectedCanonicalMode);
        result.ResolvedOrigin.Should().Be(Origin);
        result.Options.RpId.Should().Be(RpId);
        result
            .Options.AuthenticatorSelection.AuthenticatorAttachment.Should()
            .Be(expectedAttachment);
        result.Options.AuthenticatorSelection.ResidentKey.Should().Be(expectedResidentKey);
        result.OptionsJson.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task BeginRegistrationWithMode_ShouldRejectInvalidMode_AndDisallowedOrigin()
    {
        var sut = CreateService();

        var badModeAct = () =>
            sut.BeginRegistrationWithModeAsync(
                Guid.NewGuid(),
                "admin",
                "Admin",
                Array.Empty<byte[]>(),
                mode: "smartcard",
                origin: Origin
            );
        await badModeAct.Should().ThrowAsync<ArgumentException>();

        var badOriginAct = () =>
            sut.BeginRegistrationWithModeAsync(
                Guid.NewGuid(),
                "admin",
                "Admin",
                Array.Empty<byte[]>(),
                mode: "platform",
                origin: "https://evil-phish.example.net"
            );
        await badOriginAct.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task FullEs256RegistrationAndAssertion_ShouldVerifyMetadata_EnforceUv_AndBlockCloneRegression()
    {
        var sut = CreateService();
        var adminId = Guid.NewGuid();
        var windowsHelloAaguid = Guid.Parse("6028b017-b1d4-4c02-b4b3-afcdafc96bb2");

        var beginReg = await sut.BeginRegistrationWithModeAsync(
            adminId,
            "superadmin",
            "Super Admin",
            Array.Empty<byte[]>(),
            mode: "platform",
            origin: Origin
        );

        var (credId, ecdsa, attestationB64, clientDataB64) = CreateSyntheticRegistrationResponse(
            beginReg.OptionsJson,
            Origin,
            windowsHelloAaguid
        );

        using (ecdsa)
        {
            var regResult = await sut.CompleteRegistrationWithOptionsAsync(
                beginReg.OptionsJson,
                credId,
                attestationB64,
                clientDataB64,
                clientTransports: ["internal", "hybrid"],
                expectedOrigin: Origin
            );

            regResult.CredentialId.Should().Equal(credId);
            regResult.PublicKey.Should().NotBeEmpty();
            regResult.SignCount.Should().Be(1u);
            regResult.IsDiscoverable.Should().BeTrue();
            regResult.AaGuid.Should().Be(windowsHelloAaguid);
            regResult.DeviceType.Should().Be("MultiDevice");
            regResult.IsBackedUp.Should().BeTrue();
            regResult.Transports.Should().Contain("internal").And.Contain("hybrid");

            // Valid assertion advancing signature counter
            var beginAuth = await sut.BeginAuthenticationWithOptionsAsync(
                new (byte[], string?)[] { (credId, "internal,hybrid") },
                Origin
            );
            var validAssertion = CreateSyntheticAssertionResponse(
                beginAuth.OptionsJson,
                Origin,
                ecdsa,
                signCount: 2u,
                userVerified: true
            );

            var assertResult = await sut.VerifyAssertionWithOptionsAsync(
                beginAuth.OptionsJson,
                credId,
                regResult.PublicKey,
                storedSignCount: regResult.SignCount,
                validAssertion.AuthenticatorDataB64Url,
                validAssertion.ClientDataJsonB64Url,
                validAssertion.SignatureB64Url,
                userHandle: adminId.ToByteArray(),
                isUserHandleOwner: (_, handle, _) =>
                    Task.FromResult(handle is not null && new Guid(handle) == adminId),
                expectedOrigin: Origin
            );

            assertResult.CredentialId.Should().Equal(credId);
            assertResult.NewSignCount.Should().Be(2u);
            assertResult.IsBackedUp.Should().BeTrue();

            // Zero-counter synced passkey (0 -> 0) is valid per WebAuthn spec
            var syncedAuth = await sut.BeginAuthenticationWithOptionsAsync(
                new (byte[], string?)[] { (credId, "internal") },
                Origin
            );
            var zeroCounterAssertion = CreateSyntheticAssertionResponse(
                syncedAuth.OptionsJson,
                Origin,
                ecdsa,
                signCount: 0u,
                userVerified: true
            );
            var syncedResult = await sut.VerifyAssertionWithOptionsAsync(
                syncedAuth.OptionsJson,
                credId,
                regResult.PublicKey,
                storedSignCount: 0u,
                zeroCounterAssertion.AuthenticatorDataB64Url,
                zeroCounterAssertion.ClientDataJsonB64Url,
                zeroCounterAssertion.SignatureB64Url,
                expectedOrigin: Origin
            );
            syncedResult.NewSignCount.Should().Be(0u);

            // Missing UV must be rejected
            var uvAuth = await sut.BeginAuthenticationWithOptionsAsync(
                new (byte[], string?)[] { (credId, "internal") },
                Origin
            );
            var noUvAssertion = CreateSyntheticAssertionResponse(
                uvAuth.OptionsJson,
                Origin,
                ecdsa,
                signCount: 3u,
                userVerified: false
            );
            var noUvAct = () =>
                sut.VerifyAssertionWithOptionsAsync(
                    uvAuth.OptionsJson,
                    credId,
                    regResult.PublicKey,
                    storedSignCount: 2u,
                    noUvAssertion.AuthenticatorDataB64Url,
                    noUvAssertion.ClientDataJsonB64Url,
                    noUvAssertion.SignatureB64Url,
                    expectedOrigin: Origin
                );
            await noUvAct.Should().ThrowAsync<InvalidOperationException>();

            // Clone detection: non-zero counter going backwards (5 -> 4) or stagnating (5 -> 5) must fail
            var cloneAuth1 = await sut.BeginAuthenticationWithOptionsAsync(
                new (byte[], string?)[] { (credId, "internal") },
                Origin
            );
            var regressed = CreateSyntheticAssertionResponse(
                cloneAuth1.OptionsJson,
                Origin,
                ecdsa,
                signCount: 4u,
                userVerified: true
            );
            var regressedAct = () =>
                sut.VerifyAssertionWithOptionsAsync(
                    cloneAuth1.OptionsJson,
                    credId,
                    regResult.PublicKey,
                    storedSignCount: 5u,
                    regressed.AuthenticatorDataB64Url,
                    regressed.ClientDataJsonB64Url,
                    regressed.SignatureB64Url,
                    expectedOrigin: Origin
                );
            await regressedAct.Should().ThrowAsync<Exception>();

            var cloneAuth2 = await sut.BeginAuthenticationWithOptionsAsync(
                new (byte[], string?)[] { (credId, "internal") },
                Origin
            );
            var stagnant = CreateSyntheticAssertionResponse(
                cloneAuth2.OptionsJson,
                Origin,
                ecdsa,
                signCount: 5u,
                userVerified: true
            );
            var stagnantAct = () =>
                sut.VerifyAssertionWithOptionsAsync(
                    cloneAuth2.OptionsJson,
                    credId,
                    regResult.PublicKey,
                    storedSignCount: 5u,
                    stagnant.AuthenticatorDataB64Url,
                    stagnant.ClientDataJsonB64Url,
                    stagnant.SignatureB64Url,
                    expectedOrigin: Origin
                );
            await stagnantAct.Should().ThrowAsync<Exception>();

            // UserHandle ownership mismatch must fail
            var ownerAuth = await sut.BeginAuthenticationWithOptionsAsync(
                new (byte[], string?)[] { (credId, "internal") },
                Origin
            );
            var validOwnerSig = CreateSyntheticAssertionResponse(
                ownerAuth.OptionsJson,
                Origin,
                ecdsa,
                signCount: 6u,
                userVerified: true
            );
            var wrongOwnerAct = () =>
                sut.VerifyAssertionWithOptionsAsync(
                    ownerAuth.OptionsJson,
                    credId,
                    regResult.PublicKey,
                    storedSignCount: 5u,
                    validOwnerSig.AuthenticatorDataB64Url,
                    validOwnerSig.ClientDataJsonB64Url,
                    validOwnerSig.SignatureB64Url,
                    userHandle: Guid.NewGuid().ToByteArray(),
                    isUserHandleOwner: (_, _, _) => Task.FromResult(false),
                    expectedOrigin: Origin
                );
            await wrongOwnerAct.Should().ThrowAsync<Exception>();
        }
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "Passkey (Privacy / All-Zero AAGUID)")]
    [InlineData("6028b017-b1d4-4c02-b4b3-afcdafc96bb2", "Windows Hello")]
    [InlineData("ffffffff-ffff-ffff-ffff-ffffffffffff", null)]
    public void PasskeyAaguidCatalog_ShouldResolveExpectedVendors(string aaguid, string? expected)
    {
        PasskeyAaguidCatalog.ResolveVendorName(aaguid).Should().Be(expected);
    }

    [Fact]
    public void AdminPasskeyMaps_ToResponse_ShouldProjectAllFields_UsingCompileTimeMapper()
    {
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var entity = new UserPasskey
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            CredentialId = "cred1234567890",
            PublicKey = "pub",
            DeviceName = "MacBook Touch ID",
            CreatedAt = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc),
            LastUsedAt = new DateTime(2026, 11, 15, 14, 0, 0, DateTimeKind.Utc),
            Transports = "internal,hybrid",
            IsDiscoverable = true,
            Aaguid = "00000000-0000-0000-0000-000000000000",
            AttachmentMode = "platform",
            DeviceType = "MultiDevice",
            IsBackedUp = true,
        };
        idEncryption.Encrypt(entity.Id).Returns("enc-pk-1");

        var dto = entity.ToResponse(idEncryption);

        dto.Id.Should().Be("enc-pk-1");
        dto.DeviceName.Should().Be("MacBook Touch ID");
        dto.CredentialIdMasked.Should().Be("cred1234...");
        dto.Transports.Should().Be("internal,hybrid");
        dto.IsDiscoverable.Should().BeTrue();
        dto.ModelName.Should().Be("Passkey (Privacy / All-Zero AAGUID)");
        dto.AttachmentMode.Should().Be("platform");
        dto.DeviceType.Should().Be("MultiDevice");
        dto.IsBackedUp.Should().BeTrue();
    }

    [Fact]
    public async Task WebAuthnChallengeRepository_ConsumeAtomicallyAsync_ShouldAllowOnlyOneConcurrentConsumer_AndEnforceCeremonyAndAdminIsolation()
    {
        var dbName = $"webauthn_race_{Guid.NewGuid():N}";
        await using var db = IdentityTestDbContextFactory.Create(null, dbName);
        var repo = new WebAuthnChallengeRepository(db);

        var ownerId = Guid.NewGuid();
        var otherAdminId = Guid.NewGuid();
        var sudoChallenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            UserId = ownerId,
            Challenge = "sudo-chal-1",
            ChallengeToken = "tok-sudo-1",
            CeremonyType = "sudo",
            Origin = Origin,
            OptionsJson = "{\"rpId\":\"scripe.test\"}",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = false,
        };
        var anonAuthChallenge = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            UserId = null,
            Challenge = "anon-auth-1",
            ChallengeToken = "tok-anon-1",
            CeremonyType = "authentication",
            Origin = Origin,
            OptionsJson = "{\"rpId\":\"scripe.test\"}",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            IsUsed = false,
        };
        db.WebAuthnChallenges.AddRange(sudoChallenge, anonAuthChallenge);
        await db.SaveChangesAsync();

        // Cross-ceremony and cross-admin isolation checks
        var wrongCeremony = await repo.ConsumeAtomicallyAsync(
            "anon-auth-1",
            "sudo",
            ownerId,
            Origin,
            "tok-anon-1"
        );
        wrongCeremony.Should().BeNull();

        var authenticatedAnonBypass = await repo.ConsumeAtomicallyAsync(
            "anon-auth-1",
            "authentication",
            ownerId,
            Origin,
            "tok-anon-1"
        );
        authenticatedAnonBypass.Should().BeNull();

        var wrongAdmin = await repo.ConsumeAtomicallyAsync(
            "sudo-chal-1",
            "sudo",
            otherAdminId,
            Origin,
            "tok-sudo-1"
        );
        wrongAdmin.Should().BeNull();

        // Concurrent consumption race on the single-use challenge: strictly 1 winner
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable
            .Range(0, 8)
            .Select(_ =>
                Task.Run(async () =>
                {
                    await using var taskDb = IdentityTestDbContextFactory.Create(null, dbName);
                    var taskRepo = new WebAuthnChallengeRepository(taskDb);
                    await barrier.Task;
                    return await taskRepo.ConsumeAtomicallyAsync(
                        "sudo-chal-1",
                        "sudo",
                        ownerId,
                        Origin,
                        "tok-sudo-1"
                    );
                })
            )
            .ToArray();

        barrier.SetResult();
        var outcomes = await Task.WhenAll(tasks);

        outcomes.Count(x => x is not null).Should().Be(1);
        outcomes.Count(x => x is null).Should().Be(7);

        // Subsequent replay fails across a fresh scoped context
        await using var verifyDb = IdentityTestDbContextFactory.Create(null, dbName);
        var verifyRepo = new WebAuthnChallengeRepository(verifyDb);
        var replay = await verifyRepo.ConsumeAtomicallyAsync(
            "sudo-chal-1",
            "sudo",
            ownerId,
            Origin,
            "tok-sudo-1"
        );
        replay.Should().BeNull();
    }

    [Fact]
    public async Task BiometricSudoVerify_ShouldRejectStrippedChallengeToken_WhenServerStoredToken()
    {
        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.IsAdmin.Returns(true);

        var sudoService = Substitute.For<ISudoService>();
        sudoService
            .EnsureNotLockedOutAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var passkeyRepo = Substitute.For<IAdminPasskeyRepository>();
        var challengeRepo = Substitute.For<IWebAuthnChallengeRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var webAuthnService = Substitute.For<IWebAuthnService>();
        var auditService = Substitute.For<IAuditService>();

        var challengeB64Url = WebAuthnChallengeHelper.ToBase64Url(new byte[] { 11, 22, 33, 44 });
        var clientDataJson = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                $"{{\"type\":\"webauthn.get\",\"challenge\":\"{challengeB64Url}\"}}"
            )
        );

        challengeRepo
            .ConsumeAtomicallyAsync(
                challengeB64Url,
                "sudo",
                adminId,
                Arg.Any<string?>(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new WebAuthnChallenge
                {
                    Id = Guid.NewGuid(),
                    UserId = adminId,
                    Challenge = challengeB64Url,
                    CeremonyType = "sudo",
                    ChallengeToken = "expected-server-token",
                    OptionsJson = "{\"rpId\":\"scripe.test\"}",
                }
            );

        var handler = new BiometricSudoVerifyHandler(
            currentUser,
            passkeyRepo,
            challengeRepo,
            unitOfWork,
            webAuthnService,
            sudoService,
            auditService,
            NullLogger<BiometricSudoVerifyHandler>.Instance
        );

        var strippedTokenResult = await handler.Handle(
            new BiometricSudoVerifyCommand(
                "cred-1",
                "auth",
                clientDataJson,
                "sig",
                ChallengeToken: null
            ),
            CancellationToken.None
        );

        strippedTokenResult.IsFailure.Should().BeTrue();
        strippedTokenResult.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task WebAuthnChallengeRepository_ConsumeAtomicallyAsync_ShouldRejectStrippedOrMismatchedChallengeToken_WithoutConsumingRow()
    {
        await using var db = IdentityTestDbContextFactory.Create(null);
        var repo = new WebAuthnChallengeRepository(db);

        var adminId = Guid.NewGuid();
        db.WebAuthnChallenges.Add(
            new WebAuthnChallenge
            {
                Id = Guid.NewGuid(),
                UserId = adminId,
                Challenge = "bound-chal-1",
                ChallengeToken = "tok-bound-1",
                CeremonyType = "registration",
                Origin = Origin,
                OptionsJson = "{\"rp\":{\"id\":\"scripe.test\"}}",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                IsUsed = false,
            }
        );
        await db.SaveChangesAsync();

        (await repo.ConsumeAtomicallyAsync("bound-chal-1", "registration", adminId, Origin, null))
            .Should()
            .BeNull();
        (await repo.ConsumeAtomicallyAsync("bound-chal-1", "registration", adminId, Origin, "   "))
            .Should()
            .BeNull();
        (
            await repo.ConsumeAtomicallyAsync(
                "bound-chal-1",
                "registration",
                adminId,
                Origin,
                "wrong-token"
            )
        )
            .Should()
            .BeNull();

        // Legitimate completion with the real token still succeeds because probes did not burn the row.
        var legitimate = await repo.ConsumeAtomicallyAsync(
            "bound-chal-1",
            "registration",
            adminId,
            Origin,
            "tok-bound-1"
        );
        legitimate.Should().NotBeNull();
        legitimate!.IsUsed.Should().BeTrue();
    }

    [Fact]
    public async Task PasskeyAuthentication_RealEfInMemory_ShouldSucceedForTenantAdmin_WhenCallerContextIsUnauthenticated()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var dbName = $"passkey_tenant_e2e_{Guid.NewGuid():N}";
        var fido2 = CreateService(
            new WebAuthnOptions
            {
                RpId = RpId,
                RpName = "SCRIPE",
                Origin = Origin,
                Origins = [Origin],
                AllowedRpIds = [RpId],
                Timeout = 60000,
                Attestation = "none",
                UserVerification = "required",
            }
        );

        var regBegin = await fido2.BeginRegistrationWithModeAsync(
            adminId,
            "ahly.admin",
            "Al Ahly Admin",
            Array.Empty<byte[]>(),
            mode: "platform",
            origin: Origin
        );
        var (credId, ecdsa, attB64Url, regClientDataB64Url) = CreateSyntheticRegistrationResponse(
            regBegin.OptionsJson,
            Origin
        );
        using var _ = ecdsa;
        var regVerified = await fido2.CompleteRegistrationWithOptionsAsync(
            regBegin.OptionsJson,
            credId,
            attB64Url,
            regClientDataB64Url,
            clientTransports: ["internal"],
            expectedOrigin: Origin
        );

        await using (var seedDb = IdentityTestDbContextFactory.Create(tenantId, dbName))
        {
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Al Ahly SC",
                    Code = "al-ahly-sc",
                    IsActive = true,
                    IsSuspended = false,
                }
            );
            seedDb.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Email = "ahly.admin@scripe-dev.local",
                    Username = "ahly.admin",
                    PasswordHash = "hashed-password",
                    IsActive = true,
                    IsAccountActivated = true,
                }
            );
            seedDb.UserPasskeys.Add(
                new UserPasskey
                {
                    Id = Guid.NewGuid(),
                    UserId = adminId,
                    CredentialId = WebAuthnChallengeHelper.ToBase64Url(regVerified.CredentialId),
                    PublicKey = WebAuthnChallengeHelper.ToBase64Url(regVerified.PublicKey),
                    SignatureCounter = regVerified.SignCount,
                    AttestationType = regVerified.AttestationType,
                    Transports = "internal",
                    IsDiscoverable = true,
                    Aaguid = regVerified.AaGuid.ToString(),
                    DeviceName = "Windows Hello",
                    AttachmentMode = regBegin.AttachmentMode,
                    DeviceType = regVerified.DeviceType,
                    IsBackedUp = regVerified.IsBackedUp,
                    UserHandle = adminId.ToByteArray(),
                }
            );
            await seedDb.SaveChangesAsync();
        }

        // Anonymous /login context has CurrentTenantId == null. Prove base GetByIdAsync is filtered
        // out by BaseDbContext.ApplyTenantFilters while Begin/Verify passkey handlers succeed.
        await using var loginDb = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
        var anonCurrentUser = Substitute.For<ICurrentUser>();
        anonCurrentUser.TenantId.Returns((Guid?)null);

        var adminRepo = new UserRepository(loginDb, anonCurrentUser);
        var passkeyRepo = new AdminPasskeyRepository(loginDb);
        var challengeRepo = new WebAuthnChallengeRepository(loginDb);
        var refreshRepo = new RefreshTokenRepository(loginDb);
        var unitOfWork = new IdentityUnitOfWork(loginDb);

        (await adminRepo.GetByIdAsync(adminId)).Should().BeNull();

        var beginHandler = new BeginPasskeyAuthenticationHandler(
            adminRepo,
            passkeyRepo,
            challengeRepo,
            unitOfWork,
            fido2,
            NullLogger<BeginPasskeyAuthenticationHandler>.Instance
        );
        var beginResult = await beginHandler.Handle(
            new BeginPasskeyAuthenticationCommand("ahly.admin@scripe-dev.local", TenantId: null),
            CancellationToken.None
        );
        beginResult.IsSuccess.Should().BeTrue();
        beginResult.Value.ChallengeToken.Should().NotBeNullOrWhiteSpace();
        beginResult.Value.AllowCredentials.Should().NotBeNullOrEmpty();

        var (authDataB64Url, authClientDataB64Url, sigB64Url) = CreateSyntheticAssertionResponse(
            JsonSerializer.Serialize(new { challenge = beginResult.Value.Challenge }),
            Origin,
            ecdsa,
            signCount: 2
        );

        var jwtService = Substitute.For<IJwtService>();
        jwtService
            .GenerateAdminToken(adminId, "ahly.admin", tenantId, Arg.Any<string?>(), false)
            .Returns("tenant-passkey-jwt");
        jwtService.GenerateRefreshToken().Returns("tenant-passkey-refresh");

        var securityService = Substitute.For<IUserSecurityService>();
        securityService
            .ExtractTokenData(Arg.Any<Identity.Domain.Entities.User>())
            .Returns(
                new TokenGenerationModel(
                    Roles: ["TenantAdmin"],
                    Permissions: ["dashboard.view"],
                    TenantId: tenantId,
                    HierarchyPath: "/",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized-error");
        localizer.NotFound(Arg.Any<string>()).Returns("not-found");

        var verifyHandler = new VerifyPasskeyAuthenticationHandler(
            adminRepo,
            refreshRepo,
            passkeyRepo,
            challengeRepo,
            unitOfWork,
            fido2,
            jwtService,
            securityService,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IMapper>(),
            localizer,
            NullLogger<VerifyPasskeyAuthenticationHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(new SecurityOptions())
        );

        var verifyResult = await verifyHandler.Handle(
            new VerifyPasskeyAuthenticationCommand(
                CredentialIdBase64: Convert.ToBase64String(credId),
                AuthenticatorDataBase64: Convert.ToBase64String(
                    WebAuthnChallengeHelper.FromBase64Url(authDataB64Url)
                ),
                ClientDataJsonBase64: Convert.ToBase64String(
                    WebAuthnChallengeHelper.FromBase64Url(authClientDataB64Url)
                ),
                SignatureBase64: Convert.ToBase64String(
                    WebAuthnChallengeHelper.FromBase64Url(sigB64Url)
                ),
                UserHandleBase64: Convert.ToBase64String(adminId.ToByteArray()),
                TenantId: null,
                DeviceInfo: "Playwright Chromium",
                IpAddress: "127.0.0.1",
                ChallengeToken: beginResult.Value.ChallengeToken
            ),
            CancellationToken.None
        );

        verifyResult.IsSuccess.Should().BeTrue();
        verifyResult.Value.AccessToken.Should().Be("tenant-passkey-jwt");
        verifyResult.Value.RefreshToken.Should().Be("tenant-passkey-refresh");
    }
}
