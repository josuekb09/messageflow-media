using System.Windows;
using System.Windows.Media;

namespace MessageFlow.App.ProjectionThemes;

/// <summary>A biblical line-art drawing, drawn in code in a 100 x 100 box.</summary>
public sealed record ThemeMotif(string Id, string NameKey, Geometry Geometry);

/// <summary>
/// Original line-art motifs (olive branch, dove, wheat, cross, open book, light rays, scroll,
/// vine and grapes, morning star). They are only strokes, drawn at low opacity in the margins.
/// </summary>
public static class ThemeMotifs
{
    public static IReadOnlyList<ThemeMotif> All { get; } =
    [
        new("olive", "Motif_Olive", Freeze(OliveBranch())),
        new("dove", "Motif_Dove", Freeze(Dove())),
        new("wheat", "Motif_Wheat", Freeze(Wheat())),
        new("cross", "Motif_Cross", Freeze(Geometry.Parse("M50,6 L50,94 M27,30 L73,30 M44,94 L56,94"))),
        new("book", "Motif_Book", Freeze(OpenBook())),
        new("rays", "Motif_Rays", Freeze(LightRays())),
        new("scroll", "Motif_Scroll", Freeze(Scroll())),
        new("vine", "Motif_Vine", Freeze(VineAndGrapes())),
        new("star", "Motif_Star", Freeze(MorningStar()))
    ];

    public static ThemeMotif? Find(string? id) =>
        All.FirstOrDefault(motif => string.Equals(motif.Id, id, StringComparison.OrdinalIgnoreCase));

    private static Geometry Freeze(Geometry geometry)
    {
        geometry.Freeze();
        return geometry;
    }

    /// <summary>An almond-shaped leaf from <paramref name="start"/> pointing at <paramref name="angle"/> degrees.</summary>
    private static void Leaf(StreamGeometryContext context, Point start, double angle, double length, double width)
    {
        var radians = angle * Math.PI / 180;
        var direction = new Vector(Math.Cos(radians), Math.Sin(radians));
        var normal = new Vector(-direction.Y, direction.X);
        var tip = start + (direction * length);
        var middle = start + (direction * (length * 0.5));
        context.BeginFigure(start, false, true);
        context.QuadraticBezierTo(middle + (normal * width), tip, true, true);
        context.QuadraticBezierTo(middle - (normal * width), start, true, true);
        context.BeginFigure(start, false, false);
        context.LineTo(start + (direction * (length * 0.8)), true, false);
    }

    private static void Circle(StreamGeometryContext context, Point centre, double radius)
    {
        context.BeginFigure(new Point(centre.X + radius, centre.Y), false, true);
        context.ArcTo(new Point(centre.X - radius, centre.Y), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
        context.ArcTo(new Point(centre.X + radius, centre.Y), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
    }

    private static Point Bezier(Point p0, Point p1, Point p2, Point p3, double t)
    {
        var u = 1 - t;
        return new Point(
            (u * u * u * p0.X) + (3 * u * u * t * p1.X) + (3 * u * t * t * p2.X) + (t * t * t * p3.X),
            (u * u * u * p0.Y) + (3 * u * u * t * p1.Y) + (3 * u * t * t * p2.Y) + (t * t * t * p3.Y));
    }

    private static Geometry OliveBranch()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        Point p0 = new(10, 90), p1 = new(34, 70), p2 = new(56, 40), p3 = new(90, 12);
        context.BeginFigure(p0, false, false);
        context.BezierTo(p1, p2, p3, true, true);
        for (var i = 1; i <= 8; i++)
        {
            var t = 0.1 + (i * 0.1);
            var at = Bezier(p0, p1, p2, p3, t);
            var next = Bezier(p0, p1, p2, p3, Math.Min(1, t + 0.01));
            var heading = Math.Atan2(next.Y - at.Y, next.X - at.X) * 180 / Math.PI;
            var side = i % 2 == 0 ? 1 : -1;
            Leaf(context, at, heading + (side * 42), 15 - (i * 0.6), 4.2);
        }

        Circle(context, Bezier(p0, p1, p2, p3, 0.38) + new Vector(6, 7), 3.2);
        Circle(context, Bezier(p0, p1, p2, p3, 0.62) + new Vector(-7, -5), 3.2);
        return geometry;
    }

    private static Geometry Wheat()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var root = new Point(50, 96);
        foreach (var top in new[] { new Point(30, 18), new Point(50, 8), new Point(70, 18) })
        {
            context.BeginFigure(root, false, false);
            context.QuadraticBezierTo(new Point((root.X + top.X) / 2, 60), top, true, true);
            var heading = Math.Atan2(top.Y - 60, top.X - ((root.X + top.X) / 2)) * 180 / Math.PI;
            var direction = new Vector(Math.Cos(heading * Math.PI / 180), Math.Sin(heading * Math.PI / 180));
            for (var i = 0; i < 5; i++)
            {
                var grain = top - (direction * (4 + (i * 6.5)));
                Leaf(context, grain, heading - 28, 8.5, 2.6);
                Leaf(context, grain, heading + 28, 8.5, 2.6);
            }

            context.BeginFigure(top, false, false);
            context.LineTo(top + (direction * 9), true, false);
        }

        return geometry;
    }

