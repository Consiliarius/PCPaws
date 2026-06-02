using Tomlyn;
using Tomlyn.Model;

namespace PCPaws;

internal sealed class Config
{
    public DetectionSection Detection { get; set; } = new();
    public FeaturesSection Features { get; set; } = new();
    public ChallengeSection Challenge { get; set; } = new();
    public BehaviourSection Behaviour { get; set; } = new();

    public sealed class DetectionSection
    {
        public double ScoreThreshold { get; set; } = 1.0;
        public int WindowMs { get; set; } = 1000;
        public int BurstWindowMs { get; set; } = 80;
        public string Layout { get; set; } = "iso_uk";
    }

    public sealed class FeaturesSection
    {
        public int BurstSizeMin { get; set; } = 4;
        public double BurstSizeWeight { get; set; } = 0.5;
        public double LocalityMaxDistance { get; set; } = 2.5;
        public double LocalityWeight { get; set; } = 0.5;
        public int FastBurstMaxIntervalMs { get; set; } = 30;
        public double FastBurstWeight { get; set; } = 0.3;
        public int LongDwellMs { get; set; } = 450;
        public double LongDwellWeight { get; set; } = 0.4;
        public int AutorepeatRunMin { get; set; } = 6;
        public double AutorepeatWeight { get; set; } = 0.4;
        public double ModifierNoiseWeight { get; set; } = 0.2;
        public double BackspaceRelief { get; set; } = 0.3;
    }

    public sealed class ChallengeSection
    {
        public int TimeoutSeconds { get; set; } = 5;
        public bool SuppressKeys { get; set; } = true;
    }

    public sealed class BehaviourSection
    {
        public string[] IgnoreProcesses { get; set; } = Array.Empty<string>();
        public int CooldownMs { get; set; } = 3000;
    }

    public static Config LoadOrDefault(string path)
    {
        var c = new Config();
        if (!File.Exists(path)) return c;

        var model = Toml.ToModel(File.ReadAllText(path));

        if (model.TryGetValue("detection", out var d) && d is TomlTable dt)
        {
            c.Detection.ScoreThreshold = D(dt, "score_threshold", c.Detection.ScoreThreshold);
            c.Detection.WindowMs       = I(dt, "window_ms",       c.Detection.WindowMs);
            c.Detection.BurstWindowMs  = I(dt, "burst_window_ms", c.Detection.BurstWindowMs);
            c.Detection.Layout         = S(dt, "layout",          c.Detection.Layout);
        }

        if (model.TryGetValue("features", out var f) && f is TomlTable ft)
        {
            var x = c.Features;
            x.BurstSizeMin             = I(ft, "burst_size_min",              x.BurstSizeMin);
            x.BurstSizeWeight          = D(ft, "burst_size_weight",           x.BurstSizeWeight);
            x.LocalityMaxDistance      = D(ft, "locality_max_distance",       x.LocalityMaxDistance);
            x.LocalityWeight           = D(ft, "locality_weight",             x.LocalityWeight);
            x.FastBurstMaxIntervalMs   = I(ft, "fast_burst_max_interval_ms",  x.FastBurstMaxIntervalMs);
            x.FastBurstWeight          = D(ft, "fast_burst_weight",           x.FastBurstWeight);
            x.LongDwellMs              = I(ft, "long_dwell_ms",               x.LongDwellMs);
            x.LongDwellWeight          = D(ft, "long_dwell_weight",           x.LongDwellWeight);
            x.AutorepeatRunMin         = I(ft, "autorepeat_run_min",          x.AutorepeatRunMin);
            x.AutorepeatWeight         = D(ft, "autorepeat_weight",           x.AutorepeatWeight);
            x.ModifierNoiseWeight      = D(ft, "modifier_noise_weight",       x.ModifierNoiseWeight);
            x.BackspaceRelief          = D(ft, "backspace_relief",            x.BackspaceRelief);
        }

        if (model.TryGetValue("challenge", out var ch) && ch is TomlTable cht)
        {
            c.Challenge.TimeoutSeconds = I(cht, "timeout_seconds", c.Challenge.TimeoutSeconds);
            c.Challenge.SuppressKeys   = B(cht, "suppress_keys",   c.Challenge.SuppressKeys);
        }

        if (model.TryGetValue("behaviour", out var b) && b is TomlTable bt)
        {
            c.Behaviour.CooldownMs = I(bt, "cooldown_ms", c.Behaviour.CooldownMs);
            if (bt.TryGetValue("ignore_processes", out var ip) && ip is TomlArray arr)
            {
                var list = new List<string>(arr.Count);
                foreach (var e in arr) if (e is string s) list.Add(s);
                c.Behaviour.IgnoreProcesses = list.ToArray();
            }
        }

        return c;
    }

    private static int I(TomlTable t, string k, int def)
        => t.TryGetValue(k, out var v) && v is long l ? (int)l : def;

    private static double D(TomlTable t, string k, double def)
        => t.TryGetValue(k, out var v)
            ? v switch { double dd => dd, long ll => ll, _ => def }
            : def;

    private static bool B(TomlTable t, string k, bool def)
        => t.TryGetValue(k, out var v) && v is bool bb ? bb : def;

    private static string S(TomlTable t, string k, string def)
        => t.TryGetValue(k, out var v) && v is string ss ? ss : def;
}
