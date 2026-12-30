using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using Freeworker;

public static class OrganizerTests
{
    static int checks;

    static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + description);
        checks++;
    }

    static Zone Category(Layout layout, int category)
    {
        return layout.Zones.Single(z => z.CategoryId == category);
    }

    static void TestSync(string dir)
    {
        string a = Path.Combine(dir, "A.LNK");
        string b = Path.Combine(dir, "B.url");
        string doc = Path.Combine(dir, "计划.PDF");
        string media = Path.Combine(dir, "汇报.mp4");
        string archive = Path.Combine(dir, "压缩包.zip");
        string folder = Path.Combine(dir, "目录.docx");
        Directory.CreateDirectory(folder);
        File.WriteAllText(doc, "document contents");
        File.WriteAllText(Path.Combine(folder, "keep.txt"), "visible");
        var items = new List<string> { doc, b, a, a.ToLowerInvariant(), folder, media };
        var layout = new Layout();
        Check(!Organizer.Sync(layout, null) && !Organizer.Sync(layout, new string[0]), "no inputs");
        Check(Organizer.Sync(layout, items), "first scan");
        Check(layout.Zones.Select(z => z.CategoryId).SequenceEqual(new[] {0, 1, 2, 3}), "categories only for non-empty types");
        Check(layout.Zones.All(z => z.Title == DesktopScan.Categories[z.CategoryId]), "category titles");
        Check(Category(layout, 0).Paths.SequenceEqual(new[] { a, b }), "sorted, case-insensitively unique");
        Check(Category(layout, 1).Paths.Single() == doc && Category(layout, 2).Paths.Single() == media, "docs and media");
        Check(Category(layout, 3).Paths.Single() == folder, "directory with document extension");
        Check(layout.Managed.Count == 5 && layout.Managed.Distinct(Organizer.Paths).Count() == 5, "tracking is unique");
        Check(!Organizer.Sync(layout, items), "same scan is idempotent");
        var apps = Category(layout, 0);
        apps.Title = "软件";
        apps.Color = 5;
        apps.Collapsed = true;
        var more = Path.Combine(dir, "More.exe");
        items.Add(more);
        items.Add(archive);
        Check(Organizer.Sync(layout, items), "new extension group and existing group");
        Check(layout.Zones.Count == 5 && Category(layout, 4).Paths.Single() == archive && apps.Paths.Last() == more, "new group exactly once");
        Check(apps.Title == "软件" && apps.Color == 5 && apps.Collapsed, "preserve custom zone details");
        var manual = new Zone { Title = "手动区" };
        layout.Zones.Add(manual);
        Organizer.Pin(layout, manual, new[] { a, a.ToLowerInvariant(), doc, "  ", null });
        Check(manual.Paths.Count == 2 && !apps.Paths.Contains(a) && Category(layout, 1).Paths.Count == 0, "move two to manual zone");
        Check(!layout.Managed.Contains(a) && !layout.Managed.Contains(doc), "manual entries stop being managed");
        Check(!Organizer.Sync(layout, items) && manual.Paths.Count == 2, "no rebound on next scan");
        items.Remove(doc);
        items.Remove(b);
        Check(Organizer.Sync(layout, items) && manual.Paths.Contains(doc) && !apps.Paths.Contains(b), "only automatic stale items removed");
        items.Add(doc);
        Check(!Organizer.Sync(layout, items) && Category(layout, 1).Paths.Count == 0, "manual entry still wins after reappearance");
        Organizer.Unpin(layout, manual, new[] { doc, doc.ToUpperInvariant() });
        Organizer.Unpin(layout, Category(layout, 2), new[] { media });
        Check(layout.Excluded.Count == 2 && !layout.Managed.Contains(media) && manual.Paths.Count == 1, "deduplicated exclusion from both kinds of zone");
        Check(!Organizer.Sync(layout, items) && Category(layout, 1).Paths.Count == 0 && Category(layout, 2).Paths.Count == 0, "removed items stay removed");
        Organizer.Pin(layout, apps, new[] { media.ToUpperInvariant() });
        Check(layout.Excluded.SequenceEqual(new[] { doc }) && !layout.Managed.Contains(media), "pin removes exclusion ignoring case");
        Check(!Organizer.Sync(layout, items) && Category(layout, 2).Paths.Count == 0, "manual move to other category takes precedence");
        var mirror = new Zone { Title = "镜像", Folder = folder };
        layout.Zones.Add(mirror);
        Check(Organizer.Mirror(mirror) && !Organizer.Mirror(manual) && !Organizer.Mirror(new Zone { Folder = " " }), "mirror predicate");
        Organizer.Pin(layout, mirror, new[] { a });
        Organizer.Unpin(layout, mirror, new[] { a });
        Check(manual.Paths.Contains(a) && !layout.Excluded.Contains(a) && mirror.Paths.Count == 0, "no manual edits to a mirror");
        Organizer.StopAuto(layout);
        items.Remove(archive);
        items.Add(b);
        Check(!layout.AutoSort && !Organizer.Sync(layout, items) && !apps.Paths.Contains(b), "stop automatic additions");
        Check(Category(layout, 4).Paths.Contains(archive) && layout.Managed.Contains(archive), "keep current items when stopped");
        layout.AutoSort = true;
        Check(Organizer.Sync(layout, items) && apps.Paths.Contains(b) && !Category(layout, 4).Paths.Contains(archive), "resume in place");
        var store = new LayoutStore(Path.Combine(dir, "state", "layout.json"));
        store.Save(layout);
        string warning;
        var loaded = store.Load(out warning);
        Check(loaded != null && warning == null && !Organizer.Sync(loaded, items), "restart does not lose decisions");
        Check(loaded.Zones.Single(z => z.Id == manual.Id).Paths.Single() == a &&
              loaded.Zones.Single(Organizer.Mirror).Folder == folder && loaded.Excluded.Single() == doc, "manual, mirror and exclusion persist");
        Check(Organizer.Sync(loaded, new string[0]) && loaded.Managed.Count == 0, "empty desktop drops managed items only");
        Check(loaded.Zones.SelectMany(z => z.Paths).Count() == 2 && Category(loaded, 0).Paths.Count == 1, "manual pins in category zones retained");
        Check(File.ReadAllText(doc) == "document contents" && File.ReadAllText(Path.Combine(folder, "keep.txt")) == "visible", "no physical changes");
    }

    static Rect Visible(Zone z)
    {
        return new Rect(z.Left, z.Top, z.Width, z.Collapsed ? 48 : z.Height);
    }

    static void TestGeometry()
    {
        Rect main = new Rect(0, 0, 1920, 1040);
        Rect left = new Rect(-1366, -32, 1366, 728);
        Rect[] screens = { main, left };
        var z = new Zone { Left = -400, Top = -400, Width = 320, Height = 550 };
        Organizer.Clamp(z, screens);
        Check(left.Contains(Visible(z)) && z.Left == -400 && z.Top == left.Top, "secondary display, negative coordinates");
        z.Left = 1900; z.Top = 980; z.Width = 30; z.Height = 20;
        Organizer.Clamp(z, screens);
        Check(main.Contains(Visible(z)) && z.Width >= 244 && z.Height >= 128, "minimum dimensions");
        z.Left = 9999; z.Top = 9999; z.Width = 8000; z.Height = 6000;
        Organizer.Clamp(z, screens);
        Check(Visible(z) == main, "lost screen and oversized zone fit primary");
        z.Left = 30; z.Top = 2000; z.Width = 400; z.Height = 456; z.Collapsed = true;
        Organizer.Clamp(z, screens);
        Check(main.Contains(Visible(z)) && z.Top == main.Bottom - 48 && z.Height == 456, "collapsed uses title height");
        z.Collapsed = false;
        Organizer.Clamp(z, screens);
        Check(main.Contains(Visible(z)) && z.Height == 456, "expanded returns inside work area");
        var saved=Visible(z);
        Organizer.Clamp(z,new Rect[0]);Organizer.Clamp(z,null);
        Check(Visible(z)==saved,"no screen retains last position");
        var edge=Layout.Default();
        Check(!Organizer.Arrange(edge,new Rect(0,0,288,368))&&edge.Zones[1].Top-edge.Zones[0].Top==164,
            "two rows exactly fit at four pixels separation");
        Check(!Organizer.Arrange(new Layout(), main), "empty layout");
        foreach (Rect area in new [] { main, left, new Rect(10, 25, 1024, 700), new Rect(0, 0, 800, 536),
            new Rect(0, 0, 640, 440), new Rect(0, 0, 300, 200), new Rect(0, 0, 210, 120) })
        {
            var l = new Layout();
            int cap = Math.Max(1, (int)((area.Width - 44 + 12) / 256)) *
                      Math.Max(1, (int)((area.Height - 44 + 4) / 164));
            for (int i = 1; i <= cap + 2; i++)
            {
                var fresh = new Zone();
                l.Zones.Add(fresh);
                Organizer.Place(l, fresh, area);
                Check(area.Contains(Visible(fresh)), "place within " + area + " count " + i);
                bool overflow = Organizer.Arrange(l, area);
                Check(overflow == (i > cap), "overflow reported for " + area + " count " + i);
                Check(l.Zones.All(zone => area.Contains(Visible(zone))), "arrangement bounds " + area + " count " + i);
                if (overflow) continue;
                var cells = l.Zones.Select(Visible).ToArray();
                Check(!cells.Where((cell, j) => cells.Skip(j + 1).Any(other => cell.IntersectsWith(other))).Any(), "no overlap " + area + " count " + i);
            }
        }
    }

    public static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        string root = AppDomain.CurrentDomain.BaseDirectory;
        string dir = Path.GetFullPath(Path.Combine(root, "freeworker-arrange-" + Guid.NewGuid().ToString("N")));
        if (!String.Equals(dir, Path.Combine(root, Path.GetFileName(dir)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Test directory must be local.");
        Directory.CreateDirectory(dir);
        try
        {
            TestSync(dir);
            var rules=Layout.Default();
            string dotted=Directory.CreateDirectory(Path.Combine(dir,"data.txt")).FullName;
            var file=Path.Combine(dir,"test.txt");
            rules.Rules[".txt"]=rules.Zones[0].Id;
            rules.Managed.AddRange(new[]{file,file.ToUpperInvariant()});
            Check(Organizer.Sync(rules,new[]{file,file.ToLowerInvariant(),dotted}),"rule and directory");
            Check(rules.Managed.Count==2&&rules.Zones[0].Paths.Single()==file&&Category(rules,3).Paths.Single()==dotted,
                "case-insensitive managed set and directory routing");
            rules.Managed.Add(file.ToUpperInvariant());
            Check(Organizer.Sync(rules,new[]{file,dotted})&&rules.Managed.Count==2,"remove old duplicates");
            Directory.Delete(dotted);
            TestGeometry();
            Console.WriteLine("freeworker organizer tests: " + checks + " passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
