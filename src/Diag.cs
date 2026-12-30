using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Freeworker {
    // Use fixed operation names. Do not log exception messages, user paths or clipboard data.
    internal static class Diag {
        internal const int Limit=512*1024;
#if TESTING
        internal static string FileName=null;
#else
        static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"freeworker","diag.log");
#endif
        static readonly Queue<string> pending=new Queue<string>();
        static Task writer;
        internal static void Write(string operation,Exception error=null){
            if(FileName==null)return;
            var cause=error==null?null:error.GetBaseException();
            string detail=cause==null?"":" "+cause.GetType().Name+" 0x"+cause.HResult.ToString("X8");
            lock(pending){
                if(pending.Count>=256)return;
                pending.Enqueue(DateTime.UtcNow.ToString("o")+" "+operation+detail+Environment.NewLine);
                if(writer==null)writer=Task.Run(()=>Drain());
            }
        }
        static void Drain(){
            while(true){
                string line;
                lock(pending){
                    if(pending.Count==0){writer=null;return;}
                    line=pending.Dequeue();
                }
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(FileName));
                    var bytes=Encoding.UTF8.GetBytes(line);
                    var file=new FileInfo(FileName);
                    if(file.Exists&&file.Length+bytes.Length>Limit){
                        File.Delete(FileName+".1");
                        File.Move(FileName,FileName+".1");
                    }
                    using(var stream=new FileStream(FileName,FileMode.Append,FileAccess.Write,FileShare.Read))
                        stream.Write(bytes,0,bytes.Length);
                }catch(Exception){ /* Diagnostics must still be safe on a read-only or full disk. */ }
            }
        }
        internal static void Flush(){
            Task task;
            lock(pending)task=writer;
            if(task!=null)task.Wait(500);
        }
    }
}
