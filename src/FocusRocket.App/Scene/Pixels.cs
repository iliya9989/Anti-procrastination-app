namespace FocusRocket.App.Scene;

/// <summary>A small picture made of whole pixels, later enlarged without smoothing. Colours are 0xAARRGGBB.</summary>
public sealed class Canvas(int width, int height)
{
    public readonly int Width = width, Height = height;
    public readonly uint[] Data = new uint[width * height];

    public void Set(double x, double y, uint colour)
    {
        int X = Pixels.Round(x), Y = Pixels.Round(y);
        if (X >= 0 && Y >= 0 && X < Width && Y < Height) Data[Y * Width + X] = colour;
    }

    public void CopyFrom(Canvas other) => other.Data.CopyTo(Data, 0);
}

public sealed record Sprite(int Width, int Height, uint[] Data);

/// <summary>
/// The pixel engine of the mockup (design/mockup/src/engine.js), carried over one to one:
/// a test compares its pictures with the original.
/// </summary>
static class Pixels
{
    const int TextureWidth = 512, TextureHeight = 256;
    static readonly double[] Bayer = [.. new[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }.Select(v => (v + .5) / 16)];

    public static uint Rgb(string hex) => 0xFF000000 | Convert.ToUInt32(hex[1..], 16);
    public static uint[] Ramp(string colours) => [.. colours.Split(' ').Select(Rgb)];
    public static int Round(double v) => (int)Math.Floor(v + .5);
    public static double Dither(int x, int y) => Bayer[(y & 3) << 2 | x & 3];

    public static double Hash(int x, int y, int z)
    {
        unchecked
        {
            int n = x * 374761393 + y * 668265263 + z * 1440662683;
            n = (n ^ (int)((uint)n >> 13)) * 1274126177;
            return (uint)(n ^ (int)((uint)n >> 16)) / 4294967296.0;
        }
    }

    static double Mix(double a, double b, double t) => a + (b - a) * t;
    static double Ease(double t) => t * t * (3 - 2 * t);

    public static double Noise(double x, double y, double z)
    {
        int X = (int)Math.Floor(x), Y = (int)Math.Floor(y), Z = (int)Math.Floor(z);
        double u = Ease(x - X), v = Ease(y - Y);
        double Layer(int k) => Mix(Mix(Hash(X, Y, Z + k), Hash(X + 1, Y, Z + k), u), Mix(Hash(X, Y + 1, Z + k), Hash(X + 1, Y + 1, Z + k), u), v);
        return Mix(Layer(0), Layer(1), Ease(z - Z));
    }

    public static double Clouds(double x, double y, double z, int octaves)
    {
        double a = 1, s = 0, n = 0;
        for (int i = 0; i < octaves; i++) { s += a * Noise(x, y, z); n += a; a *= .5; x = x * 2 + 7.3; y = y * 2 + 1.7; z = z * 2 + 4.1; }
        return s / n;
    }

    public static uint Pick(uint[] ramp, double f, int x, int y, double d = 1) => ramp[Math.Clamp((int)Math.Floor(f * (ramp.Length - 1) + .5 + (Dither(x, y) - .5) * d), 0, ramp.Length - 1)];

    // ---- planets ----

    /// <summary>What lies on every point of a ball: which colours and how much lighter or darker.</summary>
    public sealed class Surface
    {
        public readonly byte[] Material = new byte[TextureWidth * TextureHeight];
        public readonly float[] Shift = new float[TextureWidth * TextureHeight];

        public Surface(Func<double, double, double, double, (int material, double shift)> at)
        {
            Parallel.For(0, TextureHeight, v =>
            {
                double a = (v + .5) / TextureHeight * Math.PI - Math.PI / 2;
                for (int u = 0; u < TextureWidth; u++)
                {
                    double o = (double)u / TextureWidth * 2 * Math.PI;
                    var (m, s) = at(Math.Cos(a) * Math.Sin(o), Math.Sin(a), Math.Cos(a) * Math.Cos(o), a);
                    Material[v * TextureWidth + u] = (byte)m; Shift[v * TextureWidth + u] = (float)s;
                }
            });
        }
    }

    public static Surface Earth(double seed) => new((x, y, z, a) =>
    {
        double h = Clouds(x * 1.7 + seed, y * 1.7, z * 1.7, 5), dry = Clouds(x * 2.5, y * 2.5 + seed, z * 2.5, 3), ice = Math.Abs(a) + (h - .5) * .5;
        return ice > 1.22 ? (3, .08) : h > .525 ? (dry > .52 || Math.Abs(a) < .25 && dry > .46 ? 2 : 1, (h - .56) * 1.2) : (0, h > .49 ? .1 : 0);
    });

