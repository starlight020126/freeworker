using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
namespace Freeworker {
    internal static class Scenery {
        internal static string[] Names={"暮色群峰","月照松海","晨雾沙丘"};
        static readonly Brush[] cache=new Brush[3];
        static Color C(string v){return (Color)ColorConverter.ConvertFromString("#"+v);}
        static Brush B(string v){return new SolidColorBrush(C(v));}
        static Brush Sky(string a,string b,string c){
            var g=new LinearGradientBrush(C(a),C(c),90);g.GradientStops.Add(new GradientStop(C(b),.45));return g;
        }
        internal static Brush Art(int n){
            if(cache[n]!=null)return cache[n];
            string[][] palettes={new[]{"24244D","CF7893","FFCD92","B96D80","875477","50365F","292347","171832"},
                new[]{"07132D","166482","94E3D8","428EA1","286880","174468","0F294B","08192E"},
                new[]{"628DA7","F9DAC1","FFF2C9","F9C48D","E6A072","C77754","984739","512D36"}};
            var p=palettes[n];var d=new DrawingGroup();var rng=new Random(763+n);
            using(var c=d.Open()){
                c.PushClip(new RectangleGeometry(new Rect(0,0,1600,900)));
                c.DrawRectangle(Sky(p[0],p[1],p[2]),null,new Rect(0,0,1600,650));
                if(n!=2)for(int i=0;i<210;i++){
                    double r=rng.NextDouble()*1.4;
                    c.DrawEllipse(B("88FFFFFF"),null,new Point(rng.Next(1600),rng.Next(300)),r,r);
                }
                double sx=n==0?610:n==1?1050:510,sy=n==1?210:340;
                var center=new Point(sx,sy);
                c.DrawEllipse(new RadialGradientBrush(C("BAFFF0C0"),C("00FFF0C0")),null,center,260,260);
                c.DrawEllipse(B(n==1?"E7FFFA":"FFF4CE"),null,center,64,64);
                for(int j=0;j<5;j++){
                    var g=new StreamGeometry();
                    using(var a=g.Open()){
                        a.BeginFigure(new Point(-10,910),true,true);
                        double drift=0;
                        for(int x=-10;x<=1610;x+=5){
                            drift=drift*.95+(rng.NextDouble()-.5)*18;
                            double y=430+j*93+67*Math.Sin(x*.005+j*1.7)+31*Math.Cos(x*.009+j);
                            if(n!=2)y+=drift+15*Math.Sin(x*.038+j);
                            if(n==1&&j>=2){
                                double h=rng.Next(7,25)*(j-1);
                                for(int k=0;k<4;k++){
                                    double wide=h*(.14-.028*k);
                                    a.LineTo(new Point(x-wide,y-h*k*.22),true,false);
                                    a.LineTo(new Point(x,y-h*(k*.22+.38)),true,false);
                                    a.LineTo(new Point(x+wide,y-h*k*.22),true,false);
                                }
                            }
                            a.LineTo(new Point(x,y),true,false);
                        }
                        a.LineTo(new Point(1610,910),true,false);
                    }
                    g.Freeze();c.DrawGeometry(new LinearGradientBrush(C(p[3+j]),C(p[Math.Min(7,4+j)]),75),null,g);
                }
                if(n!=1)for(int i=0;i<7;i++){
                    double x=sx+105+rng.Next(180),y=sy-105+rng.Next(92),w=rng.Next(5,15);
                    var pen=new Pen(B("AA342C42"),1.6);
                    c.DrawLine(pen,new Point(x-w,y-4),new Point(x,y+1));c.DrawLine(pen,new Point(x,y+1),new Point(x+w,y-5));
                }
                c.Pop();
            }
            d.Freeze();var brush=new DrawingBrush(d){Stretch=Stretch.UniformToFill};brush.Freeze();return cache[n]=brush;
        }
        public static void Save(int n,string file){
            var v=new DrawingVisual();using(var c=v.RenderOpen())c.DrawRectangle(Art(n),null,new Rect(0,0,3840,2160));
            var b=new RenderTargetBitmap(3840,2160,96,96,PixelFormats.Pbgra32);b.Render(v);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));
            using(var f=File.Create(file))enc.Save(f);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool SystemParametersInfo(uint action,uint param,string path,uint flags);
        internal static void Preview(Window owner,int n){
            var w=new Window{Owner=owner,Title=Names[n]+" · 4K",Width=Math.Min(790,SystemParameters.WorkArea.Width),Height=Math.Min(542,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=Ui.Font};
            var body=new DockPanel();
            Action<bool> save=apply=>{
                try{
                    string path;
                    if(apply){
                        if(MessageBox.Show(w,"将替换 Windows 静态壁纸。动态壁纸运行时可能遮住它。继续应用吗？","设置壁纸",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                        var dir=Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"freeworker","Wallpapers"));
                        path=Path.Combine(dir.FullName,Names[n]+".png");
                    }else{
                        var dlg=new Microsoft.Win32.SaveFileDialog{FileName=Names[n]+".png",Filter="PNG|*.png"};
                        if(dlg.ShowDialog(w)!=true)return;path=dlg.FileName;
                    }
                    Save(n,path);
                    if(apply&&!SystemParametersInfo(20,0,path,3))throw new System.ComponentModel.Win32Exception();
                    w.Close();
                }catch(Exception ex){MessageBox.Show(w,ex.Message);}
            };
            var buttons=Ui.Row(Ui.Btn("关闭",()=>w.Close()),Ui.Btn("另存为 PNG",()=>save(false)),Ui.MainBtn("设为桌面壁纸",()=>save(true))).Center().Margin(10);
            DockPanel.SetDock(buttons,Dock.Bottom);body.Children.Add(buttons);
            body.Children.Add(new Border{Background=Art(n)});w.Content=body;w.ShowDialog();
        }
        public static UIElement Gallery(Window owner){
            var grid=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=3};
            for(int i=0;i<3;i++){
                int n=i;
                var card=new Border{Background=Art(i),CornerRadius=new CornerRadius(8),Height=106,Margin=new Thickness(3),Cursor=System.Windows.Input.Cursors.Hand,ToolTip="预览 · "+Names[i]};
                var name=Ui.Text(Names[i]+"   ›",13,"White",true);name.Margin=new Thickness(12);name.VerticalAlignment=VerticalAlignment.Bottom;card.Child=name;
                card.MouseLeftButtonUp+=delegate{Preview(owner,n);};grid.Children.Add(card);
            }
            return grid;
        }
    }
}
