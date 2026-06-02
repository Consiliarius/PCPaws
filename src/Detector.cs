using System.Diagnostics;

namespace PCPaws;

internal sealed class DetectionEventArgs : EventArgs
{
    public double Score;
    public string[] Reasons = Array.Empty<string>();
}

internal sealed class Detector
{
    private readonly Config _cfg;
    private readonly LinkedList<KeyEvent> _events = new();
    private readonly Dictionary<uint, KeyDown> _downAt = new();

    private readonly record struct KeyDown(long AtMs, uint VkCode);

    private uint _lastDownVk;
    private int _autoRepeatRun;
    private long _lastTriggerTime;
    private long _cachedFgQueryAt;
    private string? _cachedFgProcess;

    public event EventHandler<DetectionEventArgs>? Triggered;

    public Detector(Config cfg) { _cfg = cfg; }

    public void Push(KeyEvent ev)
    {
        if (_cfg.Behaviour.IgnoreProcesses.Length > 0 && IsIgnoredForeground())
            return;

        var now = ev.TimestampMs;
        _events.AddLast(ev);
        while (_events.First is { } first && now - first.Value.TimestampMs > _cfg.Detection.WindowMs)
            _events.RemoveFirst();

        if (ev.IsDown)
        {
            if (!_downAt.ContainsKey(ev.ScanCode))
                _downAt[ev.ScanCode] = new KeyDown(now, ev.VkCode);
            if (ev.VkCode == _lastDownVk) _autoRepeatRun++;
            else { _autoRepeatRun = 1; _lastDownVk = ev.VkCode; }
        }
        else
        {
            _downAt.Remove(ev.ScanCode);
        }

        if (now - _lastTriggerTime < _cfg.Behaviour.CooldownMs) return;

        var (score, reasons) = Score(now);
        if (score >= _cfg.Detection.ScoreThreshold)
        {
            _lastTriggerTime = now;
            Triggered?.Invoke(this, new DetectionEventArgs
            {
                Score = score,
                Reasons = reasons.ToArray(),
            });
        }
    }

    public void Reset()
    {
        _events.Clear();
        _downAt.Clear();
        _lastDownVk = 0;
        _autoRepeatRun = 0;
    }

    public void NoteCooldown() => _lastTriggerTime = Environment.TickCount64;

    private (double, List<string>) Score(long now)
    {
        var reasons = new List<string>();
        double total = 0;

        var burst = new List<KeyEvent>();
        foreach (var e in _events)
            if (e.IsDown && now - e.TimestampMs <= _cfg.Detection.BurstWindowMs)
                burst.Add(e);
        var burstSize = burst.Count;

        // 1) Burst size
        if (burstSize >= _cfg.Features.BurstSizeMin)
        {
            var add = (burstSize - _cfg.Features.BurstSizeMin + 1) * _cfg.Features.BurstSizeWeight;
            total += add;
            reasons.Add($"burst={burstSize}");
        }

        // 2) Locality across the burst
        if (burstSize >= 2)
        {
            double maxDist = 0;
            bool allMapped = true;
            for (int i = 0; i < burst.Count && allMapped; i++)
            {
                if (!KeyLayout.Has(burst[i].ScanCode)) { allMapped = false; break; }
                for (int j = i + 1; j < burst.Count; j++)
                {
                    if (!KeyLayout.Has(burst[j].ScanCode)) { allMapped = false; break; }
                    var d = KeyLayout.Distance(burst[i].ScanCode, burst[j].ScanCode);
                    if (d > maxDist) maxDist = d;
                }
            }
            if (allMapped && burstSize >= _cfg.Features.BurstSizeMin
                && maxDist <= _cfg.Features.LocalityMaxDistance)
            {
                total += _cfg.Features.LocalityWeight;
                reasons.Add($"locality={maxDist:F2}");
            }
        }

        // 3) Fast burst
        if (burstSize >= 2)
        {
            burst.Sort((a, b) => a.TimestampMs.CompareTo(b.TimestampMs));
            double sum = 0; int n = 0;
            for (int i = 1; i < burst.Count; i++) { sum += burst[i].TimestampMs - burst[i - 1].TimestampMs; n++; }
            var mean = n > 0 ? sum / n : 0;
            if (mean > 0 && mean < _cfg.Features.FastBurstMaxIntervalMs && burstSize >= _cfg.Features.BurstSizeMin)
            {
                total += _cfg.Features.FastBurstWeight;
                reasons.Add($"iki={mean:F0}ms");
            }
        }

        // 4) Long dwell — modifiers excluded (holding Shift/Ctrl/Alt/Win
        // through a sentence or a navigation gesture is normal).
        long maxDwell = 0;
        foreach (var kd in _downAt.Values)
        {
            if (IsModifier(kd.VkCode)) continue;
            var d = now - kd.AtMs;
            if (d > maxDwell) maxDwell = d;
        }
        if (maxDwell > _cfg.Features.LongDwellMs)
        {
            total += _cfg.Features.LongDwellWeight;
            reasons.Add($"dwell={maxDwell}ms");
        }

        // 5) Auto-repeat run
        if (_autoRepeatRun >= _cfg.Features.AutorepeatRunMin)
        {
            total += _cfg.Features.AutorepeatWeight;
            reasons.Add($"repeat={_autoRepeatRun}");
        }

        // 6) Modifier noise (only counts if combined with a burst — chord shortcuts are fine)
        if (burstSize >= 2)
        {
            int modCount = 0;
            foreach (var e in _events)
                if (e.IsDown && IsModifier(e.VkCode)) modCount++;
            if (modCount >= 2)
            {
                total += _cfg.Features.ModifierNoiseWeight * modCount;
                reasons.Add($"mods={modCount}");
            }
        }

        // 7) Backspace relief — humans correct typos
        int backspaces = 0;
        foreach (var e in _events) if (e.IsDown && e.VkCode == 0x08) backspaces++;
        if (backspaces > 0)
        {
            var relief = backspaces * _cfg.Features.BackspaceRelief;
            total = Math.Max(0, total - relief);
            reasons.Add($"bksp-{relief:F2}");
        }

        return (total, reasons);
    }

    private static bool IsModifier(uint vk) =>
        vk is 0x10 or 0x11 or 0x12 or 0x14
           or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5
           or 0x5B or 0x5C;

    private bool IsIgnoredForeground()
    {
        var now = Environment.TickCount64;
        if (now - _cachedFgQueryAt > 500)
        {
            _cachedFgQueryAt = now;
            _cachedFgProcess = TryGetForegroundProcessName();
        }
        if (_cachedFgProcess == null) return false;
        foreach (var p in _cfg.Behaviour.IgnoreProcesses)
            if (string.Equals(p, _cachedFgProcess, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static string? TryGetForegroundProcessName()
    {
        try
        {
            var hwnd = Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;
            Native.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return null;
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName + ".exe";
        }
        catch { return null; }
    }
}
