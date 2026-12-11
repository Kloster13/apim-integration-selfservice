using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class AnswerOptionConfiguration : IEntityTypeConfiguration<AnswerOption>
{
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    public void Configure(EntityTypeBuilder<AnswerOption> builder)
    {
        builder.ToTable("answer_option");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Label).HasMaxLength(200);
        builder.Property(x => x.Value).HasMaxLength(200);

        builder.HasOne(x => x.Question)
            .WithMany(x => x.AnswerOptions)
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
