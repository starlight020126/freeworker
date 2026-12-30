using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Freeworker
{
    // All paths are references. A disconnected drive is not a reason to forget a pin.
    public class Zone
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Title = "新分区";
        public int Color;
        public double Left = 36, Top = 36, Width = 380, Height = 280;
        public bool Collapsed;
        public List<string> Paths = new List<string>();
        public string Folder = "";
        public int CategoryId = -1;
        public int IconSizeOverride;

        internal int EffectiveIconSize(Layout settings)
        {
            return IconSizeOverride==0?settings.IconSize:IconSizeOverride;
        }

        public int Add(IEnumerable<string> paths)
        {
            if (paths == null || !String.IsNullOrWhiteSpace(Folder)) return 0;
            if (Paths == null) Paths = new List<string>();
            var known = new HashSet<string>(Paths, StringComparer.OrdinalIgnoreCase);
            int count = 0;
            foreach (string raw in paths)
            {
                string path = CleanPath(raw);
                if (path != null && known.Add(path))
                {
                    Paths.Add(path);
                    count++;
                }
            }
            return count;
        }

        public bool Remove(string path)
        {
            string value = CleanPath(path);
            return Paths != null && value != null &&
                Paths.RemoveAll(p => String.Equals(value, p, StringComparison.OrdinalIgnoreCase)) > 0;
        }

        internal static string CleanPath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return null;
            path = path.Trim();
            // Virtual shell objects are not filesystem paths. Keep only known IDs.
            if (path.StartsWith("::", StringComparison.Ordinal))
                return SystemItems.Is(path) ? path : null;
            if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
            // A drive root such as D:\ must not become D: (a drive-relative path).
            string root;
            try {root=Path.GetPathRoot(path);}
            catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
            catch(PathTooLongException){return null;}
            return path.Length > root.Length ? path.TrimEnd('\\', '/') : path;
        }

        internal static List<string> CleanPaths(List<string> paths)
        {
            if (paths == null) return new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n = 0;
            for (int i = 0; i < paths.Count; i++)
            {
                string p = CleanPath(paths[i]);
                if (p == null || !seen.Add(p)) continue;
                if (i != n || paths[i] != p) paths[n] = p;
                n++;
            }
            if (n < paths.Count) paths.RemoveRange(n, paths.Count - n);
            return paths;
        }

        static double Bounded(double value, double min, double max, double fallback)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return fallback;
            return Math.Max(min, Math.Min(max, value));
        }

        internal void Normalize(HashSet<string> ids)
        {
            if (String.IsNullOrWhiteSpace(Id) || Id.Length > 128 || !ids.Add(Id))
            {
                Id = Guid.NewGuid().ToString("N");
                ids.Add(Id);
            }
            Title = String.IsNullOrWhiteSpace(Title) ? "新分区" :
                Title.Trim().Replace('\r', ' ').Replace('\n', ' ');
            if (Color < 0 || Color > 5) Color = 0;
            if (IconSizeOverride < 24 || IconSizeOverride > 64 || IconSizeOverride % 8 != 0) IconSizeOverride = 0;
            Left = Bounded(Left, -100000, 100000, 36);
            Top = Bounded(Top, -100000, 100000, 36);
            Width = Bounded(Width, 180, 32768, 380);
            Height = Bounded(Height, 100, 32768, 280);
            Folder = CleanPath(Folder) ?? "";
            if (CategoryId < -1 || CategoryId >= DesktopScan.Categories.Length || Folder.Length > 0) CategoryId = -1;
            Paths = CleanPaths(Paths);
            if (Folder.Length > 0 && Paths.Count != 0) Paths.Clear();
        }
    }

    public class Layout
    {
        public List<Zone> Zones = new List<Zone>();
        public bool Locked;
        public bool Hidden;
        public bool Snap=true, DrawZone=true;
        public int BarHeight=48;
        public int Opacity = 15;
        public int HoverOpacity = 100;
        public string ChineseFont="", LatinFont="", TitleChinese="", TitleLatin="";
        public bool FadeContents=true;
        public int IconSize = 40;
        public bool AutoSort = true;
        public bool GroupNew=false;
        public bool PerMonitorUnits;
        public bool DoubleHide=true;
        public int Roundness=4,HeadingSize=16,Spacing=0,FadeMs=300;
        public string TintColor="";
        public Dictionary<string,string> Rules=new Dictionary<string,string>();
        public bool AutoCheck=true;
        public string CheckedDay,SkipRelease;
        public bool OnlyZones = true;
        public List<string> Excluded = new List<string>();
        public List<string> Managed = new List<string>();

        public static Layout Default()
        {
            var layout = new Layout();
            layout.Zones.Add(new Zone { Title = "常用工具", Color = 0 });
            layout.Zones.Add(new Zone { Title = "工作资料", Color = 1, Left = 432 });
            return layout;
        }

        internal static bool ValidTint(string tint){
            return tint!=null&&tint.Length==7&&System.Text.RegularExpressions.Regex.IsMatch(tint,"^#[a-fA-F0-9]{6}$");
        }
        public void Normalize()
        {
            if(Rules==null)Rules=new Dictionary<string,string>();
            Roundness=Math.Max(0,Math.Min(16,Roundness));
            HeadingSize=Math.Max(12,Math.Min(22,HeadingSize));
            Spacing=Math.Max(0,Math.Min(24,Spacing));
            FadeMs=Math.Max(0,Math.Min(600,FadeMs));
            if(!ValidTint(TintColor))TintColor="";
            BarHeight=Math.Max(32,Math.Min(60,BarHeight));
            Opacity = Math.Max(0, Math.Min(100, Opacity));
            HoverOpacity = Math.Max(0, Math.Min(100, HoverOpacity));
            if (IconSize != 32 && IconSize != 40 && IconSize != 48) IconSize = 40;
            if (Zones == null) Zones = new List<Zone>();
            Zones.RemoveAll(z => z == null);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Zone zone in Zones) zone.Normalize(ids);
            Managed = Zone.CleanPaths(Managed);
            Excluded = Zone.CleanPaths(Excluded);
        }
    }

    public class LayoutStore
    {
        readonly string file;
        readonly string backup;
        readonly JavaScriptSerializer json = new JavaScriptSerializer {
            MaxJsonLength = 16 * 1024 * 1024, RecursionLimit = 32
        };
        readonly UTF8Encoding utf8 = new UTF8Encoding(false, true);
        bool badPrimary;

        public LayoutStore(string file)
        {
            this.file = Path.GetFullPath(file);
            backup = this.file + ".bak";
        }

        Layout Read(string name)
        {
            if (new FileInfo(name).Length > json.MaxJsonLength * 4L)
                throw new InvalidDataException("布局文件过大");
            var data = json.DeserializeObject(File.ReadAllText(name, utf8)) as IDictionary<string, object>;
            object zones;
            if (data == null || !data.TryGetValue("Zones", out zones) || !(zones is object[]))
                throw new InvalidDataException("布局文件中缺少分区列表");
            Layout layout = json.ConvertToType<Layout>(data);
            layout.Normalize();
            return layout;
        }

        public Layout Load(out string warning)
        {
            warning = null;
            badPrimary = false;
            if (File.Exists(file))
            {
                try { return Read(file); }
                catch (Exception ex)
                {
                    Diag.Write("Layout.Load",ex);badPrimary = true;
                    warning = "无法读取布局文件。" + ex.Message;
                }
            }
            if (File.Exists(backup))
            {
                try
                {
                    Layout recovered = Read(backup);
                    warning = (warning ?? "未找到布局文件。") + " 已从上一次备份恢复。";
                    return recovered;
                }
                catch (Exception ex) { Diag.Write("Layout.Backup",ex);warning = (warning ?? "") + "无法读取备份。" + ex.Message; }
            }
            return null;
        }

        public void Save(Layout layout)
        {
            if (layout == null) throw new ArgumentNullException("layout");
            layout.Normalize();
            byte[] bytes = utf8.GetBytes(json.Serialize(layout));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // Never replace a good .bak with a file that previously failed to load.
                if (File.Exists(file))
                {
                    string old = badPrimary ? file + ".corrupt-" + Guid.NewGuid().ToString("N") : backup;
                    File.Replace(temp, file, old, true);
                }
                else File.Move(temp, file);
                badPrimary = false;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch(IOException err){Diag.Write("Model",err);}
                catch(UnauthorizedAccessException err){Diag.Write("Model",err);}
            }
        }
    }

    public static class DesktopScan
    {
        public static readonly string[] Categories = {
            "快捷方式与程序", "文档", "图片与影音", "文件夹", "其他", "系统"
        };

        static readonly HashSet<string> Apps = Extensions(".lnk .url .exe .appref-ms .msc .com .cmd .bat .msi .msix .appx .website .scf .pif");
        static readonly HashSet<string> Docs = Extensions(
            ".txt .rtf .pdf .doc .docx .docm .dot .dotx .xls .xlsx .xlsm .xlsb .csv .tsv .ppt .pptx .pptm .pps .ppsx .potx " +
            ".wps .wpt .dps .dpt .et .ett .ofd .caj .odt .ods .odp .epub .mobi .one .vsd .vsdx .md .tex .xps");
        static readonly HashSet<string> Media = Extensions(
            ".jpg .jpeg .jpe .jfif .png .apng .tif .tiff .bmp .gif .ico .svg .webp .heic .heif .avif .raw .dng .psd .cr2 .nef .arw " +
            ".mp3 .wav .aac .wma .flac .ogg .m4a .ape .amr .opus .mid .mp4 .mov .webm .mkv .mpeg .mpg .avi .wmv .m4v .flv .ts .m2ts .rmvb .3gp");

        static HashSet<string> Extensions(string value)
        {
            return new HashSet<string>(value.Split(' '), StringComparer.OrdinalIgnoreCase);
        }

        public static int Category(string path)
        {
            path = Zone.CleanPath(path);
            if (path == null) return 4;
            if (SystemItems.Is(path)) return 5;
            if (Directory.Exists(path)) return 3;
            string ext = Path.GetExtension(path);
            if (Apps.Contains(ext)) return 0;
            if (Docs.Contains(ext)) return 1;
            if (Media.Contains(ext)) return 2;
            return 4;
        }

        public static string Label(string path)
        {
            path = Zone.CleanPath(path);
            if (path == null) return "";
            if (SystemItems.Is(path)) return SystemItems.Label(path);
            string name = Path.GetFileName(path);
            if (String.IsNullOrEmpty(name)) return path;
            string ext = Path.GetExtension(name);
            if ((ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".url", StringComparison.OrdinalIgnoreCase)) && name.Length > ext.Length)
                return Path.GetFileNameWithoutExtension(name);
            return name;
        }

        public static List<string> FolderFiles(string folder)
        {
            return TryRead(folder) ?? new List<string>();
        }

        // A failed enumeration is not an empty directory.
        public static List<string> TryRead(string folder)
        {
            var paths = new List<string>();
            if (String.IsNullOrWhiteSpace(folder)) return null;
            try
            {
                foreach (FileSystemInfo item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    if ((item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 ||
                        item.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                        item.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;
                    paths.Add(item.FullName);
                }
            }
            catch(IOException err){Diag.Write("Model",err);return null; }
            catch(UnauthorizedAccessException err){Diag.Write("Model",err);return null; }
            catch(System.Security.SecurityException err){Diag.Write("Model",err);return null; }
            catch(ArgumentException err){Diag.Write("Model",err);return null; }
            catch(NotSupportedException err){Diag.Write("Model",err);return null; }
            paths.Sort(StringComparer.CurrentCultureIgnoreCase);
            return paths;
        }

        public static List<string> Files()
        {
            string personal = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            var result = TryRead(personal);
            if (result == null) return null;
            if (!String.IsNullOrEmpty(common) && !String.Equals(common, personal, StringComparison.OrdinalIgnoreCase))
            {
                var shared = TryRead(common);
                if(shared == null) return null;
                result.AddRange(shared);
            }
            result.AddRange(SystemItems.Desktop());
            return result;
        }
    }
}
