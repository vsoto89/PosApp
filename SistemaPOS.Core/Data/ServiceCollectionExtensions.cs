using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaPOS.Core.Data;

namespace SistemaPOS.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSistemaPosCore(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

        return services;
    }
}