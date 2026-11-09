using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles linking an external identity provider account to an Admin account.
/// </summary>
public sealed class LinkAdminExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityProviderRepository idpRepo,
    IIdentityUnitOfWork unitOfWork
) : IRequestHandler<LinkAdminExternalAccountCommand, Result<LinkedExternalLoginDto>>
{
    public async Task<Result<LinkedExternalLoginDto>> Handle(
        LinkAdminExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var idp = await idpRepo.GetByIdAsync(request.IdentityProviderId, ct);
        if (idp is null)
            return Error.Validation("Identity provider not found");

        if (!idp.EnabledForAdmins)
            return Error.Validation("This identity provider is not enabled for admin accounts");

        var existing = await externalLoginRepo.GetByProviderAsync(
            request.ProviderName,
            request.ProviderKey,
            ct
        );
        if (existing is not null)
        {
            if (existing.AdminId == request.AdminId)
            {
                if (
                    !string.IsNullOrWhiteSpace(request.IdempotencyKey)
                    && existing.IdentityProviderId == request.IdentityProviderId
                )
                {
                    return Result.Replay(
                        new LinkedExternalLoginDto(
                            existing.Id,
                            existing.ProviderName,
                            existing.Email
                        )
                    );
                }

                return Error.Conflict("This external identity is already linked to your account");
            }

            return Error.Conflict("This external identity is already linked to another account");
        }

        var externalLogin = new ExternalLogin
        {
            ProviderName = request.ProviderName,
            ProviderKey = request.ProviderKey,
            Email = request.Email,
            DisplayName = request.DisplayName,
            AdminId = request.AdminId,
            IdentityProviderId = request.IdentityProviderId,
            LinkedAt = DateTime.UtcNow,
        };

        await externalLoginRepo.AddAsync(externalLogin, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new LinkedExternalLoginDto(
                externalLogin.Id,
                externalLogin.ProviderName,
                externalLogin.Email
            )
        );
    }
}

/// <summary>
/// Handles unlinking an external identity provider account from an Admin account.
/// </summary>
public sealed class UnlinkAdminExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork
) : IRequestHandler<UnlinkAdminExternalAccountCommand, Result>
{
    public async Task<Result> Handle(
        UnlinkAdminExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.AdminId != request.AdminId)
            return Error.NotFound("External login not found or does not belong to you");

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handles linking an external identity provider account to a User account.
/// </summary>
public sealed class LinkUserExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityProviderRepository idpRepo,
    IIdentityUnitOfWork unitOfWork
) : IRequestHandler<LinkUserExternalAccountCommand, Result<LinkedExternalLoginDto>>
{
    public async Task<Result<LinkedExternalLoginDto>> Handle(
        LinkUserExternalAccountCommand request,
        CancellationToken ct
    )
    {
        var idp = await idpRepo.GetByIdAsync(request.IdentityProviderId, ct);
        if (idp is null)
            return Error.Validation("Identity provider not found");

        if (!idp.EnabledForUsers)
            return Error.Validation("This identity provider is not enabled for user accounts");

        var existing = await externalLoginRepo.GetByProviderAsync(
            request.ProviderName,
            request.ProviderKey,
            ct
        );
        if (existing is not null)
        {
            if (existing.UserId == request.UserId)
            {
                if (
                    !string.IsNullOrWhiteSpace(request.IdempotencyKey)
                    && existing.IdentityProviderId == request.IdentityProviderId
                )
                {
                    return Result.Replay(
                        new LinkedExternalLoginDto(
                            existing.Id,
                            existing.ProviderName,
                            existing.Email
                        )
                    );
                }

                return Error.Conflict("This external identity is already linked to your account");
            }

            return Error.Conflict("This external identity is already linked to another account");
        }

        var externalLogin = new ExternalLogin
        {
            ProviderName = request.ProviderName,
            ProviderKey = request.ProviderKey,
            Email = request.Email,
            DisplayName = request.DisplayName,
            UserId = request.UserId,
            IdentityProviderId = request.IdentityProviderId,
            LinkedAt = DateTime.UtcNow,
        };

        await externalLoginRepo.AddAsync(externalLogin, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new LinkedExternalLoginDto(
                externalLogin.Id,
                externalLogin.ProviderName,
                externalLogin.Email
            )
        );
    }
}

/// <summary>
/// Handles unlinking an external identity provider account from a User account.
/// </summary>
public sealed class UnlinkUserExternalAccountCommandHandler(
    IExternalLoginRepository externalLoginRepo,
    IIdentityUnitOfWork unitOfWork
) : IRequestHandler<UnlinkUserExternalAccountCommand, Result>
{
    public async Task<Result> Handle(UnlinkUserExternalAccountCommand request, CancellationToken ct)
    {
        var login = await externalLoginRepo.GetByIdAsync(request.ExternalLoginId, ct);
        if (login is null || login.UserId != request.UserId)
            return Error.NotFound("External login not found or does not belong to you");

        externalLoginRepo.Delete(login);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
