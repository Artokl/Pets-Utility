using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace MiniLab {
    // Private stdio connection for voice only. Text stays in Codex Desktop.
    internal partial class QuickChat:IDisposable {
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16777216};
        Process server;
        CancellationTokenRegistration registration;
        TextReader input;
        TextWriter output;
        int sequence;
        public string Id="";
        public string Work;
        public static string Find(){
            foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p)try{
                string exe=p.MainModule.FileName;
                if(exe.IndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)<0)continue;
                string cli=Path.Combine(Path.GetDirectoryName(exe),"resources","codex.exe");
                if(File.Exists(cli))return cli;
            }catch{}
            return null;
        }
        public void Connect(string cli,CancellationToken cancel=default(CancellationToken)){
            cancel.ThrowIfCancellationRequested();
            Work=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"scratch");
            Directory.CreateDirectory(Work);
            var info=new ProcessStartInfo(cli,"app-server --listen stdio://"){
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Work,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            server=Process.Start(info);
            registration=cancel.Register(()=>{try{if(!server.HasExited)server.Kill();}catch{}});
            server.BeginErrorReadLine();
            input=server.StandardOutput;
            output=new StreamWriter(server.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
            Initialize();
        }
        internal void Fake(TextReader reader,TextWriter writer){
            input=reader;output=writer;Initialize();
        }
        void Initialize(){
            Call("initialize",new {clientInfo=new {name="pets_utility",title=MiniWindow.ProductName,version=ShifrDesk.ProductInfo.Version},capabilities=new {experimentalApi=true}});
            Write(new {method="initialized",@params=new {}});
        }
        void Write(object obj){output.WriteLine(json.Serialize(obj));}
        static string Str(Map m,string key){object v;return m!=null&&m.TryGetValue(key,out v)?Convert.ToString(v):"";}
        static Map Child(Map m,string key){object v;return m!=null&&m.TryGetValue(key,out v)?v as Map:null;}
        Map Read(){
            string raw=input.ReadLine();
            if(raw==null)throw new EndOfStreamException();
            var m=json.Deserialize<Map>(raw);
            if(m.ContainsKey("method")&&m.ContainsKey("id")){
                Write(new {id=m["id"],error=new {code=-32601,message="No approvals or tools available in Mini"}});
                throw new InvalidOperationException("Нужен полноценный чат Codex");
            }
            return m;
        }
        Map Call(string method,object args){
            int id=++sequence;
            Write(new {id=id,method=method,@params=args});
            while(true){
                var reply=Read();
                if(Str(reply,"id")!=id.ToString())continue;
                var result=Child(reply,"result");
                if(result==null)throw new IOException(method+" failed: "+Str(Child(reply,"error"),"code"));
                return result;
            }
        }
        public bool VerifyThread(string id){
            return id!=""&&Str(Child(Call("thread/read",new {threadId=id,includeTurns=false}),"thread"),"id")==id;
        }
        public bool VoiceApi(){return Call("thread/realtime/listVoices",new {}).ContainsKey("voices");}
        public void NewThread(bool ephemeral){
            var result=Call("thread/start",new {cwd=Work,sandbox="read-only",approvalPolicy="on-request",ephemeral=ephemeral});
            var sandbox=Child(result,"sandbox");
            if(Str(sandbox,"type")!="readOnly"||Str(sandbox,"networkAccess")!="False")
                throw new InvalidOperationException("Read-only sandbox unavailable");
            Id=Str(Child(result,"thread"),"id");Desktop.Link(Id);
        }
        public void Dispose(){
            if(server==null)return;
            try{output.Close();}catch{}
            try{if(!server.WaitForExit(2500))server.Kill();}catch{}
            registration.Dispose();
            server.Dispose();
        }
    }
}
