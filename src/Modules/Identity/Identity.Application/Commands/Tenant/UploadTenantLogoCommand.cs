using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Tenant;

public record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : ICommand<string>;
