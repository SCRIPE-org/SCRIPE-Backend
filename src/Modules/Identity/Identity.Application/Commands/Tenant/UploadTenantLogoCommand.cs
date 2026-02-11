using Core.Application.Common;
using MediatR;

namespace Identity.Application.Commands.Tenant;

public record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : IRequest<Result<string>>;
