using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Enforces tenant presence at the application boundary and encrypts canonical Party IDs before
/// returning the narrow selection projection.
/// </summary>
public sealed class GetPartyContactLookupQueryHandler(
    IPartyContactLookupReader reader,
    ICurrentUser currentUser,
    IIdEncryptionService idEncryption,
    IRestrictedFieldsResolver restrictedFieldsResolver
) : IRequestHandler<GetPartyContactLookupQuery, Result<PagedResult<PartyContactLookupResponse>>>
{
    public async Task<Result<PagedResult<PartyContactLookupResponse>>> Handle(
        GetPartyContactLookupQuery request,
        CancellationToken ct
    )
    {
        if (request.Type is not (PartyType.Person or PartyType.Organization))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only Person and Organization identities can be selected."
            );
        }

        if (
            request.Page < 1
            || request.PageSize is < 1 or > PagedResult<PartyContactLookupResponse>.MaxPageSize
            || (long)(request.Page - 1) > int.MaxValue / request.PageSize
            || request.Search?.Length > EntityLookupRequest.MaxSearchLength
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Invalid lookup paging or search value."
            );
        }

        var tenantId = currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // Search and projection must use the same authorization boundary. Masking a returned
        // name after querying is insufficient: the result count and matching Party IDs would
        // still reveal whether a restricted name exists. Fail closed when a queried or returned
        // name field is restricted for either the Party root or its typed profile.
        var partyFields = await restrictedFieldsResolver.GetRestrictedFieldsAsync("parties", ct);
        var profileResource =
            request.Type == PartyType.Person ? "party-people" : "party-organizations";
        var profileFields = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            profileResource,
            ct
        );
        var restrictedNames =
            request.Type == PartyType.Person
                ? new[]
                {
                    "DisplayName",
                    "FullName",
                    "FirstName",
                    "LastName",
                    "GivenName",
                    "MiddleNames",
                    "FamilyName",
                }
                : new[] { "DisplayName", "LegalName" };
        if (
            restrictedNames.Any(partyFields.Contains) || restrictedNames.Any(profileFields.Contains)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Party name lookup is unavailable because a required identity field is restricted."
            );
        }

        var page = await reader.SearchAsync(
            tenantId.Value,
            request.Type,
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );
        var projected = page
            .Items.Select(item => new PartyContactLookupResponse(
                idEncryption.Encrypt(item.PartyId),
                item.Type.ToString(),
                item.DisplayName,
                item.FullName,
                item.LegalName
            ))
            .ToList();

        return new PagedResult<PartyContactLookupResponse>(
            projected,
            page.TotalCount,
            request.Page,
            request.PageSize,
            page.MayHaveMoreResults
        );
    }
}
