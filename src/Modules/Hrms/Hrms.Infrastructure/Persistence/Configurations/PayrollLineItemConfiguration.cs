using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class PayrollLineItemConfiguration : IEntityTypeConfiguration<PayrollLineItem>
{
    public void Configure(EntityTypeBuilder<PayrollLineItem> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.PayrollEmployeeResultId);
        builder.HasIndex(e => new { e.TenantId, e.PayrollEmployeeResultId, e.LineType });

        builder.Property(e => e.LineType)
            .IsRequired();

        builder.Property(e => e.Description)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Amount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(e => e.CalculationDetails)
            .HasMaxLength(500);

        builder.HasOne(e => e.PayrollEmployeeResult)
            .WithMany(r => r.LineItems)
            .HasForeignKey(e => e.PayrollEmployeeResultId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

