namespace PCPaws;

// Approximate physical positions per PS/2 scan-code set 1.
// Distances are in "key widths" — a single cat paw spans roughly 2.5.
//
// Most letters/numbers/symbols share scan codes across ISO UK and US ANSI;
// the differences are the placement of 0x2B and the presence of 0x56.
// ISO UK 122-key adds extra function rows and a left PF cluster on top of
// the 104-key ISO UK base.
internal static class KeyLayout
{
    public enum LayoutKind { IsoUk104, AnsiUs104, IsoUk122 }

    private static Dictionary<uint, (double row, double col)> _map = BuildIsoUk104();
    public static LayoutKind Current { get; private set; } = LayoutKind.IsoUk104;

    public static LayoutKind Parse(string? name) => (name ?? "").Trim().ToLowerInvariant() switch
    {
        "ansi_us" or "ansi" or "us" or "us_ansi"        => LayoutKind.AnsiUs104,
        "iso_uk_122" or "uk_122" or "iso_uk_122key"     => LayoutKind.IsoUk122,
        _                                               => LayoutKind.IsoUk104,
    };

    public static void Use(LayoutKind kind)
    {
        _map = kind switch
        {
            LayoutKind.AnsiUs104 => BuildAnsiUs104(),
            LayoutKind.IsoUk122  => BuildIsoUk122(),
            _                    => BuildIsoUk104(),
        };
        Current = kind;
    }

    public static bool Has(uint scanCode) => _map.ContainsKey(scanCode);

    public static double Distance(uint a, uint b)
    {
        if (!_map.TryGetValue(a, out var pa) || !_map.TryGetValue(b, out var pb))
            return double.NaN;
        var dr = pa.row - pb.row;
        var dc = pa.col - pb.col;
        return Math.Sqrt(dr * dr + dc * dc);
    }

    // Shared across all layouts — main typewriter area uses identical scan codes.
    private static Dictionary<uint, (double, double)> BuildCommon()
    {
        return new()
        {
            // Number row
            {0x29, (0, 0)},
            {0x02, (0, 1)}, {0x03, (0, 2)}, {0x04, (0, 3)}, {0x05, (0, 4)},
            {0x06, (0, 5)}, {0x07, (0, 6)}, {0x08, (0, 7)}, {0x09, (0, 8)},
            {0x0A, (0, 9)}, {0x0B, (0, 10)}, {0x0C, (0, 11)}, {0x0D, (0, 12)},
            // QWERTY row
            {0x10, (1, 1.5)},  {0x11, (1, 2.5)},  {0x12, (1, 3.5)},  {0x13, (1, 4.5)},
            {0x14, (1, 5.5)},  {0x15, (1, 6.5)},  {0x16, (1, 7.5)},  {0x17, (1, 8.5)},
            {0x18, (1, 9.5)},  {0x19, (1, 10.5)}, {0x1A, (1, 11.5)}, {0x1B, (1, 12.5)},
            // Home row
            {0x1E, (2, 1.75)}, {0x1F, (2, 2.75)}, {0x20, (2, 3.75)}, {0x21, (2, 4.75)},
            {0x22, (2, 5.75)}, {0x23, (2, 6.75)}, {0x24, (2, 7.75)}, {0x25, (2, 8.75)},
            {0x26, (2, 9.75)}, {0x27, (2, 10.75)},{0x28, (2, 11.75)},
            // Bottom row
            {0x2C, (3, 2.25)}, {0x2D, (3, 3.25)}, {0x2E, (3, 4.25)}, {0x2F, (3, 5.25)},
            {0x30, (3, 6.25)}, {0x31, (3, 7.25)}, {0x32, (3, 8.25)}, {0x33, (3, 9.25)},
            {0x34, (3, 10.25)},{0x35, (3, 11.25)},
            // Space
            {0x39, (4, 6)},
        };
    }

    private static Dictionary<uint, (double, double)> BuildIsoUk104()
    {
        var m = BuildCommon();
        // ISO UK: #~ on home row, immediately right of  '@ (0x28).
        m[0x2B] = (2, 12.75);
        // ISO UK: extra \| key between LShift and Z on bottom row.
        m[0x56] = (3, 1.25);
        return m;
    }

    private static Dictionary<uint, (double, double)> BuildAnsiUs104()
    {
        var m = BuildCommon();
        // ANSI US: \| above the wide Enter, top-right of QWERTY row.
        m[0x2B] = (1, 13.5);
        // 0x56 does not exist on ANSI keyboards.
        return m;
    }

    private static Dictionary<uint, (double, double)> BuildIsoUk122()
    {
        var m = BuildIsoUk104();

        // F1-F12 sit on a function row above the number row. Reachable for a
        // paw landing high on the keyboard, so we map them.
        m[0x3B] = (-1, 2);    // F1
        m[0x3C] = (-1, 3);    // F2
        m[0x3D] = (-1, 4);    // F3
        m[0x3E] = (-1, 5);    // F4
        m[0x3F] = (-1, 6.5);  // F5
        m[0x40] = (-1, 7.5);  // F6
        m[0x41] = (-1, 8.5);  // F7
        m[0x42] = (-1, 9.5);  // F8
        m[0x43] = (-1, 11);   // F9
        m[0x44] = (-1, 12);   // F10
        m[0x57] = (-1, 13);   // F11
        m[0x58] = (-1, 14);   // F12

        // 122-key boards add F13-F24 on a second function row above F1-F12.
        // Scan codes for F13-F24 are not standardised across firmware; the
        // values below are the most common Windows mappings. If your board
        // emits different codes the worst case is that those keys go
        // unmapped and the locality feature ignores them.
        m[0x64] = (-2, 2);    // F13
        m[0x65] = (-2, 3);    // F14
        m[0x66] = (-2, 4);    // F15
        m[0x67] = (-2, 5);    // F16
        m[0x68] = (-2, 6.5);  // F17
        m[0x69] = (-2, 7.5);  // F18
        m[0x6A] = (-2, 8.5);  // F19
        m[0x6B] = (-2, 9.5);  // F20
        m[0x6C] = (-2, 11);   // F21
        m[0x6D] = (-2, 12);   // F22
        m[0x6E] = (-2, 13);   // F23
        m[0x76] = (-2, 14);   // F24

        // The left-side "PF" cluster on the 122-key (10 keys in a 2x5 block)
        // has non-standard scan codes that vary by manufacturer. Leaving it
        // unmapped means locality won't trigger on those keys alone — fine,
        // since a paw landing there alongside main-area keys is the actual
        // concern, and main-area keys are mapped.

        return m;
    }
}
