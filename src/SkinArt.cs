using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClipEx;

/// <summary>Rysunki skórek, w całości z kodu. Scena ma 800 × 104 i najważniejsze rzeczy po prawej, bo wąskie okno obcina lewą stronę.</summary>
static class SkinArt
{
    public const int Width = 800, Height = 104;
    static (AppSkin Skin, ImageSource Image)? _banner;

    /// <summary>Pasek na górę okna historii. Podwójna rozdzielczość wystarcza na skalę ekranu do 200%.</summary>
    public static ImageSource Banner(AppSkin s)
    {
        if (_banner is { } b && b.Skin == s) return b.Image;
        var image = Render(Width, Height, 2, d => Scene(d, s));
        _banner = (s, image);
        return image;
    }

    /// <summary>Miniatura do ustawień: 132 × 64.</summary>
    public static ImageSource Tile(AppSkin s, bool dark) => Render(132, 64, 2, d =>
    {
        var c = Theme.Colors(s, dark);
        double top = Theme.HasArt(s) ? 34 : 0;
        d.DrawRectangle(new SolidColorBrush(c[0]), null, new Rect(0, 0, 132, 64));
        d.DrawRectangle(new SolidColorBrush(c[1]), null, new Rect(86, top, 46, 64));
        if (top > 0)
        {
            d.PushClip(new RectangleGeometry(new Rect(0, 0, 132, top)));
            double k = top / Height;
            d.PushTransform(new MatrixTransform(k, 0, 0, k, 132 - Width * k + 8, 0));
            Scene(d, s);
            d.Pop(); d.Pop();
        }
        int rows = top > 0 ? 2 : 4;
        for (int i = 0; i < rows; i++)
        {
            double y = top + 5 + i * 14;
            if (i == 1) d.DrawRoundedRectangle(new SolidColorBrush(c[6]), null, new Rect(5, y, 76, 12), 3, 3);
            d.DrawEllipse(new SolidColorBrush(c[5]), null, new Point(12, y + 6), 2.5, 2.5);
            d.DrawRoundedRectangle(new SolidColorBrush(i == 1 ? c[3] : c[4]), null, new Rect(20, y + 4.5, i % 2 == 0 ? 42 : 54, 3), 1.5, 1.5);
        }
        d.DrawRoundedRectangle(new SolidColorBrush(c[5]), null, new Rect(94, top + 9, 28, 4), 2, 2);
        d.DrawRoundedRectangle(new SolidColorBrush(c[4]), null, new Rect(94, top + 18, 20, 3), 1.5, 1.5);
    });

    static ImageSource Render(int w, int h, double scale, Action<DrawingContext> draw)
    {
        var v = new DrawingVisual();
        using (var d = v.RenderOpen())
        {
            d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            draw(d);
        }
        var bmp = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(v);
        bmp.Freeze();
        return bmp;
    }

    static void Scene(DrawingContext d, AppSkin s)
    {
        switch (s)
        {
            case AppSkin.Night: Night(d); break;
            case AppSkin.Matrix: Matrix(d); break;
            case AppSkin.Cars: Cars(d); break;
            case AppSkin.Sushi: Sushi(d); break;
            case AppSkin.Anime: Anime(d); break;
        }
    }