    private static Geometry Dove()
    {
        var geometry = Geometry.Parse(
            "M16,60 C28,51 44,49 56,53 C64,55 70,53 76,47 C80,43 86,43 90,45 C86,47 84,49 82,53 " +
            "C78,61 68,67 55,67 C41,67 29,65 16,60 Z " +
            "M44,53 C45,39 53,25 69,13 C66,27 64,40 61,53 " +
            "M51,53 C55,41 62,31 74,24 " +
            "M16,60 L5,55 M17,61 L7,64 M20,63 L11,70 " +
            "M90,45 C94,47 96,51 96,56 M96,52 C99,50 100,47 99,44 M95,56 C98,57 99,60 98,63");
        var group = new GeometryGroup();
        group.Children.Add(geometry);
        group.Children.Add(new EllipseGeometry(new Point(82, 46.5), 0.9, 0.9));
        return group;
    }

    private static Geometry OpenBook() =>
        Geometry.Parse(
            "M8,30 C24,21 40,21 50,30 C60,21 76,21 92,30 L92,80 C76,71 60,71 50,80 C40,71 24,71 8,80 Z M50,30 L50,80 " +
            "M16,38 C25,33 35,33 43,37 M16,47 C25,42 35,42 43,46 M16,56 C25,51 35,51 43,55 M16,65 C25,60 35,60 43,64 " +
            "M57,37 C65,33 75,33 84,38 M57,46 C65,42 75,42 84,47 M57,55 C65,51 75,51 84,56 M57,64 C65,60 75,60 84,65");

    private static Geometry LightRays()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var centre = new Point(50, 92);
        context.BeginFigure(new Point(34, 92), false, false);
        context.ArcTo(new Point(66, 92), new Size(16, 16), 0, false, SweepDirection.Clockwise, true, true);
        context.BeginFigure(new Point(4, 92), false, false);
        context.LineTo(new Point(96, 92), true, false);
        for (var angle = 190; angle <= 350; angle += 20)
        {
            var radians = angle * Math.PI / 180;
            var direction = new Vector(Math.Cos(radians), Math.Sin(radians));
            var outer = angle % 40 == 30 ? 74 : 56;
            context.BeginFigure(centre + (direction * 22), false, false);
            context.LineTo(centre + (direction * outer), true, false);
        }

        return geometry;
    }

    private static Geometry Scroll() =>
        Geometry.Parse(
            "M20,12 C13,12 13,25 20,25 L80,25 C87,25 87,12 80,12 Z M20,25 C24,25 24,18 20,18 " +
            "M24,25 L24,79 M76,25 L76,79 " +
            "M20,79 C13,79 13,92 20,92 L80,92 C87,92 87,79 80,79 Z M80,79 C76,79 76,86 80,86 " +
            "M32,37 L68,37 M32,46 L68,46 M32,55 L62,55 M32,64 L66,64");

    private static Geometry VineAndGrapes()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(6, 22), false, false);
        context.BezierTo(new Point(26, 8), new Point(46, 30), new Point(66, 18), true, true);
        context.BezierTo(new Point(78, 11), new Point(90, 14), new Point(94, 24), true, true);
        context.BeginFigure(new Point(28, 16), false, false);
        context.BezierTo(new Point(25, 7), new Point(36, 4), new Point(37, 10), true, true);
        context.BezierTo(new Point(38, 15), new Point(33, 15), new Point(33, 12), true, true);
        context.BeginFigure(new Point(52, 22), false, false);
        context.LineTo(new Point(52, 30), true, false);
        var rows = new[] { 4, 3, 2, 1 };
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row]; column++)
            {
                var x = 52 - ((rows[row] - 1) * 5.2) + (column * 10.4);
                Circle(context, new Point(x, 36 + (row * 9)), 4.8);
            }
        }

        // A vine leaf with three lobes.
        context.BeginFigure(new Point(74, 20), false, true);
        context.BezierTo(new Point(70, 30), new Point(74, 36), new Point(80, 40), true, true);
        context.BezierTo(new Point(84, 34), new Point(90, 36), new Point(92, 30), true, true);
        context.BezierTo(new Point(88, 26), new Point(92, 20), new Point(88, 16), true, true);
        context.BezierTo(new Point(82, 18), new Point(78, 14), new Point(74, 20), true, true);
        context.BeginFigure(new Point(74, 20), false, false);
        context.LineTo(new Point(84, 30), true, false);
        return geometry;
    }

    private static Geometry MorningStar()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var centre = new Point(50, 50);
        for (var i = 0; i < 16; i++)
        {
            var angle = (i * 22.5 - 90) * Math.PI / 180;
            var radius = i % 4 == 0 ? 46 : i % 2 == 0 ? 24 : 9;
            var point = centre + new Vector(Math.Cos(angle) * radius, Math.Sin(angle) * radius);
            if (i == 0)
            {
                context.BeginFigure(point, false, true);
            }
            else
            {
                context.LineTo(point, true, true);
            }
        }

        Circle(context, centre, 3);
        return geometry;
    }
}
