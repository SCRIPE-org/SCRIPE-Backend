using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Retention;

public record DeleteRetentionPolicyCommand(Guid TenantId, Guid PolicyId) : ICommand;
