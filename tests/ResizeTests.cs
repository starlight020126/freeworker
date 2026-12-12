using System;
using System.Windows;
using Freeworker;

public static class ResizeTests
{
    static int checks;

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++;
    }

    static void TestHandles(Rect area, Rect start)
    {
        double[] deltas = { -5000, -47.5, 0, 30.25, 5000 };
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        foreach (double dx in deltas)
        foreach (double dy in deltas)
        {
            Rect r = ResizeBounds.Compute(start, area, x, y, dx, dy);
            Check(area.Contains(r), "Outside work area");
            Check(r.Width >= Math.Min(244, area.Width) && r.Height >= Math.Min(160, area.Height),
                  "Smaller than the available minimum");
            Check(x < 0 ? r.Right == start.Right : r.Left == start.Left, "Opposite horizontal edge moved");
            Check(y < 0 ? r.Bottom == start.Bottom : r.Top == start.Top, "Opposite vertical edge moved");
            double wMax = x < 0 ? start.Right - area.Left : area.Right - start.Left;
            double hMax = y < 0 ? start.Bottom - area.Top : area.Bottom - start.Top;
            double w = x == 0 ? start.Width : Math.Min(wMax, Math.Max(244, start.Width + x * dx));
            double h = y == 0 ? start.Height : Math.Min(hMax, Math.Max(160, start.Height + y * dy));
            Check(r.Width == w && r.Height == h, "Unexpected size for handle " + x + "," + y);
        }
    }

    public static int Main()
    {
        try
        {
            var area = new Rect(0, 32, 1920, 1008);
            var start = new Rect(400, 256, 380, 280);
            TestHandles(area, start);
            TestHandles(new Rect(-1600, -720, 1600, 900), new Rect(-1200.5, -450.25, 410.5, 250.5));
            TestHandles(area, new Rect(0, 32, 244, 160));
            TestHandles(area, area);
            TestHandles(new Rect(-220, 45, 220, 780), new Rect(-220, 112, 220, 290));
            TestHandles(new Rect(35, -148, 600, 148), new Rect(70, -148, 410, 148));
            var small = new Rect(-230, -140, 230, 140);
            TestHandles(small, small);
            Check(ResizeBounds.Compute(start, area, -1, -1, 15, 24) == new Rect(415, 280, 365, 256),
                "Top left inward movement");
            Check(ResizeBounds.Compute(start, area, 1, -1, 3200, 2000) == new Rect(400, 376, 1520, 160),
                "Independent edge limits");
            Check(ResizeBounds.Compute(start, area, 1, -1, 0, 0) == start, "Returning to drag origin");
            Console.WriteLine("freeworker resize tests: " + checks + " passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
