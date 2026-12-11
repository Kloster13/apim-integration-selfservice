using Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseRepositories.Configurations;

internal sealed class TransitionConfiguration : IEntityTypeConfiguration<Transition>
{
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    /// <summary>Maps the entity to its table, columns and relations.</summary>
    public void Configure(EntityTypeBuilder<Transition> builder)
    {
        builder.ToTable("transition");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.FromQuestion)
            .WithMany(x => x.OutgoingTransitions)
            .HasForeignKey(x => x.FromQuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ToQuestion)
            .WithMany(x => x.IncomingTransitions)
            .HasForeignKey(x => x.ToQuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.WhenOption)
            .WithMany(x => x.Transitions)
            .HasForeignKey(x => x.WhenOptionId)
            .OnDelete(DeleteBehavior.Restrict);

        // One transition per (question, option); a NULL option is the single default transition
        builder.HasIndex(x => new { x.FromQuestionId, x.WhenOptionId })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasDatabaseName("ux_transition_from_when");
    }
}
