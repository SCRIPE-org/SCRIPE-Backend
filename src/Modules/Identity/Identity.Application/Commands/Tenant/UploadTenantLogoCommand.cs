using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Tenant;

public sealed record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : ICommand<string>;
