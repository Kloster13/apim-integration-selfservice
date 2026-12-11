using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("question");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Text).HasColumnType("text");

        builder.HasOne(x => x.IntegrationType)
            .WithMany(x => x.Questions)
            .HasForeignKey(x => x.IntegrationTypeId)
            .OnDelete(DeleteBehavior.Cascade);

        // One start question per integration type
        builder.HasIndex(x => x.IntegrationTypeId)
            .IsUnique()
            .HasFilter("is_start")
            .HasDatabaseName("ux_question_one_start_per_type");
    }
}
