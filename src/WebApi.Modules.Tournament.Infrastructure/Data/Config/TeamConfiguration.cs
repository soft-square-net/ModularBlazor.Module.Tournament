using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Config;

public sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> team)
    {
        team.ToTable("teams");
        team.Property(t => t.NameAr).HasMaxLength(Team.NameMaxLength);
        team.Property(t => t.NameEn).HasMaxLength(Team.NameMaxLength);
        team.Property(t => t.ShortName).HasMaxLength(Team.ShortNameMaxLength);
        team.Property(t => t.CreatedBy).HasMaxLength(DataSchemaConstants.UserIdLength);
        team.Property(t => t.Version).IsConcurrencyToken();
        team.HasIndex(t => t.NameAr);
    }
}

/// <summary>Column sizes shared by the mappings.</summary>
public static class DataSchemaConstants
{
    /// <summary>A user id (the token's <c>sub</c>).</summary>
    public const int UserIdLength = 128;
}
