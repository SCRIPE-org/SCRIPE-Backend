using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class AcademySeasonConfiguration : IEntityTypeConfiguration<AcademySeason>
{
    public void Configure(EntityTypeBuilder<AcademySeason> builder)
    {
        builder.ToTable("Seasons");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
        builder
            .Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken()
            .ValueGeneratedNever();
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StartDate,
            e.EndDate,
        });
    }
}
