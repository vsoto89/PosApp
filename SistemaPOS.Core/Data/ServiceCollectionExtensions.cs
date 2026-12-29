using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Data;
using SistemaPOS.Core.Services;

namespace SistemaPOS.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSistemaPosCore(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));
            
        services.AddScoped<CajaService>();
        services.AddScoped<UsuarioService>();
        services.AddScoped<ProductoService>();
        services.AddScoped<VentaService>();
        services.AddScoped<FolioService>();
        services.AddScoped<CompraService>();
        services.AddScoped<ReporteService>();
        services.AddScoped<ConfiguracionService>();
        services.AddScoped<ClienteService>();
        services.AddScoped<CuentaPorCobrarService>();
        services.AddScoped<PedidoService>();

        services.AddHttpClient<JumboScraperService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        });

        services.AddHttpClient<BingImageSearchService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        
        return services;
    }
}