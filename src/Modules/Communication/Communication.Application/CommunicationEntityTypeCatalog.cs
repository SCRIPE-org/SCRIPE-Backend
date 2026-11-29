using Core.Application.Abstractions;

namespace Communication.Application;

/// <summary>
/// Registers Communication's one entity type. MessageTemplate's C# type lives in
/// Core.Domain.Entities (Communication.Infrastructure owns its repository
/// implementation, DbContext, and DbSet), but its controller and business rules are
/// owned by Communication (MessageTemplatesController carries
/// [BelongsToModule("Communication")]), so the catalog is registered here -- the
/// same cross-module, controller-owner-not-namespace-owner catalog pattern
/// CoreEntityTypeCatalog.cs uses for PartyKernel/Hrms/OrganizationCore.
/// </summary>
public sealed class CommunicationEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "communication.message-template",
            "Communication",
            "Message Template",
            "قالب الرسالة",
            "message-templates"
        );
    }
}
