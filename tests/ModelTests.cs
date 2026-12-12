using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Freeworker;

public static class ModelTests
{
    static int checks;

    static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + description);
        checks++;
    }

    static void TestNormalize(string dir)
    {
        var layout = Layout.Default();
        Check(layout.AutoSort && layout.Opacity == 15 && layout.HoverOpacity==100 && !layout.FadeContents && layout.IconSize == 40 && !layout.Locked && !layout.Hidden, "defaults");
        var first = layout.Zones[0];
        var second = layout.Zones[1];
        Check(first.Title == "常用工具" && second.Title == "工作资料" && first.Paths.Count == 0, "default zones");
        string offline = Path.Combine(dir, "离线资料.pdf");
        Check(first.Add(new [] { offline, offline.ToUpperInvariant(), "", null }) == 1, "distinct pins");
        Check(first.Add(new [] { offline }) == 0, "add twice");
        Check(first.Remove(offline.ToUpperInvariant()) && !first.Remove(offline), "case insensitive remove");
        first.Paths = new List<string> { offline, null, offline, "" };
        first.Title = "  ";
        first.Left = Double.NaN;
        first.Top = -500;
        first.Width = -1;
        first.Height = Double.PositiveInfinity;
        first.CategoryId = 7;
        first.Color = 9;
        second.Id = first.Id;
        second.Folder = dir + "\\";
        second.Paths.Add(offline);
        second.CategoryId = 2;
        layout.Opacity = -10;
        layout.HoverOpacity=180;
        layout.IconSize = 0;
        layout.Zones.Add(null);
        layout.Excluded = null;
        layout.Managed.AddRange(new [] { offline, offline.ToUpperInvariant(), " " });
        layout.Normalize();
        Check(layout.Opacity == 0 && layout.HoverOpacity==100 && layout.IconSize == 40, "invalid visual preferences");
        Check(layout.Zones.Count == 2 && first.Id != second.Id && first.Title.Length > 0, "zone identity");
        Check(first.Left == 36 && first.Top == -500 && first.Width > 0 && first.Height == 280, "bounds and negative screen coordinates");
        Check(first.CategoryId == -1 && first.Color == 0, "invalid category and color");
        Check(first.Paths.Count == 1 && first.Paths[0] == offline, "keep missing paths");
        Check(second.CategoryId == -1 && second.Folder == dir && second.Paths.Count == 0, "folder precedence");
        Check(second.Add(new[] { offline }) == 0 && second.Paths.Count == 0, "folder cannot take manual pins");
        Check(layout.Excluded.Count == 0 && layout.Managed.Count == 1, "tracking state");
        Check(DesktopScan.Label("D:\\") == "D:\\", "drive root");
    }

    static void TestStore(string dir)
    {
        string file = Path.Combine(dir, "freeworker", "layout.json");
        var store = new LayoutStore(file);
        string warning;
        Check(store.Load(out warning) == null && warning == null, "first run");
        var layout = Layout.Default();
        layout.Locked = layout.Hidden = true;
        layout.AutoSort = false;
        layout.Opacity = 96;
        layout.HoverOpacity=72;layout.FadeContents=true;
        layout.IconSize = 48;
        layout.Zones[0].Title = "中文与 Unicode 🧡";
        layout.Zones[0].Left = -120.5;
        layout.Zones[0].Collapsed = true;
        layout.Zones[0].CategoryId = 3;
        layout.Zones[0].Paths.Add(Path.Combine(dir, "工作.lnk"));
        layout.Zones[1].Folder = Path.Combine(dir, "不存在的文件夹");
        layout.Managed.Add(layout.Zones[0].Paths[0]);
        layout.Excluded.Add(Path.Combine(dir, "忽略.exe"));
        store.Save(layout);
        var result = new LayoutStore(file).Load(out warning);
        Check(result != null && warning == null, "round trip " + warning);
        Check(result.Locked && result.Hidden && !result.AutoSort && result.Opacity == 96 && result.IconSize == 48, "preferences");
        Check(result.HoverOpacity==72 && result.FadeContents, "wallpaper preferences");
        Check(result.Zones[0].Title == layout.Zones[0].Title && result.Zones[0].Id == layout.Zones[0].Id, "Unicode and ID");
        Check(result.Zones[0].Left == -120.5 && result.Zones[0].Collapsed && result.Zones[0].CategoryId == 3, "zone fields");
        Check(result.Zones[1].Folder == layout.Zones[1].Folder && result.Zones[0].Paths.Count == 1, "folder references");
        Check(result.Managed[0] == layout.Managed[0] && result.Excluded[0] == layout.Excluded[0], "tracking persisted");
        layout.Zones[0].Title = "第二次";
        store.Save(layout);
        layout.Zones[0].Title = "第三次";
        store.Save(layout);
        Check(File.Exists(file + ".bak"), "saved backup");
        string backupText = File.ReadAllText(file + ".bak");
        File.WriteAllText(file, "{bad json");
        result = store.Load(out warning);
        Check(result != null && warning != null && result.Zones[0].Title == "第二次", "restored last good backup");
        store.Save(result);
        Check(File.ReadAllText(file + ".bak") == backupText, "recovery keeps good backup");
        string[] damaged = Directory.GetFiles(Path.GetDirectoryName(file), "*.corrupt-*");
        Check(damaged.Length == 1 && File.ReadAllText(damaged[0]) == "{bad json", "preserved damaged primary");
        Check(Directory.GetFiles(Path.GetDirectoryName(file), "*.tmp").Length == 0, "no temporary files");
        File.Delete(file);
        Check(store.Load(out warning) != null && warning != null, "missing primary");
        File.WriteAllText(file, "{}");
        File.WriteAllText(file + ".bak", "null");
        Check(store.Load(out warning) == null && warning != null, "corrupt primary and backup");
        File.WriteAllText(file, "{\"Zones\":[{\"Title\":\"历史配置\"}]}");
        result = store.Load(out warning);
        Check(result.AutoSort && result.IconSize == 40 && result.Zones[0].CategoryId == -1, "field defaults when upgrading");
        store.Save(new Layout());
        Check(store.Load(out warning).Zones.Count == 0 && warning == null, "empty layout");
    }

    static void TestFolder(string dir)
    {
        string folder = Path.Combine(dir, "镜像");
        string sub = Path.Combine(folder, "文件夹.jpg");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(sub, "nested.txt"), "nested");
        string visible = Path.Combine(folder, "资料.PDF");
        File.WriteAllText(visible, "visible");
        File.WriteAllText(Path.Combine(folder, "desktop.ini"), "ignored");
        string hidden = Path.Combine(folder, "hidden.txt");
        File.WriteAllText(hidden, "hidden");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        List<string> list = DesktopScan.FolderFiles(folder);
        Check(list.Count == 2 && list.Contains(sub) && list.Contains(visible), "visible, first-level items only");
        Check(DesktopScan.FolderFiles(Path.Combine(dir, "missing")).Count == 0, "offline folder");
        Check(DesktopScan.Category(sub) == 3 && DesktopScan.Category(visible) == 1, "real directory and document");
        Check(DesktopScan.Category("应用.LNK") == 0 && DesktopScan.Category("截图.WebP") == 2 &&
              DesktopScan.Category("视频.MKV") == 2 && DesktopScan.Category("其他.zip") == 4, "extensions");
        Check(DesktopScan.Label("站点.UrL") == "站点" && DesktopScan.Label("工具.1.lNk") == "工具.1" &&
              DesktopScan.Label(visible) == "资料.PDF" && DesktopScan.Label(sub + "\\") == "文件夹.jpg", "labels");
        Check(File.ReadAllText(visible) == "visible", "source file untouched");
    }

    public static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "freeworker-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            TestNormalize(dir);
            TestStore(dir);
            TestFolder(dir);
            Console.WriteLine("freeworker model tests: " + checks + " passed.");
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
