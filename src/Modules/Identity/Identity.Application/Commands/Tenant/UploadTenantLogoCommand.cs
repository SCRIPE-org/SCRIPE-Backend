using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Tenant;

public record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : IRequest<Result<string>>;
