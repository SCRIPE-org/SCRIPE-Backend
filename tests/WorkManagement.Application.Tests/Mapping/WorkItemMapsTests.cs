using WorkManagement.Application.DTOs;
using WorkManagement.Application.Mapping;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.Tests.Mapping;

public class WorkItemMapsTests
{
    [Fact]
    public void WorkItemMaps_ToDto_MapsModelToDto_ViaCompileTimeGeneratedMapper()
    {
        var model = new WorkItemModel
        {
            Id = Guid.NewGuid().ToString("D"),
            Title = "Implement AstraFlow compile-time mapping",
            Description = "Zero-reflection Roslyn source generation",
            Status = "InProgress",
            Priority = "High",
            OwnerEntityTypeKey = "crm.lead",
            OwnerEntityId = Guid.NewGuid().ToString("D"),
            AssignedToId = Guid.NewGuid().ToString("D"),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow.ToString("O"),
        };

        var dto = model.ToDto();

        dto.Should().NotBeNull();
        dto.Id.Should().Be(model.Id);
        dto.Title.Should().Be(model.Title);
        dto.Description.Should().Be(model.Description);
        dto.Status.Should().Be("InProgress");
        dto.Priority.Should().Be("High");
        dto.OwnerEntityTypeKey.Should().Be("crm.lead");
        dto.OwnerEntityId.Should().Be(model.OwnerEntityId);
        dto.AssignedToId.Should().Be(model.AssignedToId);
        dto.IsActive.Should().BeTrue();
        dto.CreatedAtUtc.Should().Be(model.CreatedAtUtc);
    }

    [Fact]
    public void WorkItemMaps_ToWorkItemDto_MapsEntityToDto_ViaToModelChain()
    {
        var entity = new WorkItem
        {
            Id = Guid.NewGuid(),
            Title = "Facility Inspection Task",
            Description = "Audit court lighting and nets",
            Status = WorkItemStatus.Todo,
            Priority = WorkItemPriority.Critical,
            OwnerEntityTypeKey = "venue.court",
            OwnerEntityId = Guid.NewGuid(),
            AssignedToId = Guid.NewGuid(),
            IsActive = true,
        };

        var dto = entity.ToWorkItemDto();

        dto.Should().NotBeNull();
        dto.Id.Should().Be(entity.Id.ToString("D"));
        dto.Title.Should().Be(entity.Title);
        dto.Description.Should().Be(entity.Description);
        dto.Status.Should().Be(WorkItemStatus.Todo.ToString());
        dto.Priority.Should().Be(WorkItemPriority.Critical.ToString());
        dto.OwnerEntityTypeKey.Should().Be("venue.court");
        dto.OwnerEntityId.Should().Be(entity.OwnerEntityId!.Value.ToString("D"));
        dto.AssignedToId.Should().Be(entity.AssignedToId!.Value.ToString("D"));
        dto.IsActive.Should().BeTrue();
    }
}
