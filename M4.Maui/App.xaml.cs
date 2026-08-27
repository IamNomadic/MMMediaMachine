using Microsoft.Extensions.DependencyInjection;
using System.IO;

namespace M4Maui;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();

		// Log crashes to a file so they can be diagnosed after the fact, since the app just
		// disappears on an unhandled exception with no visible error dialog.
		AppDomain.CurrentDomain.UnhandledException += (_, e) => LogCrash(e.ExceptionObject as Exception);
		TaskScheduler.UnobservedTaskException += (_, e) => { LogCrash(e.Exception); e.SetObserved(); };
	}

	private static void LogCrash(Exception? ex)
	{
		try
		{
			string path = Path.Combine(FileSystem.AppDataDirectory, "crash.log");
			File.AppendAllText(path, $"[{DateTime.Now}]\n{ex}\n\n");
		}
		catch { /* best effort */ }
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}