using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RequestedBy).HasMaxLength(200);
        builder.Property(x => x.PartnerName).HasMaxLength(200);

        builder.Property(x => x.Status).IsConcurrencyToken();

        builder.HasOne(x => x.IntegrationType)
            .WithMany(x => x.Orders)
            .HasForeignKey(x => x.IntegrationTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
