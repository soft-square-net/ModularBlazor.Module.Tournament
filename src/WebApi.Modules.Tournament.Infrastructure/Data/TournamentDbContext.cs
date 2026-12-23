using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Tournament.Core.PlayerAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.TeamAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.CompetitionAggregate;
using soft.square.net.WebApi.Modules.Tournament.Core.StageAggregate;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "tournament" in each tenant's database (table prefix on engines without schemas).
/// The platform's <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the
/// tenant on save and dispatches domain events. The entity mappings are the <c>IEntityTypeConfiguration</c> classes in
/// <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// <para><see cref="UsesIntegrationEvents"/> maps the platform's integration outbox and inbox (tables
/// <c>integration_outbox</c> and <c>integration_inbox</c> in this schema; migration <c>IntegrationEvents</c>). A module
/// that neither publishes nor subscribes removes the override, that migration and <c>AddIntegrationEvents</c>.</para>
/// </summary>
public sealed class TournamentDbContext(DbContextOptions<TournamentDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "tournament";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Competition> Tournaments => Set<Competition>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<SquadMember> SquadMembers => Set<SquadMember>();
    public DbSet<Stage> Stages => Set<Stage>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<MatchEvent> MatchEvents => Set<MatchEvent>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