    // ---- pomocnicze ----
    static SolidColorBrush B(string c) => new((Color)ColorConverter.ConvertFromString(c));
    static Pen Pn(string c, double w) => new(B(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    static Brush Down(params string[] c) => Grad(new Point(0, 1), c);
    static Brush Grad(Point end, params string[] c)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = end };
        for (int i = 0; i < c.Length; i++) g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c[i]), (double)i / (c.Length - 1)));
        return g;
    }
    static void Fill(DrawingContext d, Brush? b, string path, Pen? pen = null) => d.DrawGeometry(b, pen, Geometry.Parse(path));
    static void Line(DrawingContext d, Pen p, string path) => d.DrawGeometry(null, p, Geometry.Parse(path));
    static void Dot(DrawingContext d, Brush b, double x, double y, double rx, double ry = 0, Pen? pen = null) => d.DrawEllipse(b, pen, new Point(x, y), rx, ry == 0 ? rx : ry);
    static void Box(DrawingContext d, Brush b, double x, double y, double w, double h, double r = 0, Pen? pen = null) => d.DrawRoundedRectangle(b, pen, new Rect(x, y, w, h), r, r);
    static void At(DrawingContext d, double x, double y, double scale, double angle, Action draw)
    {
        d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new RotateTransform(angle)); d.PushTransform(new ScaleTransform(scale, scale));
        draw();
        d.Pop(); d.Pop(); d.Pop();
    }
    static void Text(DrawingContext d, string t, double x, double y, double size, Brush b, string font = "Consolas") =>
        d.DrawText(new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(font), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), size, b, 1), new Point(x, y));

    // ---- noc: księżyc, gwiazdy i kot na dachu ----
    static void Night(DrawingContext d)
    {
        Box(d, Down("#04050C", "#0D1230", "#242A5C"), 0, 0, Width, Height);
        var r = new Random(7);
        for (int i = 0; i < 120; i++)
        {
            double z = r.NextDouble();
            Dot(d, B(z > 0.85 ? "#FFE9A8" : "#DDE4FF"), r.Next(Width), r.NextDouble() * 78, 0.4 + z * z * 1.1);
        }
        foreach (var (x, y) in new[] { (150, 24), (395, 18), (560, 40) }) Fill(d, B("#FFF3C4"), FormattableString.Invariant($"M{x},{y - 6} L{x + 1.3},{y - 1.3} L{x + 6},{y} L{x + 1.3},{y + 1.3} L{x},{y + 6} L{x - 1.3},{y + 1.3} L{x - 6},{y} L{x - 1.3},{y - 1.3} Z"));
        Line(d, new Pen(Grad(new Point(1, 0), "#00FFFFFF", "#E0FFFFFF"), 1.6), "M300,46 L372,26");
        Dot(d, B("#12FFE08A"), 706, 38, 58); Dot(d, B("#18FFE08A"), 706, 38, 42);
        d.DrawGeometry(B("#FFE08A"), null, new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(706, 38), 27, 27), new EllipseGeometry(new Point(718, 30), 23, 23)));
        Fill(d, B("#141A3C"), "M0,86 C80,62 170,70 250,84 C340,60 440,66 520,82 C620,60 720,70 800,78 L800,104 L0,104 Z");
        // dachy z oknami
        Fill(d, B("#070917"), "M0,104 L0,92 L60,92 L60,80 L84,66 L108,80 L108,92 L190,92 L190,84 L240,84 L240,94 L330,94 L330,78 L362,60 L394,78 L394,94 L470,94 L470,86 L700,86 L700,94 L740,94 L740,76 L770,60 L800,76 L800,104 Z");
        foreach (var (x, y) in new[] { (79, 82), (205, 90), (223, 90), (351, 80), (366, 80), (766, 80) }) Box(d, B("#FFCF66"), x, y, 7, 8, 1);
        // kot
        var cat = B("#020309");
        Line(d, new Pen(cat, 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, "M596,84 C570,88 562,72 574,62");
        Fill(d, cat, "M590,88 C586,66 596,56 612,54 C628,56 634,70 630,88 Z");
        Fill(d, cat, "M592,50 L593,29 L604,37 C609,35.5 615,35.5 620,37 L631,29 L632,50 C632,62 592,62 592,50 Z");
        Dot(d, B("#FFD76A"), 604, 48, 4.6, 5); Dot(d, B("#FFD76A"), 620, 48, 4.6, 5); Dot(d, cat, 605, 48, 1.5, 4); Dot(d, cat, 619, 48, 1.5, 4);
        Fill(d, B("#E58FA5"), "M610,54 L614,54 L612,56.5 Z");
        Text(d, "z", 642, 38, 11, B("#8F97B8"), "Segoe UI"); Text(d, "z", 651, 26, 14, B("#8F97B8"), "Segoe UI");
        Fill(d, B("#020309"), "M748,64 l5,-9 l4,3 l5,-3 l3,9 z"); // sowa na dachu obok
        Dot(d, B("#FFD76A"), 754, 60, 1.6); Dot(d, B("#FFD76A"), 760, 60, 1.6);
    }

    // ---- deszcz zielonych znaków i terminal ----
    static void Matrix(DrawingContext d)
    {
        Box(d, Down("#010301", "#03140A"), 0, 0, Width, Height);
        var r = new Random(42);
        const string glyphs = "0123456789ABCDEFXZ<>[]{}+-=*#$%&@?/|";
        for (int col = 0; col < 62; col++)
        {
            int head = r.Next(2, 13), length = r.Next(4, 10);
            for (int i = 0; i < length; i++)
            {
                int row = head - i;
                if (row < 0) break;
                var b = i == 0 ? B("#E6FFEC") : B("#2BFF67");
                if (i > 0) b.Opacity = Math.Max(0.07, 0.85 - i * 0.12);
                Text(d, glyphs[r.Next(glyphs.Length)].ToString(), 4 + col * 13, -6 + row * 11.5, 12, b);
            }
        }
        // terminal z robotem
        Box(d, B("#F0010803"), 520, 14, 250, 76, 7, Pn("#2BFF67", 1.5));
        Box(d, B("#0B3A1B"), 521, 15, 248, 14, 6);
        foreach (int i in new[] { 0, 1, 2 }) Dot(d, B(i == 0 ? "#2BFF67" : "#4FB56C"), 531 + i * 11, 22, 3);
        Text(d, "> Ctrl+C  ok", 534, 34, 13, B("#4FB56C")); Text(d, "> Ctrl+V  ok", 534, 50, 13, B("#4FB56C")); Text(d, "> clipboard on", 534, 66, 13, B("#2BFF67"));
        Box(d, B("#2BFF67"), 642, 68, 7, 13);
        var g = Pn("#2BFF67", 2);
        Line(d, g, "M716,46 L716,38"); Dot(d, B("#2BFF67"), 716, 36, 2.6);
        Box(d, B("#062611"), 694, 46, 44, 32, 7, g); Box(d, B("#2BFF67"), 702, 55, 10, 7, 1); Box(d, B("#2BFF67"), 720, 55, 10, 7, 1);
        Line(d, g, "M706,70 L711,72 L716,70 L721,72 L726,70"); Line(d, g, "M689,56 L689,66 M743,56 L743,66");
    }

    // ---- wyścig o zachodzie słońca ----
    static void Cars(DrawingContext d)
    {
        Box(d, Down("#2A1030", "#8C2440", "#FF7A45", "#FFC36B"), 0, 0, Width, 76);
        Dot(d, B("#FFE3A3"), 420, 70, 30);
        Fill(d, B("#3A1630"), "M0,76 L0,56 L24,56 L24,44 L52,44 L52,60 L80,60 L80,36 L100,36 L100,54 L140,54 L140,48 L168,48 L168,62 L210,62 L210,40 L236,40 L236,58 L290,58 L290,50 L320,50 L320,64 L500,64 L500,52 L530,52 L530,38 L552,38 L552,60 L600,60 L600,46 L640,46 L640,58 L690,58 L690,34 L716,34 L716,52 L760,52 L760,44 L800,44 L800,76 Z");
        var r = new Random(3);
        for (int i = 0; i < 46; i++) { int x = r.Next(0, 130); Box(d, B("#A0FFD27A"), (x < 65 ? 4 : 440) + x * 5 % 330, 62 + r.Next(3) * 4, 2.5, 2); }
        Box(d, Down("#2B262D", "#151217"), 0, 74, Width, 30);
        Box(d, B("#FF6A4D"), 0, 74, Width, 2);
        for (int i = 0; i < 9; i++) Fill(d, B("#E8DCCB"), $"M{i * 96 + 20},92 L{i * 96 + 66},92 L{i * 96 + 60},95 L{i * 96 + 14},95 Z");
        foreach (var (x, y, w) in new[] { (60, 22, 150), (210, 34, 120), (20, 46, 210), (330, 26, 90), (120, 66, 190), (340, 58, 120) })
            d.DrawRectangle(Grad(new Point(1, 0), "#00FFFFFF", "#90FFFFFF"), null, new Rect(x, y, w, 1.6));
        At(d, 330, 44, 0.78, 0, () => Car(d, "#18B7C9", "#0B6E86", "#FFFFFF", "7"));
        At(d, 536, 34, 1.12, -1.5, () => Car(d, "#F0342B", "#9E1420", "#FFD23F", "1"));
        // flaga w szachownicę
        At(d, 14, 6, 1, 6, () =>
        {
            Box(d, B("#E8DCCB"), 0, 0, 3, 74, 1.5);
            for (int y = 0; y < 4; y++) for (int x = 0; x < 6; x++) Box(d, B((x + y) % 2 == 0 ? "#FFFFFF" : "#17141A"), 3 + x * 9, 2 + y * 8 + Math.Sin(x * 0.9) * 2, 9, 8);
        });
    }

    static void Car(DrawingContext d, string paint, string shade, string stripe, string number)
    {
        Dot(d, B("#80000000"), 106, 60, 108, 5);
        Fill(d, Grad(new Point(1, 0), "#00FF7A1A", "#FFB02E", "#FFF3B0"), "M4,40 C-14,34 -30,40 -46,42 C-28,43 -16,50 4,45 Z");
        Fill(d, Grad(new Point(1, 0), "#B0FFF4C2", "#00FFF4C2"), "M204,30 L262,20 L262,50 L204,38 Z");
        Fill(d, B(shade), "M0,9 L30,7 L30,12 L25,12 L23,24 L16,24 L17,13 L0,14 Z");
        Fill(d, Down(paint, paint, shade), "M4,42 C1,30 6,24 24,21 L54,17 C68,6 84,1 106,1 C128,1 142,9 154,18 L190,23 C205,26 209,32 208,42 L206,50 L6,50 Z");
        Fill(d, B("#152230"), "M64,18 C74,9 86,5 100,5 L100,19 Z"); Fill(d, B("#152230"), "M105,5 C124,5 135,11 145,19 L105,19 Z");
        Fill(d, B("#70FFFFFF"), "M112,6 L120,7 L112,19 L107,19 Z");
        Dot(d, B(stripe), 118, 14, 5.5); Fill(d, B("#152230"), "M118,12 L124,12 L124,15 L118,15 Z"); // kierowca w kasku
        Fill(d, B(stripe), "M6,30 L70,26 L200,29 L206,33 L70,31 L5,35 Z");
        Dot(d, B("#FFFFFF"), 104, 34, 10); Text(d, number, 99.5, 25.5, 15, B("#17141A"), "Segoe UI Black");
        Line(d, Pn(shade, 1.2), "M80,20 L82,46 M134,20 L138,46");
        Fill(d, B("#FFF6C9"), "M188,26 L203,29 L205,34 L190,31 Z"); Box(d, B("#FF3B30"), 4, 29, 7, 5, 1.5);
        Box(d, B("#17141A"), 8, 47, 198, 5, 2);
        foreach (int x in new[] { 46, 166 })
        {
            Dot(d, B("#0E0C10"), x, 47, 16); Dot(d, B("#C9CDD6"), x, 47, 10); Dot(d, B("#2A2630"), x, 47, 7.5);
            for (int a = 0; a < 5; a++) { double t = a * Math.PI * 2 / 5 + x; d.DrawLine(Pn("#C9CDD6", 2.4), new Point(x, 47), new Point(x + Math.Cos(t) * 9, 47 + Math.Sin(t) * 9)); }
            Dot(d, B(paint), x, 47, 2.6);
        }
    }

    // ---- sushi z minami ----
    static void Sushi(DrawingContext d)
    {
        Box(d, Down("#FFE9D2", "#FFD3BD"), 0, 0, Width, Height);
        var wave = Pn("#66F0A58A", 1.3);
        for (int row = 0; row < 5; row++) for (int col = -1; col < 22; col++) foreach (double q in new[] { 20.0, 13, 6 })
        {
            double cx = col * 40 + row % 2 * 20, cy = 24 + row * 14;
            if (row < 4) d.DrawGeometry(null, wave, Geometry.Parse(FormattableString.Invariant($"M{cx - q},{cy} A{q},{q} 0 0 1 {cx + q},{cy}")));
        }
        Box(d, Down("#B8743F", "#8A4F26"), 0, 82, Width, 22);
        Box(d, B("#D8955B"), 0, 82, Width, 3);
        foreach (int x in new[] { 40, 210, 330, 480, 650 }) Line(d, Pn("#407A4420", 1), $"M{x},93 L{x + 90},93");
        At(d, 110, 84, 0.9, 0, () => Maki(d, "#FF8A5C", 0));
        At(d, 190, 84, 0.9, 0, () => Maki(d, "#7CB342", 1));
        At(d, 300, 84, 1, 0, () => Nigiri(d, "#FFC24A", "#F2A31B", true, 2));
        At(d, 420, 84, 1, 0, () => Onigiri(d));
        At(d, 520, 84, 1, 0, () => Nigiri(d, "#FF7F5E", "#FFC2AC", false, 0));
        At(d, 624, 84, 1.1, 0, () => Maki(d, "#FF6B6B", 2));
        At(d, 716, 84, 1.05, 0, () => Nigiri(d, "#D93A3A", "#F07A70", false, 1));
        Line(d, Pn("#7A2E1D", 4), "M770,6 L640,34"); Line(d, Pn("#9A3E28", 4), "M784,16 L644,40"); // pałeczki
        Dot(d, B("#8BC34A"), 777, 84, 13, 8); Dot(d, B("#A5D66A"), 774, 80, 7, 4); // wasabi
    }

    /// <summary>Mina: 0 – uśmiech, 1 – mrugnięcie z językiem, 2 – zdziwienie.</summary>
    static void Face(DrawingContext d, double x, double y, double k, int mood)
    {
        var ink = B("#2E2220"); var p = Pn("#2E2220", 2 * k);
        void Eye(double ex) { Dot(d, ink, ex, y, 3.2 * k, 3.8 * k); Dot(d, Brushes.White, ex + 1 * k, y - 1.3 * k, 1.2 * k); }
        Eye(x - 9 * k);
        if (mood == 1) Line(d, p, FormattableString.Invariant($"M{x + 5 * k},{y + k} q{4 * k},{-4 * k} {8 * k},0")); else Eye(x + 9 * k);
        Dot(d, B("#90FF6F7F"), x - 15 * k, y + 5 * k, 3.5 * k, 2.2 * k); Dot(d, B("#90FF6F7F"), x + 15 * k, y + 5 * k, 3.5 * k, 2.2 * k);
        if (mood == 2) { Dot(d, B("#9A2B22"), x, y + 6 * k, 2.6 * k, 3.4 * k); return; }
        if (mood == 1) Fill(d, B("#FF5C74"), FormattableString.Invariant($"M{x - 1 * k},{y + 6 * k} l{5 * k},0 q0,{6 * k} {-2.5 * k},{6 * k} q{-2.5 * k},0 {-2.5 * k},{-6 * k} Z"));
        Line(d, p, FormattableString.Invariant($"M{x - 4 * k},{y + 4 * k} q{4 * k},{5 * k} {8 * k},0"));
    }

    static void Nigiri(DrawingContext d, string fish, string stripe, bool belt, int mood)
    {
        Dot(d, B("#30000000"), 0, 0, 44, 4);
        Box(d, B("#FFFDF7"), -38, -34, 76, 34, 15, Pn("#E6D8C2", 1.2));
        Fill(d, B(fish), "M-45,-26 C-46,-50 -24,-56 2,-55 C30,-55 46,-46 45,-25 C32,-34 -30,-35 -45,-26 Z");
        if (!belt) foreach (int x in new[] { -28, -10, 8, 26 }) Line(d, Pn(stripe, 3), $"M{x},-51 q-7,8 -3,17");
        else { Fill(d, B(stripe), "M-45,-26 C-32,-35 32,-34 45,-25 L45,-30 C32,-40 -32,-40 -45,-31 Z"); Box(d, B("#22382B"), -9, -56, 18, 56, 1); }
        Face(d, belt ? 24 : 0, -18, belt ? 0.62 : 1, mood);
    }

    static void Maki(DrawingContext d, string filling, int mood)
    {
        Dot(d, B("#30000000"), 0, 0, 32, 4);
        Dot(d, B("#1F3529"), 0, -30, 31); Dot(d, B("#FFFDF7"), 0, -30, 26);
        Dot(d, B(filling), 0, -45, 9, 7); Dot(d, B("#60FFFFFF"), -3, -47, 3, 2);
        Face(d, 0, -29, 0.95, mood);
    }

    static void Onigiri(DrawingContext d)
    {
        Dot(d, B("#30000000"), 0, 0, 36, 4);
        Fill(d, B("#FFFDF7"), "M-10,-62 C-4,-70 4,-70 10,-62 L36,-16 C41,-6 36,0 27,0 L-27,0 C-36,0 -41,-6 -36,-16 Z", Pn("#E6D8C2", 1.2));
        Box(d, B("#1F3529"), -15, -17, 30, 17, 2);
        Face(d, 0, -34, 1, 1);
        Line(d, Pn("#FFFDF7", 5), "M-34,-22 L-44,-34 M34,-22 L45,-32"); // macha łapkami
    }

    // ---- wybrzeże o zachodzie i śmieszne postacie ----
    static void Anime(DrawingContext d)
    {
        Box(d, Down("#5B2A8C", "#D9468F", "#FF8A6B", "#FFD08A"), 0, 0, Width, Height);
        for (int i = 0; i < 18; i++) // promienie jak w komiksie
        {
            double a = Math.PI + i * Math.PI / 18, b = a + Math.PI / 40;
            Fill(d, B("#20FFFFFF"), FormattableString.Invariant($"M300,84 L{300 + Math.Cos(a) * 620},{84 + Math.Sin(a) * 620} L{300 + Math.Cos(b) * 620},{84 + Math.Sin(b) * 620} Z"));
        }
        Dot(d, Down("#FFF3B0", "#FF9E5E"), 300, 80, 44);
        for (int i = 0; i < 4; i++) Box(d, B("#F98A78"), 250, 58 + i * 8, 100, 1.5 + i * 0.6);
        for (int y = 0; y < 7; y++) for (int x = 0; x < 16; x++) Dot(d, B("#30FFFFFF"), 4 + x * 8 + y % 2 * 4, 4 + y * 7, Math.Max(0.3, 2.4 - (x + y) * 0.13));
        Fill(d, B("#7A3490"), "M0,86 L0,60 L16,60 L16,44 L34,44 L34,66 L52,66 L52,36 L66,30 L80,36 L80,62 L104,62 L104,50 L126,50 L126,70 L150,70 L150,56 L170,56 L170,86 Z");
        for (int i = 0; i < 18; i++) Box(d, B("#FFD98A"), new[] { 20, 27, 57, 64, 71, 110, 117, 155, 162 }[i % 9], 50 + i / 9 * 14 + i % 3 * 6, 3, 3);
        Box(d, Down("#4B2A86", "#2A1A5C"), 0, 84, Width, 20);
        foreach (var (x, y, w) in new[] { (262, 87, 76), (274, 92, 52), (286, 97, 28), (60, 90, 40), (400, 94, 36), (170, 96, 30) }) Box(d, B("#A0FFC58A"), x, y, w, 1.8, 1);
        At(d, 212, 90, 1, -5, () => Palm(d)); At(d, 402, 92, 0.86, 8, () => Palm(d));
        At(d, 486, 104, 1, 0, () => Flamingo(d));
        At(d, 566, 104, 1, -3, () => Spiky(d));
        At(d, 654, 104, 1.06, 3, () => Twintails(d));
        At(d, 746, 104, 1, 0, () => CoolCat(d));
        Fill(d, B("#FFFFFF"), "M520,6 L530,14 L542,8 L540,20 L552,24 L540,29 L543,40 L531,34 L521,42 L519,30 L507,28 L517,21 Z", Pn("#2A1238", 2));
        Text(d, "?!", 522, 13, 15, B("#E5267F"), "Segoe UI Black");
        Text(d, "♥", 700, 4, 18, B("#FFFFFF"), "Segoe UI Symbol"); Text(d, "★", 600, 2, 14, B("#FFF3B0"), "Segoe UI Symbol");
    }

    static readonly string Ink = "#2A1238";

    static void Palm(DrawingContext d)
    {
        Line(d, Pn("#2A1450", 5), "M0,4 C4,-20 2,-44 -2,-66");
        foreach (var leaf in new[] { "M-2,-66 C-18,-80 -34,-74 -42,-60 C-28,-68 -16,-66 -2,-66", "M-2,-66 C14,-82 32,-76 40,-60 C26,-68 12,-67 -2,-66", "M-2,-66 C-10,-86 -26,-90 -38,-84 C-22,-82 -12,-76 -2,-66", "M-2,-66 C6,-86 22,-90 34,-84 C18,-80 8,-76 -2,-66", "M-2,-66 C-20,-66 -26,-54 -26,-44 C-18,-56 -10,-60 -2,-66", "M-2,-66 C16,-66 22,-54 22,-44 C14,-56 6,-60 -2,-66" })
            Fill(d, B("#2A1450"), leaf + " Z");
    }

    static void BigEye(DrawingContext d, double x, double y, string iris)
    {
        Dot(d, Brushes.White, x, y, 7, 8.5, Pn(Ink, 1.6)); Dot(d, B(iris), x, y + 1, 5, 6.5); Dot(d, B(Ink), x, y + 1.5, 2.5, 3.5);
        Dot(d, Brushes.White, x + 2, y - 2.5, 2.2); Dot(d, Brushes.White, x - 2, y + 4, 1.2);
    }

    /// <summary>Chłopak z irokezem, który właśnie nadpisał sobie schowek.</summary>
    static void Spiky(DrawingContext d)
    {
        var o = Pn(Ink, 2);
        Fill(d, B("#FFD23F"), "M-26,2 C-26,-14 -14,-18 0,-18 C14,-18 26,-14 26,2 Z", o); Fill(d, B("#FFFFFF"), "M-7,-18 L0,-9 L7,-18 Z", o);
        Fill(d, B("#FFD9BF"), "M-26,-48 C-26,-28 -14,-16 0,-16 C14,-16 26,-28 26,-48 C26,-68 -26,-68 -26,-48 Z", o);
        Fill(d, B("#2FB8E6"), "M-30,-44 L-38,-62 L-26,-60 L-32,-80 L-16,-70 L-14,-92 L-2,-74 L10,-92 L13,-71 L30,-80 L25,-61 L38,-62 L29,-44 C24,-56 14,-54 10,-60 C4,-52 -6,-52 -10,-59 C-14,-52 -24,-54 -30,-44 Z", o);
        Dot(d, Brushes.White, -11, -41, 8.5, 9, o); Dot(d, Brushes.White, 11, -41, 8.5, 9, o); Dot(d, B(Ink), -10, -41, 2); Dot(d, B(Ink), 10, -41, 2);
        Fill(d, B("#B0263C"), "M-9,-27 C-6,-31 6,-31 9,-27 C9,-19 -9,-19 -9,-27 Z", o); Fill(d, B("#FF8296"), "M-5,-22.5 C-3,-25 3,-25 5,-22.5 C3,-20.5 -3,-20.5 -5,-22.5 Z");
        Fill(d, B("#9BE4FF"), "M29,-52 C35,-44 36,-38 31,-37 C26,-37 26,-44 29,-52 Z", Pn(Ink, 1.4)); // kropla potu
    }

    static void Twintails(DrawingContext d)
    {
        var o = Pn(Ink, 2); var hair = B("#FF5FAE");
        Fill(d, hair, "M-22,-66 C-52,-72 -56,-40 -44,-16 C-42,-26 -36,-22 -34,-12 C-26,-28 -24,-44 -20,-56 Z", o); Fill(d, hair, "M22,-66 C52,-72 56,-40 44,-16 C42,-26 36,-22 34,-12 C26,-28 24,-44 20,-56 Z", o);
        Fill(d, B("#3ED0C0"), "M-24,2 C-24,-12 -12,-17 0,-17 C12,-17 24,-12 24,2 Z", o); Fill(d, B("#FFFFFF"), "M-10,-15 L0,-4 L10,-15 L6,-18 L-6,-18 Z", o);
        Fill(d, B("#FFE0CB"), "M-25,-46 C-25,-28 -13,-15 0,-15 C13,-15 25,-28 25,-46 C25,-66 -25,-66 -25,-46 Z", o);
        Fill(d, hair, "M-28,-42 C-32,-80 32,-80 28,-42 C26,-50 22,-54 17,-57 C16,-51 12,-49 8,-49 C8,-53 7,-56 5,-58 C0,-51 -8,-49 -14,-49 C-13,-53 -14,-55 -15,-57 C-21,-54 -26,-50 -28,-42 Z", o);
        BigEye(d, -11, -38, "#7A4BE0");
        Line(d, Pn(Ink, 2.4), "M4,-37 C8,-43 15,-43 18,-37 M17,-40 L21,-42"); // mrugnięcie
        Dot(d, B("#80FF6F9F"), -18, -28, 4, 2.5); Dot(d, B("#80FF6F9F"), 18, -28, 4, 2.5);
        Fill(d, B("#B0263C"), "M-6,-26 L7,-26 C7,-18 -6,-18 -6,-26 Z", Pn(Ink, 1.6)); Fill(d, B("#FF8296"), "M1,-22 L7,-23 C9,-15 2,-14 1,-22 Z", Pn(Ink, 1.2));
        foreach (int s in new[] { -1, 1 }) { Fill(d, B("#FFD23F"), $"M{s * 22},-66 l-6,-6 l0,12 Z M{s * 22},-66 l6,-6 l0,12 Z", o); }
    }

    static void CoolCat(DrawingContext d)
    {
        var o = Pn(Ink, 2); var fur = B("#FFFFFF");
        Fill(d, B("#FF7A45"), "M-27,2 C-27,-12 -14,-18 0,-18 C14,-18 27,-12 27,2 Z", o);
        foreach (var (x, y) in new[] { (-17, -6), (17, -8), (-9, -1), (10, -2) }) Dot(d, B("#FFE07A"), x, y, 2.6);
        Fill(d, fur, "M-31,-42 L-31,-74 L-15,-62 C-6,-66 6,-66 15,-62 L31,-74 L31,-42 C32,-22 16,-15 0,-15 C-16,-15 -32,-22 -31,-42 Z", o);
        Fill(d, B("#FF9EC0"), "M-27,-52 L-27,-66 L-19,-60 Z M27,-52 L27,-66 L19,-60 Z");
        Fill(d, Down("#2A1238", "#7A2E9A"), "M-27,-49 L-2,-49 C-2,-36 -7,-33 -14,-33 C-22,-33 -27,-38 -27,-49 Z M2,-49 L27,-49 C27,-38 22,-33 14,-33 C7,-33 2,-36 2,-49 Z", o); Line(d, o, "M-3,-48 L3,-48");
        Line(d, Pn("#D0FFFFFF", 2), "M-21,-45 L-17,-39 M8,-45 L12,-39");
        Fill(d, B("#FF6F9F"), "M-3,-30 L3,-30 L0,-27 Z"); Line(d, Pn(Ink, 1.8), "M-9,-25 C-6,-20 -1,-21 0,-26 C1,-21 8,-19 12,-27");
        Line(d, Pn(Ink, 1.3), "M-38,-32 L-24,-29 M-37,-23 L-24,-25 M38,-32 L24,-29 M37,-23 L24,-25");
        Line(d, Pn("#FFD23F", 3.5), "M-17,-14 C-8,-6 8,-6 17,-14"); Dot(d, B("#FFD23F"), 0, -5, 5, 5, Pn(Ink, 1.4)); Text(d, "C", -3, -10, 8, B(Ink), "Segoe UI Black");
    }

    static void Flamingo(DrawingContext d)
    {
        var o = Pn(Ink, 2); var p = B("#FF8FB3");
        Line(d, Pn(Ink, 13), "M-6,4 C-22,-18 12,-28 -4,-54"); Line(d, Pn("#FF8FB3", 9), "M-6,4 C-22,-18 12,-28 -4,-54");
        Dot(d, p, -3, -60, 14, 12.5, o);
        Fill(d, B("#FFF1DE"), "M9,-64 C20,-64 28,-56 24,-44 C20,-50 14,-52 8,-52 Z", o); Fill(d, B(Ink), "M25,-55 C28,-50 26,-46 24,-44 C22,-48 20,-50 17,-51 Z");
        Dot(d, Brushes.White, -6, -63, 5.5, 6, Pn(Ink, 1.5)); Dot(d, Brushes.White, 5, -64, 5, 5.5, Pn(Ink, 1.5)); Dot(d, B(Ink), -8, -62, 1.8); Dot(d, B(Ink), 7, -65, 1.8); // zez
        Line(d, o, "M-8,-71 C-14,-80 -8,-84 -5,-78 C-4,-86 4,-86 2,-77");
    }
}
