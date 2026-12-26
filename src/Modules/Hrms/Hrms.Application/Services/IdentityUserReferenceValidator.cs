using Core.Application.Abstractions;

namespace Hrms.Application.Services;

internal static class IdentityUserReferenceValidator
{
    public static async Task<bool> ExistsInExactlyOneFamilyAsync(
        IUserReader userReader,
        ICustomerAccountReader customerAccountReader,
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct
    )
    {
        var userResult = await userReader.GetByIdAsync(tenantId, identityUserId, ct);
        var customerResult = await customerAccountReader.GetByIdAsync(tenantId, identityUserId, ct);

        var isUser =
            userResult.IsSuccess
            && userResult.Value.UserId == identityUserId
            && userResult.Value.TenantId == tenantId;
        var isCustomer =
            customerResult.IsSuccess
            && customerResult.Value.CustomerAccountId == identityUserId
            && customerResult.Value.TenantId == tenantId;
        if (userResult.IsSuccess)
        {
            if (!isUser || isCustomer)
            {
                return false;
            }

            var operationalIds = await userReader.GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                [identityUserId],
                ct
            );
            return operationalIds.Contains(identityUserId);
        }

        return isCustomer;
    }
}
