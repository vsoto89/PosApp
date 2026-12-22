using System.Text.RegularExpressions;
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
				fonts.AddFont("MaterialIcons-Regular.ttf", "MaterialIcons");
			});

		var configBuilder = new ConfigurationBuilder();
		string rutaLocal = Path.Combine(AppContext.BaseDirectory, "appsettings.Local.json");
		MemoryStream? assetStream = null;

		if (File.Exists(rutaLocal))
		{
			configBuilder.AddJsonFile(rutaLocal, optional: false, reloadOnChange: false);
		}
		else
		{
			using var stream = FileSystem.OpenAppPackageFileAsync("appsettings.Local.json").GetAwaiter().GetResult();
			assetStream = new MemoryStream();
			stream.CopyTo(assetStream);
			assetStream.Position = 0;
			configBuilder.AddJsonStream(assetStream);
		}

		IConfigurationRoot config;
		try
		{
			config = configBuilder.Build();
		}
		finally
		{
			assetStream?.Dispose();
		}

		var connectionString = config.GetConnectionString("DefaultConnection")
			?? throw new InvalidOperationException("No se encontró 'DefaultConnection' en appsettings.Local.json.");

#if ANDROID
		if (DeviceInfo.Current.DeviceType == DeviceType.Virtual)
		{
			connectionString = Regex.Replace(
				connectionString,
				@"(?i)\b(Server|Host|Data Source)\s*=\s*(localhost|127\.0\.0\.1)\b",
				"$1=10.0.2.2");
		}
#endif

		builder.Services.AddSistemaPosCore(connectionString);

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}