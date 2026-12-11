using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class OrderStepConfiguration : IEntityTypeConfiguration<OrderStep>
{
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    public void Configure(EntityTypeBuilder<OrderStep> builder)
    {
        builder.ToTable("order_step");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ServiceName).HasMaxLength(100);
        builder.Property(x => x.Result).HasColumnType("jsonb");
        builder.Property(x => x.ErrorCode).HasMaxLength(100);
        builder.Property(x => x.UserMessage).HasColumnType("text");

        builder.Property(x => x.Status).IsConcurrencyToken();

        builder.HasOne(x => x.Order)
            .WithMany(x => x.Steps)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
