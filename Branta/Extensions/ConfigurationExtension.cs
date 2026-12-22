using Branta;

namespace Microsoft.Extensions.DependencyInjection;

public static class BrantaServiceCollectionExtensions
{
    public static IServiceCollection ConfigureBrantaServices(this IServiceCollection services, BrantaApiOptions defaultOptions)
    {
        // A named client, so nothing here touches the HttpClients the rest of the app creates. BrantaClient enforces
        // BrantaApiOptions.Timeout itself with a cancellation token, so the client's own limit is switched off.
        services.AddHttpClient(BrantaClient.HttpClientName, client => client.Timeout = System.Threading.Timeout.InfiniteTimeSpan);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(defaultOptions));
        services.AddScoped<IBrantaService>(sp => new BrantaService(
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BrantaApiOptions>>().Value,
            sp.GetRequiredService<IHttpClientFactory>()));

        return services;
    }
}
