using Core.Application.Messaging;

namespace Identity.Application.Commands.Tenant;

public record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : ICommand<string>;
