using AstraFlow.Assertions;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class OtpServiceTests
{
    private readonly IOtpCodeRepository _otpRepository = Substitute.For<IOtpCodeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private OtpService CreateService(
        string verifierKey = "test-otp-verifier-key-with-at-least-32-characters"
    )
    {
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<OtpVerificationResult>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async call =>
            {
                var operation = call.Arg<Func<CancellationToken, Task<OtpVerificationResult>>>();
                var cancellationToken = call.Arg<CancellationToken>();
                var result = await operation(cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return result;
            });

        return new OtpService(
            _otpRepository,
            _unitOfWork,
            Microsoft.Extensions.Options.Options.Create(
                new VerificationSettings { VerifierKey = verifierKey }
            )
        );
    }

    [Fact]
    public void Constructor_RejectsShortVerifierKey()
    {
        var act = () => CreateService("too-short");

        act.Should().Throw<InvalidOperationException>().WithMessage("*Verification:VerifierKey*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsMissingVerifierKey(string? verifierKey)
    {
        var act = () => CreateService(verifierKey!);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Verification:VerifierKey*");
    }

    [Fact]
    public async Task GenerateOtpAsync_PersistsKeyedVerifierAndReturnsRawCodeForDelivery()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                persisted = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var rawCode = await CreateService()
            .GenerateOtpAsync(
                Guid.NewGuid(),
                null,
                "user@example.test",
                null,
                OtpPurpose.PasswordReset
            );

        rawCode.Should().MatchRegex("^[0-9]{6}$", TimeSpan.FromSeconds(1));
        persisted.Should().NotBeNull();
        persisted!.Code.Should().StartWith("A");
        persisted.Code.Should().HaveLength(10);
        persisted.Code.Should().NotBe(rawCode);
        persisted.Email.Should().Be("user@example.test");
    }

    [Fact]
    public async Task VerifyOtpAsync_AcceptsGeneratedCodeAndConsumesIt()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                persisted = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "user@example.test";
        var rawCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(persisted));
        _otpRepository
            .TryConsumeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var result = await service.VerifyOtpAsync(email, rawCode, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeTrue();
        await _otpRepository
            .Received(1)
            .TryConsumeAsync(
                persisted!.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PeekOtpAsync_AcceptsGeneratedCodeWithoutConsumingOrIncrementingAttempts()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                persisted = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "user@example.test";
        var rawCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(persisted));

        var result = await service.PeekOtpAsync(email, rawCode, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeTrue();
        persisted!.IsUsed.Should().BeFalse();
        persisted.Attempts.Should().Be(0);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PeekOtpAsync_CountsIncorrectGuessWithoutConsumingCode()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                persisted = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "user@example.test";
        var rawCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(persisted));
        _otpRepository
            .TryIncrementAttemptsAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        var wrongCode = (rawCode[0] == '0' ? "1" : "0") + rawCode[1..];

        var result = await service.PeekOtpAsync(email, wrongCode, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        result.RemainingAttempts.Should().Be(4);
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                persisted!.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        persisted.IsUsed.Should().BeFalse();
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyOtpAsync_AcceptsLegacyRawCodeOnlyForExistingUnexpiredRows()
    {
        var email = "legacy@example.test";
        var legacyCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            Email = email,
            Code = "042731",
            Purpose = (int)OtpPurpose.PasswordReset,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            MaxAttempts = 5,
        };
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(legacyCode));
        _otpRepository
            .TryConsumeAsync(
                legacyCode.Id,
                legacyCode.Code,
                email,
                (int)OtpPurpose.PasswordReset,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var result = await CreateService()
            .VerifyOtpAsync(email, "042731", OtpPurpose.PasswordReset);

        result.IsValid.Should().BeTrue();
        await _otpRepository
            .Received(1)
            .TryConsumeAsync(
                legacyCode.Id,
                legacyCode.Code,
                email,
                (int)OtpPurpose.PasswordReset,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsExpiredLegacyRawCode()
    {
        var email = "legacy@example.test";
        var legacyCode = new OtpCode
        {
            Id = Guid.NewGuid(),
            Email = email,
            Code = "042731",
            Purpose = (int)OtpPurpose.PasswordReset,
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            MaxAttempts = 5,
        };
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(legacyCode));

        var result = await CreateService()
            .VerifyOtpAsync(email, "042731", OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        legacyCode.IsUsed.Should().BeFalse();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyOtpAsync_CountsIncorrectGuessAgainstKeyedVerifier()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                persisted = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "user@example.test";
        var rawCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(persisted));
        _otpRepository
            .TryIncrementAttemptsAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var wrongCode = (rawCode[0] == '0' ? "1" : "0") + rawCode[1..];
        var result = await service.VerifyOtpAsync(email, wrongCode, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        result.RemainingAttempts.Should().Be(4);
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                persisted!.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        persisted.IsUsed.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyOtpAsync_DoesNotAcceptMalformedVerifierAsLegacyCode()
    {
        var otp = new OtpCode
        {
            Id = Guid.NewGuid(),
            Email = "user@example.test",
            Code = "A1234",
            Purpose = (int)OtpPurpose.PasswordReset,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            MaxAttempts = 5,
        };
        _otpRepository
            .GetLatestValidAsync(otp.Email, otp.Purpose, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(otp));
        _otpRepository
            .TryIncrementAttemptsAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var act = () =>
            CreateService().VerifyOtpAsync(otp.Email, "123456", OtpPurpose.PasswordReset);

        var result = await act();

        result.IsValid.Should().BeFalse();
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                otp.Id,
                otp.Code,
                otp.Email,
                otp.Purpose,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsVerifierTransplantedToDifferentEmailContext()
    {
        OtpCode? first = null;
        OtpCode? second = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                if (first is null)
                    first = otp;
                else
                    second = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var firstEmail = "first@example.test";
        var secondEmail = "second@example.test";
        var firstCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            firstEmail,
            null,
            OtpPurpose.PasswordReset
        );
        await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            secondEmail,
            null,
            OtpPurpose.PasswordReset
        );
        second!.Code = first!.Code;
        _otpRepository
            .GetLatestValidAsync(
                secondEmail,
                (int)OtpPurpose.PasswordReset,
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<OtpCode?>(second));
        _otpRepository
            .TryIncrementAttemptsAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var result = await service.VerifyOtpAsync(secondEmail, firstCode, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                second.Id,
                second.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        second.IsUsed.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsVerifierWhenEmailContextChanges()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var otp = call.Arg<OtpCode>();
                persisted = otp;
                return Task.FromResult(otp);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "original@example.test";
        var rawCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        persisted!.Email = "changed@example.test";
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(persisted));
        _otpRepository
            .TryIncrementAttemptsAsync(
                persisted.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var result = await service.VerifyOtpAsync(email, rawCode, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                persisted.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        persisted.IsUsed.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsVerifierWhenPurposeContextChanges()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                persisted = call.Arg<OtpCode>();
                return Task.FromResult(persisted);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "purpose@example.test";
        var code = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        persisted!.Purpose = (int)OtpPurpose.EmailVerification;
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(persisted));
        _otpRepository
            .TryIncrementAttemptsAsync(
                persisted.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var result = await service.VerifyOtpAsync(email, code, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                persisted.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsVerifierWhenRowIdChanges()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                persisted = call.Arg<OtpCode>();
                return Task.FromResult(persisted);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "row-id@example.test";
        var code = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        persisted!.Id = Guid.NewGuid();
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(persisted));
        _otpRepository
            .TryIncrementAttemptsAsync(
                persisted.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var result = await service.VerifyOtpAsync(email, code, OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        await _otpRepository
            .Received(1)
            .TryIncrementAttemptsAsync(
                persisted.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VerifyOtpAsync_RejectsCodeWhenAtomicConsumptionLosesRace()
    {
        OtpCode? persisted = null;
        _otpRepository
            .AddAsync(Arg.Any<OtpCode>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                persisted = call.Arg<OtpCode>();
                return Task.FromResult(persisted);
            });
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var service = CreateService();
        var email = "race@example.test";
        var rawCode = await service.GenerateOtpAsync(
            null,
            Guid.NewGuid(),
            email,
            null,
            OtpPurpose.PasswordReset
        );
        var readBarrier = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var readCount = 0;
        _otpRepository
            .GetLatestValidAsync(email, (int)OtpPurpose.PasswordReset, Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                if (Interlocked.Increment(ref readCount) == 2)
                    readBarrier.SetResult(true);
                await readBarrier.Task;
                return persisted;
            });
        var consumed = 0;
        _otpRepository
            .TryConsumeAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => Task.FromResult(Interlocked.CompareExchange(ref consumed, 1, 0) == 0));

        var results = await Task.WhenAll(
            service.VerifyOtpAsync(email, rawCode, OtpPurpose.PasswordReset),
            service.VerifyOtpAsync(email, rawCode, OtpPurpose.PasswordReset)
        );

        results.Count(result => result.IsValid).Should().Be(1);
        results.Count(result => !result.IsValid).Should().Be(1);
        await _otpRepository
            .Received(2)
            .TryConsumeAsync(
                persisted!.Id,
                persisted.Code,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task VerifyOtpAsync_ReportsNoAttemptsWhenAtomicLimitIsAlreadyReached()
    {
        var otp = new OtpCode
        {
            Id = Guid.NewGuid(),
            Email = "limited@example.test",
            Code = "A123456789",
            Purpose = (int)OtpPurpose.PasswordReset,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            Attempts = 4,
            MaxAttempts = 5,
        };
        _otpRepository
            .GetLatestValidAsync(otp.Email, otp.Purpose, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<OtpCode?>(otp));
        _otpRepository
            .TryIncrementAttemptsAsync(
                otp.Id,
                otp.Code,
                otp.Email,
                otp.Purpose,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((int?)null);

        var result = await CreateService()
            .VerifyOtpAsync(otp.Email, "000000", OtpPurpose.PasswordReset);

        result.IsValid.Should().BeFalse();
        result.RemainingAttempts.Should().Be(0);
    }
}
