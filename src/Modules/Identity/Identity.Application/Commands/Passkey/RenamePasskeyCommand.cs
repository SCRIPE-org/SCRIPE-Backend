using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Passkey;

/// <summary>Rename a passkey (update the friendly device name)</summary>
public sealed record RenamePasskeyCommand(Guid PasskeyId, string NewName)
    : ICommand,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
