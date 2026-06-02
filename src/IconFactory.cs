using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PCPaws;

// Programmatically draws the tray icon: a paw silhouette sized to sit entirely
// within a red no-entry circle. Rendered at runtime so it stays crisp at any
// tray DPI without shipping image files.
internal static class IconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static (Icon icon, IntPtr hIcon) Build(int size = 32)
    {
        using var bmp = Render(size);
        var hIcon = bmp.GetHicon();
        var icon = Icon.FromHandle(hIcon);
        return (icon, hIcon);
    }

    public static void Release(IntPtr hIcon)
    {
        if (hIcon != IntPtr.Zero) DestroyIcon(hIcon);
    }

    // Writes a multi-resolution Windows .ico (PNG-encoded entries, supported
    // by Vista+) for use as the exe's <ApplicationIcon>. Dev-only.
    public static void SaveIco(string path, int[] sizes)
    {
        var pngs = new List<byte[]>(sizes.Length);
        foreach (var s in sizes)
        {
            using var bmp = Render(s);
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            pngs.Add(ms.ToArray());
        }

        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);

        // ICONDIR
        bw.Write((ushort)0);              // reserved
        bw.Write((ushort)1);              // type = icon
        bw.Write((ushort)sizes.Length);   // count

        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            byte dim = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
            bw.Write(dim);                // width  (0 = 256)
            bw.Write(dim);                // height (0 = 256)
            bw.Write((byte)0);            // colour-palette count
            bw.Write((byte)0);            // reserved
            bw.Write((ushort)1);          // planes
            bw.Write((ushort)32);         // bits per pixel
            bw.Write((uint)pngs[i].Length);
            bw.Write((uint)offset);
            offset += pngs[i].Length;
        }

        foreach (var png in pngs) bw.Write(png);
    }

    // Used by the dev-only --export-icon CLI flag for visual verification.
    public static Bitmap Render(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        // Paw sized so its outermost ellipse points sit inside the inner edge
        // of the prohibition circle (radius 112, stroke 22, inner edge ~101).
        DrawPaw(             g, size, cx: 128, cy: 138, sizeU: 140, color: PawDark);
        DrawProhibitionCircle(g, size, cx: 128, cy: 128, r: 112, stroke: 22, color: RedCircle);
        return bmp;
    }

    private static readonly Color RedCircle = Color.FromArgb(220, 40, 40);
    private static readonly Color PawDark   = Color.FromArgb(35, 35, 35);

    private static float U(int s, float v) => v * s / 256f;

    private static void DrawProhibitionCircle(Graphics g, int s,
        float cx, float cy, float r, float stroke, Color color)
    {
        using var pen = new Pen(color, U(s, stroke))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        g.DrawEllipse(pen,
            U(s, cx - r), U(s, cy - r),
            U(s, 2 * r), U(s, 2 * r));

        var rad = r * 0.7071f;
        g.DrawLine(pen,
            U(s, cx - rad), U(s, cy - rad),
            U(s, cx + rad), U(s, cy + rad));
    }

    private static void DrawPaw(Graphics g, int s,
        float cx, float cy, float sizeU, Color color)
    {
        using var brush = new SolidBrush(color);

        float padW = sizeU * 0.85f;
        float padH = sizeU * 0.65f;
        float padCy = cy + sizeU * 0.18f;
        g.FillEllipse(brush,
            U(s, cx - padW / 2), U(s, padCy - padH / 2),
            U(s, padW), U(s, padH));

        float toeW = sizeU * 0.28f;
        float toeH = sizeU * 0.36f;
        var toes = new (float dx, float dy)[]
        {
            (-0.40f, -0.30f),
            (-0.15f, -0.45f),
            ( 0.15f, -0.45f),
            ( 0.40f, -0.30f),
        };
        foreach (var (dx, dy) in toes)
        {
            var tx = cx + dx * sizeU;
            var ty = cy + dy * sizeU;
            g.FillEllipse(brush,
                U(s, tx - toeW / 2), U(s, ty - toeH / 2),
                U(s, toeW), U(s, toeH));
        }
    }
}