    public static Surface Cloudy(double seed) => new((x, y, z, _) => { double d = Clouds(x * 2.1, y * 4.6 + seed, z * 2.1, 5) - .575; return (d > 0 ? 1 : 0, d * 2.2 - .16); });

    public static Surface Craters(int seed, int count = 46, double big = .3, double sea = .54)
    {
        var c = Enumerable.Range(0, count).Select(i =>
        {
            double y = Hash(i, seed, 1) * 2 - 1, o = Hash(i, seed, 2) * 6.283, q = Math.Sqrt(1 - y * y);
            return (x: q * Math.Sin(o), y, z: q * Math.Cos(o), r: .07 + Math.Pow(Hash(i, seed, 3), 3) * big);
        }).ToArray();
        return new((x, y, z, _) =>
        {
            double s = Clouds(x * 1.4 + seed, y * 1.4, z * 1.4, 4) > sea ? -.17 : 0;
            foreach (var k in c) { double d = Math.Acos(Math.Clamp(x * k.x + y * k.y + z * k.z, -1, 1)) / k.r; if (d < .72) s = -.2; else if (d < 1.08) s = .15; }
            return (0, s);
        });
    }

    /// <summary>A lit ball that can turn. Everything that does not depend on the turn is counted once.</summary>
    public sealed class Planet
    {
        readonly record struct Point(int X, int Y, float U, int Row, float Light);
        readonly Point[] _points;
        readonly uint[][] _ramps; readonly uint[]? _cloudRamp; readonly Surface _map; readonly Surface? _clouds; readonly double _dither, _gain;

        public Planet(int radius, double[] light, Surface map, uint[][] ramps, Surface? clouds = null, uint[]? cloudRamp = null, double tilt = 0, double pitch = 0, double dither = 1, double gain = 1)
        {
            (_map, _ramps, _clouds, _cloudRamp, _dither, _gain) = (map, ramps, clouds, cloudRamp, dither, gain);
            double L = Math.Sqrt(light.Sum(v => v * v)), ct = Math.Cos(tilt), st = Math.Sin(tilt), cp = Math.Cos(pitch), sp = Math.Sin(pitch);
            var p = new List<Point>();
            for (int y = -radius; y <= radius; y++) for (int x = -radius; x <= radius; x++)
            {
                double nx = x / (radius + .5), ny = y / (radius + .5), q = nx * nx + ny * ny;
                if (q >= 1) continue;
                double nz = Math.Sqrt(1 - q), l = (nx * light[0] + ny * light[1] + nz * light[2]) / L, ax = nx * ct + ny * st, a0 = ny * ct - nx * st, ay = a0 * cp + nz * sp, az = nz * cp - a0 * sp;
                p.Add(new(x, y, (float)((Math.Atan2(ax, az) / 6.28319 + 1) * TextureWidth), Math.Min(TextureHeight - 1, (int)Math.Floor((Math.Asin(Math.Clamp(ay, -1, 1)) / Math.PI + .5) * TextureHeight)) * TextureWidth, (float)l));
            }
            _points = [.. p];
        }

        public void Draw(Canvas b, int cx, int cy, double turn = 0, double cloudTurn = 0)
        {
            foreach (var p in _points)
            {
                int x = cx + p.X, y = cy + p.Y;
                if (x < 0 || y < 0 || x >= b.Width || y >= b.Height) continue;
                int k = p.Row + ((int)Math.Floor(p.U + turn) & TextureWidth - 1), q = p.Row + ((int)Math.Floor(p.U + cloudTurn) & TextureWidth - 1);
                double l = p.Light;
                b.Data[y * b.Width + x] = _clouds is not null && _clouds.Material[q] != 0
                    ? Pick(_cloudRamp!, l * _gain + _clouds.Shift[q], x, y, _dither)
                    : Pick(_ramps[_map.Material[k]], l * _gain + (l > 0 ? _map.Shift[k] : 0), x, y, _dither);
            }
        }
    }

