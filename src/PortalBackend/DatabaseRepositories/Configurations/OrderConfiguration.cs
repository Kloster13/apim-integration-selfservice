using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RequestedBy).HasMaxLength(200);
        builder.Property(x => x.PartnerName).HasMaxLength(200);

        // The step-update consumer and the timeout watchdog both change the status. A save only goes through if the
        // status is still the one that was read, so neither overwrites the other.
        builder.Property(x => x.Status).IsConcurrencyToken();

        builder.HasOne(x => x.IntegrationType)
            .WithMany(x => x.Orders)
            .HasForeignKey(x => x.IntegrationTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
