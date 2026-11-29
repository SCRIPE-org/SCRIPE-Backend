using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Queries;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

/// <summary>
/// Regression coverage for the SCRIPE full-system recovery's Custom Fields
/// incident: opening the workspace with a malformed/stale/tampered id
/// produced an uncontrolled HTTP 500 instead of a typed NotFound response.
///
/// Root cause: GetCustomFieldByIdQueryHandler, UpdateCustomFieldCommandHandler,
/// and DeleteCustomFieldCommandHandler all call the THROWING
/// <see cref="IIdEncryptionService.Decrypt"/> directly. Its own XML docs say
/// it throws <see cref="System.Security.Cryptography.CryptographicException"/>
/// or <see cref="System.FormatException"/> on malformed input — the sibling
/// <see cref="IIdEncryptionService.TryDecrypt"/> exists specifically to avoid
/// that. DomainExceptionHandler only recognizes InvalidOperationException,
/// UnauthorizedAccessException, KeyNotFoundException, and ArgumentException
/// (Core.Application/Behaviors/DomainExceptionHandler.cs, IsDomainException) — neither
/// CryptographicException nor FormatException is in that list, so both
/// propagate to GlobalExceptionMiddleware's default arm, which returns a
/// sanitized but uncontrolled 500.
///
/// These tests use the REAL <see cref="IdEncryptionService"/> (not a
/// substitute) so the exception is genuinely thrown, not merely asserted
/// against a mocked return value — the existing
/// GetCustomFieldByIdQueryHandlerTests.Handle_ShouldReturnNotFound_WhenIdIsInvalid
/// test mocks Decrypt() to RETURN Guid.Empty, which the real implementation
/// never does for malformed input; it throws instead, so that existing test
/// does not actually cover this defect.
/// </summary>
public sealed class CustomFieldsMalformedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    private const string MalformedId = "not-a-valid-encrypted-payload!!";

    [Fact]
    public void RealIdEncryptionService_Decrypt_ThrowsOnMalformedInput()
    {
        // Confirms the precondition this whole test class depends on: Decrypt()
        // really does throw for bad input (not return Guid.Empty), so a fix that
        // swaps it for TryDecrypt() is verifiably closing a real gap.
        var act = () => _realIdEncryption.Decrypt(MalformedId);
        act.Should().Throw<Exception>();
    }

    [Fact]
    public async Task GetCustomFieldByIdQueryHandler_ShouldReturnNotFound_NotThrow_WhenIdIsMalformed()
    {
        var repository = Substitute.For<ICustomFieldRepository>();
        var mapper = Substitute.For<IMapper>();
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");

        var fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
        var handler = new GetCustomFieldByIdQueryHandler(
            repository,
            fieldDefinitions,
            _realIdEncryption,
            mapper,
            localizer,
            Substitute.For<ICustomFieldScopePolicy>()
        );
        var query = new GetCustomFieldByIdQuery(MalformedId);

        // Act: must not throw. A throw here means the handler still calls the
        // throwing Decrypt() and this request would still surface as an
        // uncontrolled 500 in Host/API/Middleware/GlobalExceptionMiddleware.
        var act = async () => await handler.Handle(query, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(query, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateCustomFieldCommandHandler_ShouldReturnFailure_NotThrow_WhenIdIsMalformed()
    {
        var repository = Substitute.For<ICustomFieldRepository>();
        var fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
        var fieldVersions = Substitute.For<IFieldVersionRepository>();
        var fieldOptions = Substitute.For<IFieldOptionRepository>();
        var unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");
        // Never reached -- the malformed id short-circuits with NotFound before the
        // handler's registry-driven Options-ownership check runs.
        var registry = Substitute.For<IValueTypeHandlerRegistry>();

        var fieldGroups = Substitute.For<IFieldGroupRepository>();
        var handler = new UpdateCustomFieldCommandHandler(
            repository,
            fieldDefinitions,
            fieldVersions,
            fieldOptions,
            _realIdEncryption,
            unitOfWork,
            currentUser,
            localizer,
            registry,
            fieldGroups,
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IFieldRestrictionQuery>(),
            Substitute.For<IFieldVisibilityRuleLoader>(),
            Substitute.For<ICustomFieldScopePolicy>()
        );
        var command = new UpdateCustomFieldCommand(
            MalformedId,
            "Label",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteCustomFieldCommandHandler_ShouldReturnFailure_NotThrow_WhenIdIsMalformed()
    {
        var repository = Substitute.For<ICustomFieldRepository>();
        var fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
        var unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");

        var handler = new DeleteCustomFieldCommandHandler(
            repository,
            fieldDefinitions,
            _realIdEncryption,
            unitOfWork,
            currentUser,
            // Wave 6 row 6.3's usage probe. Left unconfigured deliberately: a malformed id
            // fails before the deletion gate is reached, so a substitute that would throw if
            // called is the honest stand-in -- it proves the id check runs first.
            Substitute.For<CustomFields.Application.Services.IFieldUsageProbe>(),
            localizer
        );
        var command = new DeleteCustomFieldCommand(MalformedId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
