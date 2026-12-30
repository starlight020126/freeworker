using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Freeworker
{
    // Only these two virtual folders can be rendered or opened as shell items.
    public static class SystemItems
    {
        public const string Bin = "::{645FF040-5081-101B-9F08-00AA002F954E}";
        public const string Computer = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";

        public static bool Is(string path) { return Label(path) != null; }

        public static string Label(string path)
        {
            if (String.Equals(path, Bin, StringComparison.OrdinalIgnoreCase)) return "回收站";
            if (String.Equals(path, Computer, StringComparison.OrdinalIgnoreCase)) return "此电脑";
            return null;
        }

        public static List<string> Desktop()
        {
            var items = new List<string> { Bin };
            // The individual icon preference is independent of the temporary
            // "Show desktop icons" switch. Never create or change registry keys.
            const string key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\";
            int? hide = Read(Registry.CurrentUser, key + "NewStartPanel")
                     ?? Read(Registry.CurrentUser, key + "ClassicStartMenu")
                     ?? Read(Registry.LocalMachine, key + "NewStartPanel");
            if (hide == 0) items.Add(Computer);
            return items;
        }

        static int? Read(RegistryKey hive, string subkey)
        {
            try
            {
                using (RegistryKey key = hive.OpenSubKey(subkey, false))
                    return key == null ? null : key.GetValue(Computer.Substring(2)) as int?;
            }
            catch(UnauthorizedAccessException err){Diag.Write("SystemItems",err);return null; }
            catch(System.Security.SecurityException err){Diag.Write("SystemItems",err);return null; }
            catch(System.IO.IOException err){Diag.Write("SystemItems",err);return null; }
        }
    }
}
