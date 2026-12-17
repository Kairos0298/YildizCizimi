using System.Text;

namespace YildizCizimi;

internal static class Program
{
    private readonly record struct Point(double X, double Y);

    private sealed class BackgroundStar
    {
        public int X { get; init; }
        public int Y { get; init; }
        public int Phase { get; set; }
        public int Speed { get; init; }
    }

    private sealed class ShootingStar
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; init; }
        public double Vy { get; init; }
        public int Life { get; set; }
    }

    private static readonly char[] StarGlyphs = ['.', '+', '*', '*'];
    private static readonly ConsoleColor[] StarColors =
    [
        ConsoleColor.DarkGray,
        ConsoleColor.Gray,
        ConsoleColor.Cyan,
        ConsoleColor.White,
        ConsoleColor.Yellow
    ];

    public static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (Console.IsOutputRedirected || Console.IsInputRedirected)
        {
            RenderStaticFrame(width: 80, height: 24, showBigStar: true);
            return;
        }

        RunInteractiveSky();
    }

    private static void RunInteractiveSky()
    {
        var random = Random.Shared;
        bool showBigStar = true;
        bool previousCursorVisible = OperatingSystem.IsWindows() ? Console.CursorVisible : true;

        try
        {
            Console.CursorVisible = false;
            Console.Clear();

            var (width, height) = GetCanvasSize();
            var stars = CreateBackgroundStars(width, height, random);
            var bigStarPoints = CreateBigStarMask(width, height);
            ShootingStar? shootingStar = null;

            DrawBigStar(bigStarPoints, showBigStar);
            DrawFooter(width, height);

            while (true)
            {
                var (currentWidth, currentHeight) = GetCanvasSize();
                if (currentWidth != width || currentHeight != height)
                {
                    width = currentWidth;
                    height = currentHeight;
                    Console.Clear();
                    stars = CreateBackgroundStars(width, height, random);
                    bigStarPoints = CreateBigStarMask(width, height);
                    shootingStar = null;
                    DrawBigStar(bigStarPoints, showBigStar);
                    DrawFooter(width, height);
                }

                UpdateBackgroundStars(stars, bigStarPoints, showBigStar, random);
                shootingStar = UpdateShootingStar(shootingStar, width, height, bigStarPoints, showBigStar, random);

                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(intercept: true).Key;
                    if (key is ConsoleKey.Q or ConsoleKey.Escape or ConsoleKey.Enter)
                    {
                        break;
                    }

                    if (key == ConsoleKey.Spacebar)
                    {
                        Console.Clear();
                        stars = CreateBackgroundStars(width, height, random);
                        shootingStar = null;
                        DrawBigStar(bigStarPoints, showBigStar);
                        DrawFooter(width, height);
                    }
                    else if (key == ConsoleKey.Y)
                    {
                        showBigStar = !showBigStar;
                        ClearBigStarArea(bigStarPoints);
                        DrawBigStar(bigStarPoints, showBigStar);
                    }
                }

                Thread.Sleep(75);
            }
        }
        finally
        {
            Console.ResetColor();
            Console.CursorVisible = previousCursorVisible;
            Console.Clear();
        }
    }

    private static (int Width, int Height) GetCanvasSize()
    {
        int width = Math.Clamp(Console.WindowWidth, 40, 200);
        int height = Math.Clamp(Console.WindowHeight, 16, 80);
        return (width, height);
    }

    private static List<BackgroundStar> CreateBackgroundStars(int width, int height, Random random)
    {
        int skyHeight = height - 1;
        int count = Math.Max(30, (width * skyHeight) / 22);
        var used = new HashSet<(int, int)>();
        var stars = new List<BackgroundStar>(count);

        for (int i = 0; i < count; i++)
        {
            int x = random.Next(0, width);
            int y = random.Next(0, skyHeight);
            if (!used.Add((x, y)))
            {
                continue;
            }

            stars.Add(new BackgroundStar
            {
                X = x,
                Y = y,
                Phase = random.Next(0, 12),
                Speed = random.Next(1, 3)
            });
        }

        return stars;
    }

    private static HashSet<(int X, int Y)> CreateBigStarMask(int width, int height)
    {
        int skyHeight = height - 1;
        double centerX = width / 2.0;
        double centerY = skyHeight / 2.0;
        double radius = Math.Max(4.0, Math.Min(skyHeight * 0.42, (width / 2.0) * 0.42));
        var polygon = BuildFivePointedStarPolygon(centerX, centerY, radius, aspectX: 2.0);

        var mask = new HashSet<(int X, int Y)>();
        for (int y = 0; y < skyHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (IsPointInPolygon(x + 0.5, y + 0.5, polygon))
                {
                    mask.Add((x, y));
                }
            }
        }

        return mask;
    }

    private static Point[] BuildFivePointedStarPolygon(double centerX, double centerY, double outerRadius, double aspectX)
    {
        // Inner-to-outer radius ratio for a regular 5-pointed star: sin(18°) / sin(54°)
        const double innerRatio = 0.38196601125;
        double innerRadius = outerRadius * innerRatio;
        var vertices = new Point[10];

        for (int i = 0; i < 10; i++)
        {
            double angle = -Math.PI / 2.0 + i * (Math.PI / 5.0);
            double r = (i % 2 == 0) ? outerRadius : innerRadius;
            vertices[i] = new Point(
                centerX + Math.Cos(angle) * r * aspectX,
                centerY + Math.Sin(angle) * r);
        }

        return vertices;
    }

    private static bool IsPointInPolygon(double px, double py, Point[] polygon)
    {
        bool inside = false;
        int j = polygon.Length - 1;

        for (int i = 0; i < polygon.Length; i++)
        {
            bool crossesY = (polygon[i].Y > py) != (polygon[j].Y > py);
            if (crossesY)
            {
                double intersectX = (polygon[j].X - polygon[i].X) * (py - polygon[i].Y)
                    / (polygon[j].Y - polygon[i].Y) + polygon[i].X;
                if (px < intersectX)
                {
                    inside = !inside;
                }
            }

            j = i;
        }

        return inside;
    }

    private static void DrawBigStar(HashSet<(int X, int Y)> bigStarPoints, bool visible)
    {
        if (!visible)
        {
            return;
        }

        foreach (var (x, y) in bigStarPoints)
        {
            bool isEdge = !bigStarPoints.Contains((x - 1, y))
                || !bigStarPoints.Contains((x + 1, y))
                || !bigStarPoints.Contains((x, y - 1))
                || !bigStarPoints.Contains((x, y + 1));

            Console.ForegroundColor = isEdge ? ConsoleColor.Yellow : ConsoleColor.DarkYellow;
            WriteAt(x, y, isEdge ? '*' : '+');
        }
    }

    private static void ClearBigStarArea(HashSet<(int X, int Y)> bigStarPoints)
    {
        foreach (var (x, y) in bigStarPoints)
        {
            WriteAt(x, y, ' ');
        }
    }

    private static void UpdateBackgroundStars(
        List<BackgroundStar> stars,
        HashSet<(int X, int Y)> bigStarPoints,
        bool showBigStar,
        Random random)
    {
        foreach (var star in stars)
        {
            if (showBigStar && bigStarPoints.Contains((star.X, star.Y)))
            {
                continue;
            }

            if (random.Next(0, 4) == 0)
            {
                star.Phase = (star.Phase + star.Speed) % 12;
            }

            int level = star.Phase < 6 ? star.Phase / 2 : (11 - star.Phase) / 2;
            level = Math.Clamp(level, 0, StarGlyphs.Length - 1);

            Console.ForegroundColor = level == 0
                ? StarColors[0]
                : StarColors[Math.Min(level + 1, StarColors.Length - 1)];

            WriteAt(star.X, star.Y, StarGlyphs[level]);
        }
    }

    private static ShootingStar? UpdateShootingStar(
        ShootingStar? current,
        int width,
        int height,
        HashSet<(int X, int Y)> bigStarPoints,
        bool showBigStar,
        Random random)
    {
        int skyHeight = height - 1;

        if (current is not null)
        {
            EraseIfClear(current.X, current.Y, width, skyHeight, bigStarPoints, showBigStar);
            EraseIfClear(current.X - current.Vx, current.Y - current.Vy, width, skyHeight, bigStarPoints, showBigStar);

            current.X += current.Vx;
            current.Y += current.Vy;
            current.Life--;

            if (current.Life <= 0 || current.X < 0 || current.X >= width || current.Y < 0 || current.Y >= skyHeight)
            {
                return null;
            }

            int tx = (int)Math.Round(current.X - current.Vx);
            int ty = (int)Math.Round(current.Y - current.Vy);
            if (IsDrawable(tx, ty, width, skyHeight, bigStarPoints, showBigStar))
            {
                Console.ForegroundColor = ConsoleColor.DarkCyan;
                WriteAt(tx, ty, '-');
            }

            int hx = (int)Math.Round(current.X);
            int hy = (int)Math.Round(current.Y);
            if (IsDrawable(hx, hy, width, skyHeight, bigStarPoints, showBigStar))
            {
                Console.ForegroundColor = ConsoleColor.White;
                WriteAt(hx, hy, '*');
            }

            return current;
        }

        if (random.Next(0, 22) == 0 && width > 20 && skyHeight > 8)
        {
            return new ShootingStar
            {
                X = random.Next(2, width / 2),
                Y = random.Next(1, Math.Max(2, skyHeight / 3)),
                Vx = 1.6,
                Vy = 0.45,
                Life = random.Next(10, 18)
            };
        }

        return null;
    }

    private static void EraseIfClear(
        double x,
        double y,
        int width,
        int skyHeight,
        HashSet<(int X, int Y)> bigStarPoints,
        bool showBigStar)
    {
        int ix = (int)Math.Round(x);
        int iy = (int)Math.Round(y);
        if (IsDrawable(ix, iy, width, skyHeight, bigStarPoints, showBigStar))
        {
            WriteAt(ix, iy, ' ');
        }
    }

    private static bool IsDrawable(
        int x,
        int y,
        int width,
        int skyHeight,
        HashSet<(int X, int Y)> bigStarPoints,
        bool showBigStar)
    {
        return x >= 0 && x < width && y >= 0 && y < skyHeight
            && (!showBigStar || !bigStarPoints.Contains((x, y)));
    }

    private static void DrawFooter(int width, int height)
    {
        const string text = " [Space] Yeni Gökyüzü  |  [Y] Büyük Yıldız Aç/Kapa  |  [Q / Esc] Çıkış ";
        string clipped = text.Length >= width ? text[..width] : text.PadRight(width);
        Console.ForegroundColor = ConsoleColor.DarkGray;
        WriteAt(0, height - 1, clipped);
    }

    private static void WriteAt(int x, int y, char ch)
    {
        Console.SetCursorPosition(x, y);
        Console.Write(ch);
    }

    private static void WriteAt(int x, int y, string text)
    {
        Console.SetCursorPosition(x, y);
        Console.Write(text);
    }

    private static void RenderStaticFrame(int width, int height, bool showBigStar)
    {
        var random = new Random(42);
        int skyHeight = height - 1;
        var buffer = new char[skyHeight, width];

        for (int y = 0; y < skyHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                buffer[y, x] = ' ';
            }
        }

        foreach (var star in CreateBackgroundStars(width, height, random))
        {
            buffer[star.Y, star.X] = StarGlyphs[random.Next(StarGlyphs.Length)];
        }

        if (showBigStar)
        {
            var bigStar = CreateBigStarMask(width, height);
            foreach (var (x, y) in bigStar)
            {
                bool isEdge = !bigStar.Contains((x - 1, y))
                    || !bigStar.Contains((x + 1, y))
                    || !bigStar.Contains((x, y - 1))
                    || !bigStar.Contains((x, y + 1));
                buffer[y, x] = isEdge ? '*' : '+';
            }
        }

        var sb = new StringBuilder(width * skyHeight + skyHeight);
        for (int y = 0; y < skyHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                sb.Append(buffer[y, x]);
            }

            sb.AppendLine();
        }

        Console.Write(sb.ToString());
    }
}
