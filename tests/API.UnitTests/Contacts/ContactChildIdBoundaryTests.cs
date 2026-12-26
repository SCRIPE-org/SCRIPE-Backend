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

public sealed class ContactChildIdBoundaryTests
{
    private readonly IIdEncryptionService _ids = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    [Theory]
    [InlineData("role")]
    [InlineData("relationship")]
    [InlineData("merge")]
    public async Task Read_dispatches_internal_id_and_preserves_encrypted_projection(
        string resource
    )
    {
        var innerCalls = new List<object>();
        var sender = CreateForwardingSender(innerCalls);
        var id = Guid.NewGuid();
        var result = await Invoke(resource, "read", sender, id, "unused", "unused");

        var ok = Assert.IsType<OkObjectResult>(result);
        var wireId = JsonSerializer.SerializeToElement(ok.Value).GetProperty("Id").GetString();
        Assert.Equal("mapped-encrypted-id", wireId);
        var request = Assert.Single(innerCalls);
        var internalId = request switch
        {
            GetContactRoleByIdQuery query => query.Id,
            GetContactRelationshipByIdQuery query => query.Id,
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
        var innerCalls = new List<object>();
        var sender = CreateForwardingSender(innerCalls);
        var id = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var result = await Invoke(
            resource,
            "update",
            sender,
            id,
            _ids.Encrypt(first),
            _ids.Encrypt(second)
        );

        Assert.IsType<NoContentResult>(result);
        var request = Assert.Single(innerCalls);
        switch (request)
        {
            case UpdateContactRoleCommand command:
                Assert.Equal(id, command.Id);
                Assert.Equal(first, command.ContactId);
                break;
            case UpdateContactRelationshipCommand command:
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
        var innerCalls = new List<object>();
        var sender = CreateForwardingSender(innerCalls);
        var id = Guid.NewGuid();
        var result = await Invoke(resource, "delete", sender, id, "unused", "unused");

        Assert.IsType<NoContentResult>(result);
        var request = Assert.Single(innerCalls);
        var internalId = request switch
        {
            DeleteContactRoleCommand command => command.Id,
            DeleteContactRelationshipCommand command => command.Id,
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
        var innerCalls = new List<object>();
        var sender = CreateForwardingSender(innerCalls);
        var result = await Invoke(
            resource,
            "create",
            sender,
            Guid.Empty,
            _ids.Encrypt(Guid.NewGuid()),
            _ids.Encrypt(Guid.NewGuid())
        );

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var wireId = JsonSerializer.SerializeToElement(created.Value).GetProperty("id").GetString();
        Assert.Equal(CreatedId, _ids.TryDecrypt(wireId!));
        Assert.Equal(wireId, created.RouteValues!["id"]);
        Assert.False(Guid.TryParse(wireId, out _));
        Assert.Single(innerCalls);
    }

    public static IEnumerable<object[]> InvalidParents()
    {
        foreach (var resource in new[] { "role", "relationship", "merge" })
        foreach (var action in new[] { "create", "update" })
        foreach (var field in resource == "role" ? new[] { 1 } : new[] { 1, 2 })
        foreach (
            var token in new[]
            {
                "malformed-token!",
                Guid.NewGuid().ToString(),
                "",
                new string('A', 129),
            }
        )
            yield return new object[] { resource, action, field, token };
    }

    [Theory]
    [MemberData(nameof(InvalidParents))]
    public async Task Invalid_or_raw_parent_id_returns_404_without_inner_dispatch(
        string resource,
        string action,
        int field,
        string token
    )
    {
        var innerCalls = new List<object>();
        var sender = CreateForwardingSender(innerCalls);
        var first = field == 1 ? token : _ids.Encrypt(Guid.NewGuid());
        var second = field == 2 ? token : _ids.Encrypt(Guid.NewGuid());
        var result = await Invoke(resource, action, sender, Guid.NewGuid(), first, second);

        Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.Empty(innerCalls);
    }

    private static readonly Guid CreatedId = Guid.Parse("e00f3a94-4355-4052-a5c9-40c461c70781");

    private ISender CreateForwardingSender(List<object> innerCalls)
    {
        var sender = Substitute.For<ISender>();
        sender
            .Send(Arg.Any<ContactRoleCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new ContactRoleCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<ContactRoleCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<ContactRoleUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new ContactRoleUpdateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<ContactRoleUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<ContactRelationshipCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new ContactRelationshipCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<ContactRelationshipCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<ContactRelationshipUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new ContactRelationshipUpdateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<ContactRelationshipUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<MergeCandidateCreateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new MergeCandidateCreateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<MergeCandidateCreateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );
        sender
            .Send(Arg.Any<MergeCandidateUpdateWireCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                new MergeCandidateUpdateWireCommandHandler(sender, _ids).Handle(
                    ci.Arg<MergeCandidateUpdateWireCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );

        sender
            .Send(Arg.Any<CreateContactRoleCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreateContactRoleCommand>());
                return Result.Success(CreatedId);
            });
        sender
            .Send(Arg.Any<CreateContactRelationshipCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreateContactRelationshipCommand>());
                return Result.Success(CreatedId);
            });
        sender
            .Send(Arg.Any<CreateMergeCandidateCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<CreateMergeCandidateCommand>());
                return Result.Success(CreatedId);
            });
        sender
            .Send(Arg.Any<UpdateContactRoleCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<UpdateContactRoleCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<UpdateContactRelationshipCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<UpdateContactRelationshipCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<UpdateMergeCandidateCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<UpdateMergeCandidateCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<DeleteContactRoleCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<DeleteContactRoleCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<DeleteContactRelationshipCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<DeleteContactRelationshipCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<DeleteMergeCandidateCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<DeleteMergeCandidateCommand>());
                return Result.Success();
            });
        sender
            .Send(Arg.Any<GetContactRoleByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetContactRoleByIdQuery>());
                return Result.Success(
                    new ContactRoleResponse(
                        "mapped-encrypted-id",
                        "parent-token",
                        "Payer",
                        DateTime.UtcNow,
                        null,
                        DateTime.UtcNow,
                        null
                    )
                );
            });
        sender
            .Send(Arg.Any<GetContactRelationshipByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetContactRelationshipByIdQuery>());
                return Result.Success(
                    new ContactRelationshipResponse(
                        "mapped-encrypted-id",
                        "source-token",
                        "target-token",
                        "Guardian",
                        DateTime.UtcNow,
                        null,
                        DateTime.UtcNow,
                        null
                    )
                );
            });
        sender
            .Send(Arg.Any<GetMergeCandidateByIdQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                innerCalls.Add(ci.Arg<GetMergeCandidateByIdQuery>());
                return Result.Success(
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
                );
            });
        return sender;
    }

    private Task<IActionResult> Invoke(
        string resource,
        string action,
        ISender sender,
        Guid id,
        string first,
        string second
    ) =>
        (resource, action) switch
        {
            ("role", "read") => new ContactRolesController(sender).GetById(id),
            ("role", "create") => new ContactRolesController(sender).Create(
                new CreateContactRoleRequest
                {
                    ContactId = first,
                    RoleType = ContactRoleType.Payer,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("role", "update") => new ContactRolesController(sender).Update(
                id,
                new UpdateContactRoleRequest
                {
                    ContactId = first,
                    RoleType = ContactRoleType.Payer,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("role", "delete") => new ContactRolesController(sender).Delete(id),
            ("relationship", "read") => new ContactRelationshipsController(sender).GetById(id),
            ("relationship", "create") => new ContactRelationshipsController(sender).Create(
                new CreateContactRelationshipRequest
                {
                    SourceContactId = first,
                    TargetContactId = second,
                    RelationshipType = ContactRelationshipType.Guardian,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("relationship", "update") => new ContactRelationshipsController(sender).Update(
                id,
                new UpdateContactRelationshipRequest
                {
                    SourceContactId = first,
                    TargetContactId = second,
                    RelationshipType = ContactRelationshipType.Guardian,
                    ValidFrom = DateTime.UtcNow,
                }
            ),
            ("relationship", "delete") => new ContactRelationshipsController(sender).Delete(id),
            ("merge", "read") => new MergeCandidatesController(sender).GetById(id),
            ("merge", "create") => new MergeCandidatesController(sender).Create(
                new CreateMergeCandidateRequest
                {
                    PrimaryContactId = first,
                    DuplicateContactId = second,
                    Status = MergeCandidateStatus.Pending,
                    MatchScore = 50m,
                }
            ),
            ("merge", "update") => new MergeCandidatesController(sender).Update(
                id,
                new UpdateMergeCandidateRequest
                {
                    PrimaryContactId = first,
                    DuplicateContactId = second,
                    Status = MergeCandidateStatus.Pending,
                    MatchScore = 50m,
                }
            ),
            ("merge", "delete") => new MergeCandidatesController(sender).Delete(id),
            _ => throw new ArgumentException("Unknown resource/action"),
        };
}
