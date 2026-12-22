using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Config;

public sealed class StageConfiguration : IEntityTypeConfiguration<Stage>
{
    public void Configure(EntityTypeBuilder<Stage> stage)
    {
        stage.ToTable("stages");
        stage.Property(s => s.Kind).HasMaxLength(32);
        stage.HasIndex(s => new { s.TournamentId, s.Order }).IsUnique();

        // A tournament's stages go with it; the matches go with their stage.
        stage.HasOne<Competition>().WithMany().HasForeignKey(s => s.TournamentId).OnDelete(DeleteBehavior.Cascade);
        stage.HasMany(s => s.Matches).WithOne().HasForeignKey(m => m.StageId).OnDelete(DeleteBehavior.Cascade);
        stage.Navigation(s => s.Matches).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class MatchConfiguration : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> match)
    {
        match.ToTable("matches");
        match.HasKey(m => m.Id);
        match.Property(m => m.Group).HasMaxLength(8);
        match.Property(m => m.HomeSource).HasMaxLength(32);
        match.Property(m => m.AwaySource).HasMaxLength(32);
        match.Property(m => m.ReportPublicId).HasMaxLength(Match.MaxReportIdLength);
        match.Property(m => m.KickoffAt);
        match.HasIndex(m => new { m.StageId, m.Number }).IsUnique();
        match.Property(m => m.Version).IsConcurrencyToken();
        match.HasIndex(m => m.TournamentId);
    }
}
