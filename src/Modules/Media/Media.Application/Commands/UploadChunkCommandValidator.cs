using FluentValidation;

namespace Media.Application.Commands;

/// <summary>
/// Validator for UploadChunkCommand.
/// </summary>
public sealed class UploadChunkCommandValidator : AbstractValidator<UploadChunkCommand>
{
    public UploadChunkCommandValidator()
    {
            RuleFor(v => v.SessionId).NotEmpty();
            RuleFor(v => v.ChunkData).NotNull();
    }
}
