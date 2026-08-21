using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Hrms.Domain.Entities;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.HasKey(e => e.Id);

        // Wave 4 row 4.5: StaffMember became an AggregateRoot so it can raise EntityDeletedEvent.
        // DomainEvents is behaviour, not state -- without this Ignore, EF would try to map the
        // collection and fail the model build. Same line as UserConfiguration:46 and
        // AdminConfiguration:59, for the same reason.
        builder.Ignore(e => e.DomainEvents);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);


        builder.Property(e => e.FirstName)
    .IsRequired()
    .HasMaxLength(200);
        builder.Property(e => e.LastName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Email)
            .HasMaxLength(320);


        builder.Property(e => e.JobTitle)
            .HasMaxLength(200);


    }
}
