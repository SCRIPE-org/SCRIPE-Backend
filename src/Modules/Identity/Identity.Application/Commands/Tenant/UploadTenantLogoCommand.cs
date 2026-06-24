using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Command to upload tenant logo.
/// </summary>
public sealed record UploadTenantLogoCommand(
    string TenantId,
    Stream FileStream,
    string FileName,
    long FileSize
) : ICommand<string>;
