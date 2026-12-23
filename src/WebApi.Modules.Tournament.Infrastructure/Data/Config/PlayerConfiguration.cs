using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data.Config;

public sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> player)
    {
        player.ToTable("players");
        player.Property(p => p.NameAr).HasMaxLength(Player.NameMaxLength);
        player.Property(p => p.NameEn).HasMaxLength(Player.NameMaxLength);
        player.Property(p => p.Position).HasMaxLength(16);
        player.Property(p => p.CreatedBy).HasMaxLength(DataSchemaConstants.UserIdLength);
        player.Property(p => p.Version).IsConcurrencyToken();
        player.HasIndex(p => p.TeamId);
    }
}
