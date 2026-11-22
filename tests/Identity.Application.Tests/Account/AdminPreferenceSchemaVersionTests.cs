using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Verifies schema version 5 defaults on <see cref="AdminPreference"/> and
/// <see cref="GetAccountPreferencesQueryHandler"/>.
/// </summary>
public sealed class AdminPreferenceSchemaVersionTests
{
    [Fact]
    public async Task Defaults_UseSchemaVersion5_OnEntityAndReadQuery()
    {
        var preference = new AdminPreference();
        preference.SchemaVersion.Should().Be(5);

        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();
        sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);
        var localizer = Substitute.For<ILocalizer>();

        var handler = new GetAccountPreferencesQueryHandler(currentUser, sovereignRepo, localizer);
        var result = await handler.Handle(new GetAccountPreferencesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.SchemaVersion.Should().Be(5);
    }
}
