using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Freeworker
{
    internal static class NativeMenu
    {
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)] static extern void SHParseDisplayName(string name,IntPtr ctx,out IntPtr pidl,uint flags,IntPtr attrs);
        [DllImport("shell32.dll",PreserveSig=false)] static extern void SHBindToParent(IntPtr pidl,ref Guid id,[MarshalAs(UnmanagedType.Interface)]out IFolder folder,out IntPtr child);
        [DllImport("user32.dll")]static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll")]static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")]static extern int GetMenuItemCount(IntPtr menu);
        [DllImport("user32.dll")]static extern uint TrackPopupMenuEx(IntPtr menu,uint flags,int x,int y,IntPtr hwnd,IntPtr param);
        [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
        [StructLayout(LayoutKind.Sequential)]struct InvokeInfo{
            public int size,mask;public IntPtr hwnd,verb,args,dir;public int show,hotkey;public IntPtr icon;
        }
        [ComImport,Guid("000214E6-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IFolder{
            void Parse();void EnumObjects();void Bind();void BindStorage();void Compare();void CreateView();void GetAttributes();
            void GetUIObjectOf(IntPtr owner,uint count,ref IntPtr child,ref Guid id,IntPtr reserved,[MarshalAs(UnmanagedType.Interface)]out IMenu menu);
        }
        [ComImport,Guid("000214E4-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IMenu{
            [PreserveSig]int QueryContextMenu(IntPtr menu,uint pos,uint first,uint last,uint flags);
            void InvokeCommand(ref InvokeInfo info);
        }
        [ComImport,Guid("000214F4-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IMenu2{
            void Query();void Invoke();void GetCommandString();[PreserveSig]int HandleMenuMsg(int msg,IntPtr w,IntPtr l);
        }
        [ComImport,Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IMenu3{
            void Query();void Invoke();void GetCommandString();void Handle();[PreserveSig]int HandleMenuMsg2(int msg,IntPtr w,IntPtr l,out IntPtr result);
        }
#if TESTING
        [DllImport("user32.dll")]static extern uint GetMenuState(IntPtr menu,uint pos,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetMenuString(IntPtr menu,uint pos,System.Text.StringBuilder text,int capacity,uint flags);
#endif
        public static bool Show(string path,FrameworkElement at,bool mouse,bool probe=false)
        {
            IntPtr pidl=IntPtr.Zero,menu=IntPtr.Zero,child;
            IFolder parent=null;IMenu cm=null;HwndSourceHook hook=null;HwndSource source=null;
            bool displayed=false;
            try{
                source=PresentationSource.FromVisual(at) as HwndSource;if(source==null)return false;
                IntPtr hwnd=source.Handle;
                SHParseDisplayName(path,IntPtr.Zero,out pidl,0,IntPtr.Zero);
                Guid folderId=typeof(IFolder).GUID,id=typeof(IMenu).GUID;
                SHBindToParent(pidl,ref folderId,out parent,out child);
                parent.GetUIObjectOf(hwnd,1,ref child,ref id,IntPtr.Zero,out cm);
                menu=CreatePopupMenu();if(menu==IntPtr.Zero||cm.QueryContextMenu(menu,0,1,0x7fff,0)<0||GetMenuItemCount(menu)<1)return false;
#if TESTING
                if(probe&&path==SystemItems.Bin){
                    for(uint i=0;i<GetMenuItemCount(menu);i++){
                        var label=new System.Text.StringBuilder(120);GetMenuString(menu,i,label,120,0x400);
                        if(label.ToString().Contains("清空"))Console.WriteLine("Empty command enabled="+((GetMenuState(menu,i,0x400)&3)==0)+" bin full="+Shell.BinFull());
                    }
                }
#endif
                if(probe)return true;
                IMenu3 three=cm as IMenu3;IMenu2 two=cm as IMenu2;
                hook=delegate(IntPtr window,int msg,IntPtr w,IntPtr l,ref bool handled){
                    IntPtr result=IntPtr.Zero;
                    if(msg==0x117||msg==0x120||((msg==0x2b||msg==0x2c)&&w==IntPtr.Zero)){
                        if(three!=null)handled=three.HandleMenuMsg2(msg,w,l,out result)==0;
                        else if(two!=null&&msg!=0x120)handled=two.HandleMenuMsg(msg,w,l)==0;
                    }
                    return result;
                };
                source.AddHook(hook);
                var cursor=System.Windows.Forms.Cursor.Position;
                var pos=mouse?new Point(cursor.X,cursor.Y):at.PointToScreen(new Point(at.ActualWidth/2,at.ActualHeight/2));
                SetForegroundWindow(hwnd);displayed=true;
                uint cmd=TrackPopupMenuEx(menu,0x102,(int)pos.X,(int)pos.Y,hwnd,IntPtr.Zero);
                source.RemoveHook(hook);hook=null;
                if(cmd>0&&cmd<=0x7fff){
                    var info=new InvokeInfo{size=Marshal.SizeOf(typeof(InvokeInfo)),hwnd=hwnd,verb=new IntPtr((int)cmd-1),show=1};
                    cm.InvokeCommand(ref info);
                }
                return true;
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);return displayed;}
            finally{
                if(hook!=null&&source!=null&&!source.IsDisposed)source.RemoveHook(hook);
                if(menu!=IntPtr.Zero)DestroyMenu(menu);
                if(cm!=null)Marshal.ReleaseComObject(cm);
                if(parent!=null)Marshal.ReleaseComObject(parent);
                if(pidl!=IntPtr.Zero)Marshal.FreeCoTaskMem(pidl);
            }
        }
    }
}
