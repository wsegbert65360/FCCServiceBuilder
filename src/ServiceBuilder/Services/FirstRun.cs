using ServiceBuilder.Core.Settings;

namespace ServiceBuilder.Services;

public static class FirstRun
{
    /// <summary>
    /// Loads the settings. When there is no settings file yet, writes the defaults and offers (once) to copy the usual
    /// fixed files from Church Display. Never throws.
    /// </summary>
    public static BuilderSettings LoadSettings(string settingsPath, string churchDisplaySettingsPath, IUserInterface ui)
    {
        bool first = !File.Exists(settingsPath);
        BuilderSettings settings;
        try { settings = BuilderSettings.Load(settingsPath); }
        catch (Exception ex)
        {
            Log.Error("Could not read settings", ex);
            settings = new BuilderSettings();
        }

        if (settings.WasDamaged)
            ui.ShowInfo("The settings file was damaged, so the program started with the usual settings. The damaged file was kept next to it.");

        if (!first) return settings;

        try
        {
            if (File.Exists(churchDisplaySettingsPath) &&
                ui.Confirm("This looks like the first time the program has been used.\n\n" +
                           "Do you want to copy the usual songs and pictures (Lord's Prayer, Doxology and so on) from Church Display? " +
                           "Church Display is only read, never changed.", "FCC Service Builder"))
            {
                var (imported, notes) = BuilderSettings.ImportSlotsFromChurchDisplay(churchDisplaySettingsPath);
                settings.ServiceTemplate = imported.ServiceTemplate;
                ui.ShowInfo(string.Join(Environment.NewLine, notes), "Copied from Church Display");
            }
            settings.Save();
        }
        catch (Exception ex)
        {
            Log.Error("First-run setup failed", ex);
        }
        return settings;
    }
}