    /// <summary>A soft glow around a ball, stronger on the lit side.</summary>
    public static void Halo(Canvas b, int cx, int cy, int radius, int glow, double[] light, uint[] ramp)
    {
        double L = Math.Sqrt(light[0] * light[0] + light[1] * light[1]);
        for (int y = Math.Max(0, cy - radius - glow); y < Math.Min(b.Height, cy + radius + glow); y++) for (int x = Math.Max(0, cx - radius - glow); x < Math.Min(b.Width, cx + radius + glow); x++)
        {
            double X = x - cx, Y = y - cy, d = Math.Sqrt(X * X + Y * Y);
            if (d <= radius + .5 || d > radius + glow) continue;
            double s = .55 + .45 * (X * light[0] + Y * light[1]) / d / L, f = (1 - (d - radius) / glow) * s;
            int k = (int)Math.Floor(f * ramp.Length + (Dither(x, y) - .5));
            if (k > 0) b.Set(x, y, ramp[Math.Min(k, ramp.Length) - 1]);
        }
    }

    // ---- stars, sprites, fire ----

    public readonly record struct Star(double X, double Y, double Z, double Phase);
    public static Star[] Stars(int count, int w, int h, int seed) => [.. Enumerable.Range(0, count).Select(i => new Star(Hash(i, seed, 1) * w, Hash(i, seed, 2) * h, Hash(i, seed, 3), Hash(i, seed, 4) * 6.283))];

    public static void DrawStars(Canvas b, Star[] stars, double t, uint[] r, double dx, double dy, double streak = 0)
    {
        foreach (var s in stars)
        {
            double v = .3 + s.Z * s.Z * 1.4, x = ((s.X + dx * v) % b.Width + b.Width) % b.Width, y = ((s.Y + dy * v) % b.Height + b.Height) % b.Height;
            int k = Math.Clamp((int)Math.Floor(s.Z * r.Length + Math.Sin(t * 1.7 + s.Phase) * .8), 0, r.Length - 1);
            for (int i = 0; i <= streak * v; i++) b.Set(x - Math.Sign(dx) * i, y - Math.Sign(dy) * i, r[Math.Max(0, k - (i >> 1))]);
            if (s.Z <= .955 || streak != 0) continue;
            uint c = r[Math.Max(0, k - 2)];
            b.Set(x - 1, y, c); b.Set(x + 1, y, c); b.Set(x, y - 1, c); b.Set(x, y + 1, c);
        }
    }

    public static Sprite FromRows(string[] rows, Dictionary<char, uint> palette)
    {
        int w = rows[0].Length;
        var d = new uint[w * rows.Length];
        for (int y = 0; y < rows.Length; y++) for (int x = 0; x < w; x++) if (rows[y][x] != '.') d[y * w + x] = palette[rows[y][x]];
        return new(w, rows.Length, d);
    }

    public static Sprite Mirror(Sprite s) { var d = new uint[s.Data.Length]; for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) d[y * s.Width + s.Width - 1 - x] = s.Data[y * s.Width + x]; return s with { Data = d }; }
    public static Sprite Turn(Sprite s) { var d = new uint[s.Data.Length]; for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) d[x * s.Height + s.Height - 1 - y] = s.Data[y * s.Width + x]; return new(s.Height, s.Width, d); }
    public static void Put(Canvas b, Sprite s, double x, double y) { int X = Round(x), Y = Round(y); for (int j = 0; j < s.Height; j++) for (int i = 0; i < s.Width; i++) { uint c = s.Data[j * s.Width + i]; if (c != 0) b.Set(X + i, Y + j, c); } }

    /// <summary>Fire from (x, y) along (ux, uy); the colours go from the hot core outwards.</summary>
    public static void Flame(Canvas b, double x, double y, int ux, int uy, double length, double width, double t, uint[] cols)
    {
        int T = (int)Math.Floor(t * 14);
        for (int i = 0; i < length; i++)
        {
            double q = i / length, j = Noise(i * .45, T * .73, 3), hw = width * Math.Pow(1 - q, .7) * (.7 + .6 * j);
            for (int k = (int)Math.Ceiling(-hw); k <= hw; k++)
            {
                double c = q * .95 + Math.Abs(k) / (hw + .5) * .45 + (Hash(i, k + 50, T) - .5) * .3;
                if (c < 1.12) b.Set(x + ux * i - uy * k, y + uy * i + ux * k, cols[c < .3 ? 0 : c < .58 ? 1 : c < .86 ? 2 : 3]);
            }
        }
    }

    public static (double X, double Y) Curve((double X, double Y) p, (double X, double Y) c, (double X, double Y) q, double t) =>
        ((1 - t) * (1 - t) * p.X + 2 * (1 - t) * t * c.X + t * t * q.X, (1 - t) * (1 - t) * p.Y + 2 * (1 - t) * t * c.Y + t * t * q.Y);
}
