using SistemaPOS.Maui.Pages;
using Microsoft.Maui.Storage;

namespace SistemaPOS.Maui;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var loginPage = new LoginPage();
		NavigationPage.SetHasNavigationBar(loginPage, false);

		var window = new Window(new NavigationPage(loginPage));
		window.HandlerChanged += OnWindowHandlerChanged;

		return window;
	}

	private void OnWindowHandlerChanged(object? sender, EventArgs e)
	{
		if (sender is Window window)
		{
			AplicarMaximizadoSiCorresponde(window);
		}
	}

	internal static void AplicarMaximizadoSiCorresponde(Window? window)
	{
		if (window is null)
		{
			return;
		}

		bool abrirMaximizado = Preferences.Default.Get("pos_login_maximizado", false);
		if (!abrirMaximizado)
		{
			return;
		}

	#if WINDOWS
		var nativeWindow = window.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
		if (nativeWindow is null)
		{
			return;
		}

		var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow);
		var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
		var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);

		if (appWindow?.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
		{
			presenter.Maximize();
		}
	#endif
	}
}