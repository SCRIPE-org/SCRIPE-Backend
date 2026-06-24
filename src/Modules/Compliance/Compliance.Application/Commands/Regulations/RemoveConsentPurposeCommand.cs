using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Command to remove consent purpose.
/// </summary>
public sealed record RemoveConsentPurposeCommand(Guid PurposeId) : ICommand;
