using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Academy.Infrastructure.Persistence;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    [DbContext(typeof(AcademyDbContext))]
    [Migration("20261110140000_Sprint7_TrainingGroup_WeeklySchedule")]
    partial class Sprint7_TrainingGroup_WeeklySchedule
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasDefaultSchema("academy")
                .HasAnnotation("ProductVersion", "10.0.0");
#pragma warning restore 612, 618
        }
    }
}
