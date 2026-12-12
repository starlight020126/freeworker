using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Freeworker
{
    // One shared, frozen vector scene. UniformToFill keeps the sun circular.
    internal static class WallpaperSample
    {
        static readonly Rect Frame = new Rect(0, 0, 642, 156);
        static readonly Brush Scene = Paint();

        public static FrameworkElement Create()
        {
            return new Border { Background = Scene, CornerRadius = new CornerRadius(13), IsHitTestVisible = false };
        }

        static Color Tint(string hex)
        {
            return (Color)ColorConverter.ConvertFromString("#" + hex);
        }
        static SolidColorBrush Ink(string hex) { return new SolidColorBrush(Tint(hex)); }

        static LinearGradientBrush Fade(bool horizontal, params string[] colors)
        {
            var fill = new LinearGradientBrush { StartPoint = new Point(0, 0),
                EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1) };
            for (int i = 0; i < colors.Length; i++)
                fill.GradientStops.Add(new GradientStop(Tint(colors[i]), i / (colors.Length - 1.0)));
            return fill;
        }

        static void Shape(DrawingContext dc, Brush fill, string path)
        {
            dc.DrawGeometry(fill, null, Geometry.Parse(path));
        }

        static void Pine(DrawingContext dc, double x, double y, double height, Brush ink, Random random)
        {
            double w = height * (.123 + .058 * random.NextDouble());
            var tree = new StreamGeometry();
            using (var p = tree.Open())
            {
                p.BeginFigure(new Point(x, y - height), true, true);
                for (int j = 1; j <= 9; j++)
                {
                    double side = w * j / 9;
                    double cy = y - height * (1 - j * .101);
                    p.LineTo(new Point(x + side * (.75 + .4 * random.NextDouble()), cy), false, false);
                    p.LineTo(new Point(x + side * .5, cy - height * .027), false, false);
                }
                p.LineTo(new Point(x + w * .11, y), false, false);
                p.LineTo(new Point(x - w * .11, y), false, false);
                for (int j = 9; j >= 1; j--)
                {
                    double side = w * j / 9;
                    double cy = y - height * (1 - j * .101);
                    p.LineTo(new Point(x - side * .5, cy - height * .031), false, false);
                    p.LineTo(new Point(x - side * (.75 + .4 * random.NextDouble()), cy), false, false);
                }
            }
            dc.DrawGeometry(ink, null, tree);
        }

        static Brush Paint()
        {
            var sky = new DrawingGroup();
            using (var dc = sky.Open())
            {
                var random = new Random(478);
                dc.PushClip(new RectangleGeometry(Frame));
                dc.DrawRectangle(Fade(false, "46409B", "8870C8", "DD86AF", "FFAB89", "FFE5AA"), null, Frame);
                var light = new RadialGradientBrush { Center = new Point(.477, .495), GradientOrigin = new Point(.477, .495),
                    RadiusX = .345, RadiusY = .73 };
                light.GradientStops.Add(new GradientStop(Tint("FFFBA9"), 0));
                light.GradientStops.Add(new GradientStop(Tint("E6FFAC72"), .24));
                light.GradientStops.Add(new GradientStop(Tint("60FD89A6"), .62));
                light.GradientStops.Add(new GradientStop(Tint("00F29FBB"), 1));
                dc.DrawRectangle(light, null, Frame);
                var stars = Ink("BCFFF7EC");
                for (int i = 0; i < 58; i++)
                {
                    double r = .2 + random.NextDouble() * .6;
                    dc.DrawEllipse(stars, null, new Point(random.NextDouble() * 642,
                        Math.Pow(random.NextDouble(), 1.4) * 40), r, r);
                }
                Shape(dc, Ink("50FFD0C5"), "M103,34 Q141,29 175,34 Q198,30 222,36 L292,39 L162,37 Z " +
                    "M337,49 L393,45 Q413,39 435,42 Q448,38 478,42 L506,44 Z M265,22 L308,21 L354,24 Z");
                Shape(dc, Ink("7EFFE1B8"), "M213,56 C248,53 252,55 265,58 L293,60 L190,59 Z " +
                    "M310,58 L344,55 L360,56 L412,52 L388,56 Z");

                // Amber disc and a thin belt of illuminated haze.
                var sun = new Point(306, 76);
                dc.DrawEllipse(Ink("2CFFF7BF"), null, sun, 25, 25);
                dc.DrawEllipse(Fade(false, "FFFEE7", "FFF1AC"), null, sun, 19, 19);
                Shape(dc, Ink("99FFDC99"), "M237,82 L291,79 L303,81 Z M311,73 L357,70 L393,73 Z");

                // Distant ridges, a snow-lit western face and overlapping foothills.
                Shape(dc, Fade(true, "664498", "C9679D", "FFB181", "996DC2", "514699"),
                    "M0,51 L101,53 L154,71 L174,64 L194,73 L225,56 L244,70 L254,71 L270,81 L278,80 " +
                    "L299,92 L312,89 L320,90 L338,84 L358,69 L373,73 L409,45 L441,65 L520,40 L642,58 V130 H0 Z");
                Shape(dc, Fade(true, "594698", "965397", "E9898B", "7853AD", "443987"),
                    "M0,42 L47,68 L91,40 L142,78 L175,58 L207,72 L226,81 L242,75 L269,92 " +
                    "L281,94 L306,103 L331,94 L353,75 L388,49 L407,58 L421,56 L459,72 " +
                    "L494,44 L522,32 L540,39 L596,19 L642,48 V131 H0 Z");
                Shape(dc, Ink("7BFFC59B"), "M388,49 L381,63 L371,65 L373,70 L350,81 L356,77 L337,90 Z " +
                    "M242,75 L269,92 L254,87 L247,82 L249,85 Z M522,32 L510,48 L512,43 L481,59 L494,44 Z");
                Shape(dc, Fade(true, "212361", "524491", "AC699F", "4E438E", "372A7B"),
                    "M0,64 L39,62 L73,52 L139,70 L159,78 L188,74 L221,85 L238,93 L246,94 L273,105 " +
                    "L298,110 L324,105 L371,93 L390,83 L403,84 L444,63 L479,67 L524,57 L568,61 L642,44 V122 H0 Z");
                Shape(dc, Fade(true, "1B2259", "433D83", "7B5999", "393574", "1F215B"),
                    "M0,80 L139,70 Q176,69 216,95 L236,100 L265,110 L292,114 L337,111 Q355,106 367,106 " +
                    "L410,89 L440,87 L469,72 L512,81 L612,60 L642,59 V120 H0 Z");

                // Lake with small interrupted bands of reflected sunlight.
                dc.DrawRectangle(Fade(false, "FFBC95", "B67DAE", "6460A0", "494583"), null, new Rect(0, 115, 642, 41));
                var glint = Ink("ECFFF1B3");
                for (int i = 0; i < 44; i++)
                {
                    double t = random.NextDouble();
                    double x = 306 + (random.NextDouble() - .5) * (17 + t * 49);
                    dc.DrawEllipse(glint, null, new Point(x, 115 + t * 41), 1 + random.NextDouble() * 8, .24 + .38 * random.NextDouble());
                }
                var dusk = Ink("403776");
                Shape(dc, dusk, "M0,78 L156,64 Q204,80 227,101 L258,111 L280,115 H0 Z " +
                    "M329,116 L372,107 L411,90 L473,86 L527,66 L642,65 V118 Z");
                var near = Ink("282453");
                Shape(dc, near, "M0,69 L116,87 L170,77 L222,95 L257,118 L287,125 L0,134 Z " +
                    "M345,133 L371,125 L403,107 L472,93 L527,73 L642,53 V144 Z");
                var shadow = Ink("161937");
                Shape(dc, shadow, "M0,62 L77,87 L123,95 L147,92 L219,124 L256,135 L293,156 H0 Z " +
                    "M330,156 L366,139 L422,126 L501,101 L535,96 L554,95 L642,72 V156 Z");
                for (int i = 0; i < 42; i++)
                {
                    double x = 148 + i * 3;
                    double baseline = 100 + (x - 148) * .405;
                    Pine(dc, x, baseline, (12 + 45 * random.NextDouble()) * (1 - i / 53.0), shadow, random);
                    Pine(dc, 644 - i * 5, 84 + i * 1.1, 17 + 50 * random.NextDouble(), shadow, random);
                }
                Pine(dc, 236, 134, 63, shadow, random);
                Pine(dc, 255, 142, 38, shadow, random);
                Pine(dc, 264, 145, 24, shadow, random);
                Pine(dc, 355, 151, 38, shadow, random);
                Pine(dc, 374, 144, 57, shadow, random);

                var shade = Fade(true, "E817173D", "CE211D4A", "BA282259", "002C2151");
                shade.GradientStops[2].Offset = .717;
                shade.EndPoint = new Point(.45, 0);
                dc.DrawRectangle(shade, null, Frame);
                dc.Pop();
            }
            var brush = new DrawingBrush(sky) { ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = Frame, Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center };
            brush.Freeze();
            return brush;
        }
    }
}
