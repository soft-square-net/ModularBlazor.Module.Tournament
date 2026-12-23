using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Config;

public sealed class TournamentConfiguration : IEntityTypeConfiguration<Competition>
{
    public void Configure(EntityTypeBuilder<Competition> tournament)
    {
        tournament.ToTable("tournaments");
        tournament.Property(t => t.NameAr).HasMaxLength(Competition.NameMaxLength);
        tournament.Property(t => t.NameEn).HasMaxLength(Competition.NameMaxLength);
        tournament.Property(t => t.Sport).HasMaxLength(32);
        tournament.Property(t => t.ReportCategoryId).HasMaxLength(Competition.CategoryIdMaxLength);
        tournament.Property(t => t.CreatedBy).HasMaxLength(DataSchemaConstants.UserIdLength);
        tournament.Property(t => t.Version).IsConcurrencyToken();

        // The teams are reached only through the tournament, by the private list.
        tournament.HasMany(t => t.Teams).WithOne().HasForeignKey(t => t.TournamentId).OnDelete(DeleteBehavior.Cascade);
        tournament.Navigation(t => t.Teams).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class ParticipantConfiguration : IEntityTypeConfiguration<Participant>
{
    public void Configure(EntityTypeBuilder<Participant> entry)
    {
        entry.ToTable("participants");
        entry.HasKey(t => t.Id);
        entry.HasIndex(t => new { t.TournamentId, t.TeamId }).IsUnique();
        entry.HasMany(t => t.Squad).WithOne().HasForeignKey(m => m.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        entry.Navigation(t => t.Squad).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class SquadMemberConfiguration : IEntityTypeConfiguration<SquadMember>
{
    public void Configure(EntityTypeBuilder<SquadMember> member)
    {
        member.ToTable("squad_members");
        member.HasKey(m => m.Id);
        member.HasIndex(m => new { m.ParticipantId, m.PlayerId }).IsUnique();
    }
}
