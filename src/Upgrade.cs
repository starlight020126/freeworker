using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
namespace Freeworker {
    internal sealed class ReleaseInfo {
        public string tag_name{get;set;} public string body{get;set;}
        public bool draft{get;set;} public bool prerelease{get;set;}
        public Asset[] assets{get;set;}
        public sealed class Asset { public long id{get;set;} public string name{get;set;} public string digest{get;set;} public long size{get;set;} }
    }
    internal sealed class Upgrade {
        public const string Repo="https://github.com/starlight020126/freeworker";
        const string Api="https://api.github.com/repos/starlight020126/freeworker/releases/latest";
        public static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
        public Version Version;
        public string Notes,Digest,Stage;
        public long Size,AssetId;
        public static Upgrade Parse(string json){
            var r=new JavaScriptSerializer().Deserialize<ReleaseInfo>(json);
            if(r==null||r.draft||r.prerelease||!Regex.IsMatch(r.tag_name??"",@"^v[0-9]+\.[0-9]+\.[0-9]+\z"))throw new InvalidDataException("正式版信息无效");
            var v=new Version(r.tag_name.Substring(1));
            if(v<=Current)return null;
            var a=r.assets==null?null:r.assets.SingleOrDefault(x=>x.name=="freeworker.exe");
            if(a==null||a.size<1||a.size>67108864||!Regex.IsMatch(a.digest??"",@"^sha256:[a-fA-F0-9]{64}\z"))throw new InvalidDataException("缺少有效的安装文件或 SHA-256 校验值");
            return new Upgrade{Version=v,Notes=r.body??"",Size=a.size,AssetId=a.id,Digest=a.digest.Substring(7)};
        }
        static void Fetch(string url,Stream output,long limit){
            for(int i=0;i<5;i++){
                var req=(HttpWebRequest)WebRequest.Create(url);
                req.UserAgent="freeworker/"+Current.ToString(3);
                if(url.Contains("/releases/assets/"))req.Accept="application/octet-stream";
                req.Timeout=16000;req.ReadWriteTimeout=30000;req.AllowAutoRedirect=false;
                using(var res=(HttpWebResponse)req.GetResponse()){
                    if((int)res.StatusCode>=300&&(int)res.StatusCode<400){
                        var next=new Uri(req.RequestUri,res.Headers["Location"]);
                        if(next.Scheme!="https"||!next.IsDefaultPort||next.UserInfo!=""||
                           !(next.Host=="github.com"||next.Host=="release-assets.githubusercontent.com"||next.Host=="objects.githubusercontent.com"))
                            throw new InvalidDataException("下载地址异常");
                        url=next.AbsoluteUri;continue;
                    }
                    if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>limit)throw new InvalidDataException("下载响应异常");
                    using(var input=res.GetResponseStream()){
                        var buffer=new byte[65536];int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0){
                            if(output.Length+n>limit)throw new InvalidDataException("下载超过预期大小");
                            output.Write(buffer,0,n);
                        }
                    }
                    return;
                }
            }
            throw new InvalidDataException("下载重定向次数过多");
        }
        public static Upgrade Latest(){
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            using(var ms=new MemoryStream()){
                try{Fetch(Api,ms,2097152);}
                catch(WebException){ms.SetLength(0);Thread.Sleep(1000);Fetch(Api,ms,2097152);}
                return Parse(Encoding.UTF8.GetString(ms.ToArray()));
            }
        }
        public void Verify(string file){
            using(var f=File.OpenRead(file))
            using(var hash=SHA256.Create()){
                if(f.Length!=Size||!String.Equals(BitConverter.ToString(hash.ComputeHash(f)).Replace("-",""),Digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 文件校验失败");
            }
            var a=AssemblyName.GetAssemblyName(file);
            if(a.Name!="freeworker"||a.Version.ToString(3)!=Version.ToString(3))throw new InvalidDataException("程序版本与发布信息不符");
        }
        public void Download(string exe){
            Stage=exe+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var f=new FileStream(Stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    try{
                        Fetch("https://api.github.com/repos/starlight020126/freeworker/releases/assets/"+AssetId,f,Size);
                        if(f.Length!=Size)throw new IOException("下载不完整");
                    }catch(Exception e){
                        if(!(e is WebException||e is IOException||e is InvalidDataException))throw;
                        f.SetLength(0);f.Position=0;
                        Fetch(Repo+"/releases/download/v"+Version+"/freeworker.exe",f,Size);
                    }
                }
                Verify(Stage);
            }catch{Discard();throw;}
        }
        public void Discard(){try{if(Stage!=null)File.Delete(Stage);}catch(IOException err){Diag.Write("Upgrade",err);}catch(UnauthorizedAccessException err){Diag.Write("Upgrade",err);}}
        internal static bool StartChecked(string exe){
            string key=@"Local\freeworker-ready-"+Guid.NewGuid().ToString("N");
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,key))
            using(var p=Process.Start(new ProcessStartInfo(exe,"--background --update-ready "+key){UseShellExecute=false})){
                for(int i=0;i<300;i++){
                    if(ready.WaitOne(100))return true;
                    if(p.HasExited)return false;
                }
                // Never terminate a running instance on a slow machine.
                if(!p.HasExited)throw new TimeoutException("启动超时，请检查托盘。旧版备份已保留。");
                return false;
            }
        }
        internal static void Swap(string exe,string stage,string backup,Func<string,bool> start){
            File.Move(exe,backup);
            bool replaced=false;
            try{
                File.Move(stage,exe);replaced=true;
                if(!start(exe))throw new IOException("新版提前退出");
            }catch(TimeoutException){throw;}
            catch{
                if(replaced)File.Move(exe,stage);
                File.Move(backup,exe);
                throw;
            }
        }
        internal static void PruneBackups(string exe){
            try{
                string prefix=Path.GetFileName(exe)+".";
                var backups=new DirectoryInfo(Path.GetDirectoryName(exe)).GetFiles(prefix+"*.bak")
                    .Where(f=>Regex.IsMatch(f.Name,"^"+Regex.Escape(prefix)+@"[0-9a-f]{32}\.bak$"))
                    .OrderByDescending(f=>f.LastWriteTimeUtc);
                int count=0;
                foreach(var f in backups)try{
                    if(AssemblyName.GetAssemblyName(f.FullName).Name=="freeworker"&&++count>2)f.Delete();
                }catch(Exception ex){Diag.Write("Upgrade",ex);}
            }catch(Exception ex){Diag.Write("Upgrade",ex);}
        }
        public void Install(string exe){
            var backup=exe+"."+Guid.NewGuid().ToString("N")+".bak";
            try{
                Verify(Stage);
                Swap(exe,Stage,backup,StartChecked);PruneBackups(exe);
            }catch(Exception e){
                Discard();
                if(!(e is TimeoutException)&&!File.Exists(backup)&&File.Exists(exe))
                    try{Process.Start(new ProcessStartInfo(exe,"--background"){UseShellExecute=false});}catch(Exception err){Diag.Write("Upgrade",err);}
                System.Windows.MessageBox.Show("更新未完成。"+e.Message+"\n"+(File.Exists(backup)?"旧版备份位于 "+backup:"已保留原版本。"),"freeworker");
            }
        }
    }
}
