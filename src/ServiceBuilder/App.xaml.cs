using System.Windows;
using System.Windows.Threading;
using ServiceBuilder.Core.Memory;
using ServiceBuilder.Services;
using ServiceBuilder.ViewModels;
using ServiceBuilder.Views;

namespace ServiceBuilder;

public partial class App : Application
{
    private IUserInterface? _ui;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        _ui = new WpfUserInterface();
        RelayCommand.ErrorHandler = ex => ReportError(ex);
        Log.Info("Started. Data folder: " + AppPaths.DataDir);

        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();

            var settings = FirstRun.LoadSettings(AppPaths.SettingsFile, AppPaths.ChurchDisplaySettingsFile, _ui);
            var memory = SongMemory.Load(AppPaths.MemoryFile, settings.SyncRoot);
            if (memory.WasDamaged)
                _ui.ShowInfo("The song memory file was damaged, so the program started with an empty memory. The damaged file was kept next to it.");

            var session = new BuilderSession(settings, memory, _ui);
            var vm = new MainViewModel(session);
            window.DataContext = vm;

            string? arg = e.Args.FirstOrDefault(a => a.EndsWith(".docx", StringComparison.OrdinalIgnoreCase));
            if (arg != null) vm.LoadSheet(arg);
        }
        catch (Exception ex)
        {
            Log.Error("Start-up failed", ex);
            MessageBox.Show("The program could not start properly:\n\n" + ex.Message + "\n\nDetails are in " + Log.FilePath,
                "FCC Service Builder", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ReportError(e.Exception);
    }

    private void ReportError(Exception ex)
    {
        Log.Error("Something went wrong", ex);
        try
        {
            _ui?.ShowError("Something went wrong, but your work is still here.\n\n" + ex.Message +
                           "\n\nIf it keeps happening, tell the person who looks after this program. Details are saved in:\n" + Log.FilePath);
        }
        catch (Exception inner)
        {
            Log.Error("Could not show the error message", inner);
        }
    }
}
