using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SistemaPOS.Core;

namespace SistemaPOS.Maui;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
				fonts.AddFont("tabler-icons.ttf", "TablerIcons");
			});

		var config = new ConfigurationBuilder()
			.SetBasePath(AppContext.BaseDirectory)
			.AddJsonFile("appsettings.Local.json", optional: false, reloadOnChange: false)
			.Build();

		var connectionString = config.GetConnectionString("DefaultConnection")
			?? throw new InvalidOperationException("No se encontró 'DefaultConnection' en appsettings.Local.json.");

		builder.Services.AddSistemaPosCore(connectionString);

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}