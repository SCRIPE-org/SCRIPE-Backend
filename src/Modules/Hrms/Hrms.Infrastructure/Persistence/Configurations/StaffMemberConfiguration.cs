using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.HasKey(e => e.Id);

        // StaffMember is an AggregateRoot to raise EntityDeletedEvent on deletion.
        // DomainEvents is behaviour, not state -- without this Ignore, EF would try to map the
        // collection and fail the model build. Same line as CustomerAccountConfiguration:46 and
        // AdminConfiguration:59.
        builder.Ignore(e => e.DomainEvents);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        // Unique EmployeeCode per tenant (AC-03 / AC-05)
        builder.HasIndex(e => new { e.TenantId, e.EmployeeCode }).IsUnique();
        builder.HasIndex(e => e.HomeBranchId);
        builder.HasIndex(e => e.PrimaryDepartmentId);
        builder.HasIndex(e => e.DirectManagerId);

        builder.Property(e => e.FullName).HasMaxLength(300);

        builder.Property(e => e.FirstName).IsRequired().HasMaxLength(200);

        builder.Property(e => e.LastName).IsRequired().HasMaxLength(200);

        builder.Property(e => e.Email).HasMaxLength(320);

        builder.Property(e => e.Phone).HasMaxLength(50);

        builder.Property(e => e.JobTitle).HasMaxLength(200);

        builder.Property(e => e.EmployeeCode).IsRequired().HasMaxLength(50);

        var guidListComparer = new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<
            List<Guid>
        >(
            (c1, c2) => (c1 ?? new List<Guid>()).SequenceEqual(c2 ?? new List<Guid>()),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList()
        );

        builder
            .Property(e => e.AdditionalDepartmentIds)
            .HasConversion(
                v => v == null || v.Count == 0 ? "[]" : string.Join(";", v),
                v =>
                    string.IsNullOrWhiteSpace(v) || v == "[]"
                        ? new List<Guid>()
                        : v.Split(';', StringSplitOptions.RemoveEmptyEntries)
                            .Select(Guid.Parse)
                            .ToList(),
                guidListComparer
            );

        builder.Property(e => e.TerminationReason).HasMaxLength(100);

        builder.Property(e => e.TerminationNotes).HasMaxLength(1000);

        builder.Property(e => e.ProbationOutcome).HasMaxLength(50);

        builder.Property(e => e.ProbationNotes).HasMaxLength(1000);

        builder.Property(e => e.TradeSpecialty).HasMaxLength(120);
        builder.Property(e => e.SubcontractorName).HasMaxLength(150);
        builder.Property(e => e.SubcontractReference).HasMaxLength(80);
        builder.Property(e => e.IsSubjectToSocialInsurance).HasDefaultValue(true);

        builder.Ignore(e => e.Status);
        builder.Ignore(e => e.DisplayName);
    }
}
