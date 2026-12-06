using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Reservr.Domain;

namespace Reservr.Api.Infrastructure;

internal sealed class LaneConfiguration : IEntityTypeConfiguration<Lane>
{
    /// <summary>The unique index that keeps lane numbers unique, also under concurrent requests.</summary>
    public const string NumberUniqueIndexName = "ux_lanes_number";

    public void Configure(EntityTypeBuilder<Lane> builder)
    {
        builder.ToTable("lanes", t => t.HasCheckConstraint(
            "ck_lanes_number_range", $"number BETWEEN {Lane.MinNumber} AND {Lane.MaxNumber}"));
        builder.Ignore(l => l.DomainEvents);
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(l => l.Number).HasColumnName("number");
        builder.HasIndex(l => l.Number).IsUnique().HasDatabaseName(NumberUniqueIndexName);
    }
}
