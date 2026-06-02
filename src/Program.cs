using System.Reflection;

namespace PCPaws;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--export-icon", StringComparison.OrdinalIgnoreCase))
            {
                using var bmp = IconFactory.Render(256);
                bmp.Save(args[i + 1], System.Drawing.Imaging.ImageFormat.Png);
                return;
            }
            if (string.Equals(args[i], "--export-ico", StringComparison.OrdinalIgnoreCase))
            {
                IconFactory.SaveIco(args[i + 1], new[] { 16, 24, 32, 48, 64, 128, 256 });
                return;
            }
        }

        using var mutex = new Mutex(true, "PCPaws_SingleInstance_v1", out var owned);
        if (!owned) return;

        ApplicationConfiguration.Initialize();

        var configPath = ResolveConfigPath(args);
        ExtractDefaultConfigIfMissing(configPath);

        using var ctx = new TrayApp(configPath);
        KeyLayout.Use(KeyLayout.Parse(ctx.CurrentConfig.Detection.Layout));
        Application.Run(ctx);

        GC.KeepAlive(mutex);
    }

    private static string ResolveConfigPath(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], "--config", StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return Path.Combine(AppContext.BaseDirectory, "config.toml");
    }

    // Drop the embedded default config next to the exe on first run so the
    // user has something to edit. If this fails (read-only folder, etc.) the
    // app still runs on built-in defaults.
    private static void ExtractDefaultConfigIfMissing(string path)
    {
        if (File.Exists(path)) return;
        try
        {
            using var s = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("PCPaws.config.toml");
            if (s == null) return;
            using var fs = File.Create(path);
            s.CopyTo(fs);
        }
        catch { /* run with built-in defaults */ }
    }
}
