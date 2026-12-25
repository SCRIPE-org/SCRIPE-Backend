using System.Text.Json;
using API.Controllers.Contacts;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Contacts;

public sealed class PartyChildIdBoundaryTests
{
    private readonly IIdEncryptionService _ids = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    public static IEnumerable<object[]> InvalidRoutes()
    {
        foreach (var resource in new[] { "role", "relationship", "merge" })
        foreach (var action in new[] { "read", "update", "delete" })
        foreach (
            var token in new[]
            {
                "malformed-token!",
                Guid.NewGuid().ToString(),
                "",
                new string('A', 2049),
            }
        )
            yield return new object[] { resource, action, token };
    }

    [Theory]
    [MemberData(nameof(InvalidRoutes))]
    public async Task Invalid_or_raw_route_id_returns_404_without_dispatch(
        string resource,
        string action,
        string token
    )
    {
        var sender = Substitute.For<ISender>();
        var result = await Invoke(
            resource,
            action,
            sender,
            token,
            _ids.Encrypt(Guid.NewGuid()),
            _ids.Encrypt(Guid.NewGuid())
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Empty(sender.ReceivedCalls());
    }

    [Theory]
    [InlineData("role")]
    [InlineData("relationship")]
    [InlineData("merge")]
    public async Task Read_dispatches_internal_id_and_preserves_encrypted_projection(
        string resource
    )
    {
        var sender = Sender();
        var id = Guid.NewGuid();
        var result = await Invoke(resource, "read", sender, _ids.Encrypt(id), "unused", "unused");

        var ok = Assert.IsType<OkObjectResult>(result);
        var wireId = JsonSerializer.SerializeToElement(ok.Value).GetProperty("Id").GetString();
        Assert.Equal("mapped-encrypted-id", wireId);
        var request = Assert.Single(sender.ReceivedCalls()).GetArguments()[0];
        var internalId = request switch
        {
            GetPartyRoleByIdQuery query => query.Id,
            GetPartyRelationshipByIdQuery query => query.Id,
            GetMergeCandidateByIdQuery query => query.Id,
            _ => throw new InvalidOperationException("Unexpected dispatch"),
        };
        Assert.Equal(id, internalId);
    }

    [Theory]
    [InlineData("role")]
    [InlineData("relationship")]
    [InlineData("merge")]
    public async Task Update_dispatches_internal_route_and_parent_ids(string resource)
    {
        var sender = Sender();
        var id = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var result = await Invoke(
            resource,
            "update",
            sender,
            _ids.Encrypt(id),
            _ids.Encrypt(first),
            _ids.Encrypt(second)
        );

        Assert.IsType<NoContentResult>(result);
        var request = Assert.Single(sender.ReceivedCalls()).GetArguments()[0];
        switch (request)
        {
            case UpdatePartyRoleCommand command:
                Assert.Equal(id, command.Id);
                Assert.Equal(first, command.ContactId);
                break;
            case UpdatePartyRelationshipCommand command:
                Assert.Equal(id, command.Id);
                Assert.Equal(first, command.SourceContactId);
                Assert.Equal(second, command.TargetContactId);
                break;
            case UpdateMergeCandidateCommand command:
                Assert.Equal(id, command.Id);
                Assert.Equal(first, command.PrimaryContactId);
                Assert.Equal(second, command.DuplicateContactId);
                break;
            default:
                throw new InvalidOperationException("Unexpected dispatch");
        }
    }

    [Theory]
    [InlineData("role")]
    [InlineData("relationship")]
    [InlineData("merge")]
    public async Task Delete_dispatches_internal_route_id(string resource)
    {
        var sender = Sender();
        var id = Guid.NewGuid();
        var result = await Invoke(resource, "delete", sender, _ids.Encrypt(id), "unused", "unused");

        Assert.IsType<NoContentResult>(result);
        var request = Assert.Single(sender.ReceivedCalls()).GetArguments()[0];
        var internalId = request switch
        {
            DeletePartyRoleCommand command => command.Id,
            DeletePartyRelationshipCommand command => command.Id,
            DeleteMergeCandidateCommand command => command.Id,
            _ => throw new InvalidOperationException("Unexpected dispatch"),
        };
        Assert.Equal(id, internalId);
    }

    [Theory]
    [InlineData("role")]
    [InlineData("relationship")]
    [InlineData("merge")]
    public async Task Create_encrypts_internal_result_once_in_body_and_location(string resource)
    {
        var sender = Sender();
        var result = await Invoke(
            resource,
            "create",
            sender,
            "unused",
            _ids.Encrypt(Guid.NewGuid()),
            _ids.Encrypt(Guid.NewGuid())
        );

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var wireId = JsonSerializer.SerializeToElement(created.Value).GetProperty("id").GetString();
        Assert.Equal(CreatedId, _ids.TryDecrypt(wireId!));
        Assert.Equal(wireId, created.RouteValues!["id"]);
        Assert.False(Guid.TryParse(wireId, out _));
        Assert.Single(sender.ReceivedCalls());
    }

    public static IEnumerable<object[]> InvalidParents()
    {
        foreach (var resource in new[] { "role", "relationship", "merge" })
        foreach (var action in new[] { "create", "update" })
        foreach (var field in resource == "role" ? new[] { 1 } : new[] { 1, 2 })
        foreach (var token in new[] { "malformed-token!", Guid.NewGuid().ToString() })
            yield return new object[] { resource, action, field, token };
    }

    [Theory]
    [MemberData(nameof(InvalidParents))]
    public async Task Invalid_or_raw_parent_id_returns_404_without_dispatch(
        string resource,
        string action,
        int field,
        string token
    )
    {
        var sender = Substitute.For<ISender>();
        var first = field == 1 ? token : _ids.Encrypt(Guid.NewGuid());
        var second = field == 2 ? token : _ids.Encrypt(Guid.NewGuid());
        var result = await Invoke(
            resource,
            action,
            sender,
            _ids.Encrypt(Guid.NewGuid()),
            first,
            second
        );

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Empty(sender.ReceivedCalls());
    }

    private static readonly Guid CreatedId = Guid.Parse("e00f3a94-4355-4052-a5c9-40c461c70781");

    private static ISender Sender()
    {
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<CreatePartyRoleCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatedId));
        sender
            .Send(Arg.Any<CreatePartyRelationshipCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatedId));
        sender
            .Send(Arg.Any<CreateMergeCandidateCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(CreatedId));
        sender
            .Send(Arg.Any<UpdatePartyRoleCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<UpdatePartyRelationshipCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<UpdateMergeCandidateCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<DeletePartyRoleCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<DeletePartyRelationshipCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<DeleteMergeCandidateCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        sender
            .Send(Arg.Any<GetPartyRoleByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PartyRoleResponse(
                        "mapped-encrypted-id",
                        "parent-token",
                        "Payer",
                        DateTime.UtcNow,
                        null,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        sender
            .Send(Arg.Any<GetPartyRelationshipByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PartyRelationshipResponse(
                        "mapped-encrypted-id",
                        "source-token",
                        "target-token",
                        "Guardian",
                        DateTime.UtcNow,
                        null,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        sender
            .Send(Arg.Any<GetMergeCandidateByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new MergeCandidateResponse(
                        "mapped-encrypted-id",
                        "primary-token",
                        "duplicate-token",
                        "Pending",
                        50m,
                        null,
                        DateTime.UtcNow,
                        null
                    )
                )
            );
        sender.ClearReceivedCalls();
        return sender;
    }

    private Task<IActionResult> Invoke(
        string resource,
        string action,
        ISender sender,
        string id,
        string first,
        string second
    ) =>
        (resource, action) switch
        {
            ("role", "read") => new ContactRolesController(sender, _ids).GetById(id),
            ("role", "create") => new ContactRolesController(sender, _ids).Create(
                new CreatePartyRoleRequest
                {
                    ContactId = first,
                    RoleType = PartyRoleType.Payer,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("role", "update") => new ContactRolesController(sender, _ids).Update(
                id,
                new UpdatePartyRoleRequest
                {
                    ContactId = first,
                    RoleType = PartyRoleType.Payer,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("role", "delete") => new ContactRolesController(sender, _ids).Delete(id),
            ("relationship", "read") => new ContactRelationshipsController(sender, _ids).GetById(
                id
            ),
            ("relationship", "create") => new ContactRelationshipsController(sender, _ids).Create(
                new CreatePartyRelationshipRequest
                {
                    SourceContactId = first,
                    TargetContactId = second,
                    RelationshipType = PartyRelationshipType.Guardian,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("relationship", "update") => new ContactRelationshipsController(sender, _ids).Update(
                id,
                new UpdatePartyRelationshipRequest
                {
                    SourceContactId = first,
                    TargetContactId = second,
                    RelationshipType = PartyRelationshipType.Guardian,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("relationship", "delete") => new ContactRelationshipsController(sender, _ids).Delete(
                id
            ),
            ("merge", "read") => new MergeCandidatesController(sender, _ids).GetById(id),
            ("merge", "create") => new MergeCandidatesController(sender, _ids).Create(
                new CreateMergeCandidateRequest
                {
                    PrimaryContactId = first,
                    DuplicateContactId = second,
                    Status = MergeCandidateStatus.Pending,
                    MatchScore = 50m,
                }
            ),
            ("merge", "update") => new MergeCandidatesController(sender, _ids).Update(
                id,
                new UpdateMergeCandidateRequest
                {
                    PrimaryContactId = first,
                    DuplicateContactId = second,
                    Status = MergeCandidateStatus.Pending,
                    MatchScore = 50m,
                }
            ),
            ("merge", "delete") => new MergeCandidatesController(sender, _ids).Delete(id),
            _ => throw new ArgumentException("Unknown resource/action"),
        };
}
