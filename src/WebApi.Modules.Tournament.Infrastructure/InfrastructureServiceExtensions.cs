using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Modules.Tournament.Infrastructure.Http;
using soft.square.net.WebApi.Modules.Tournament.Infrastructure.Data;

namespace soft.square.net.WebApi.Modules.Tournament.Infrastructure;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// The module's data access, in the module's own container: the tenant DbContext, and through it
    /// <c>IRepository&lt;T&gt;</c> / <c>IReadRepository&lt;T&gt;</c> for every aggregate root (Team, Tournament) and the
    /// domain event dispatcher. The connection comes from the tenant, so there is no connection string here.
    /// <para>Integration events: <c>IIntegrationEvents</c> (publish through the outbox), the after-commit sender, the
    /// outbox sweeper and the inbox the host delivers subscribed events to. All in the module's container, so they stop
    /// with the module.</para>
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddTenantDbContext<TournamentDbContext>();
        services.AddIntegrationEvents<TournamentDbContext>(o => o.Source = "tournament");
        // Match reports are Content posts, looked up anonymously through the gateway on the module's one HttpClient (no redirects, no cookies).
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        }) { Timeout = TimeSpan.FromSeconds(100), MaxResponseContentBufferSize = 1024 * 1024 });
        services.AddScoped<UseCases.Public.IReportSource, Http.HttpReportSource>();
        return services;
    }
}
