using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class OrderAnswerConfiguration : IEntityTypeConfiguration<OrderAnswer>
{
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    public void Configure(EntityTypeBuilder<OrderAnswer> builder)
    {
        builder.ToTable("order_answer");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QuestionText).HasColumnType("text");
        builder.Property(x => x.Value).HasColumnType("text");
        builder.Property(x => x.Environment).HasMaxLength(10);

        builder.HasOne(x => x.Order)
            .WithMany(x => x.Answers)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // QuestionId has no foreign key.
    }
}
