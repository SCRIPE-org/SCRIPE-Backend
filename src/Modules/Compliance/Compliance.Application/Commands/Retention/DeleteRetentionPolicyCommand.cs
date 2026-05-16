using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

public record DeleteRetentionPolicyCommand(Guid TenantId, Guid PolicyId) : IRequest<Result>;
