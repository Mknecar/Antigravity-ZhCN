// Local loopback integration: no account, internet access, model or real credentials required.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Yiban;

internal static class TransportChecks
{
    internal static string Raw="";
    static byte[] Format(string body){
        return Encoding.UTF8.GetBytes("{\"choices\":[{\"message\":{\"content\":\""+body.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\n","\\n")+"\"},\"finish_reason\":\"stop\"}]}");
    }
    const string expected="{\"translations\":[{\"id\":2,\"text\":\"打开 $ITEM$\"},{\"id\":1,\"text\":\"预览工作区\"}]}";
    static string[] rows=new[]{"Preview workspace","Open $ITEM$"};
    internal static bool Fails(Action operation){
        try{operation();return false;}catch(UserNotice){return true;}
    }
    static string[] Once(byte[] response,int status,int delay=0,bool cancel=false){
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start(1);
        var address=Translator.Endpoint("http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1");
        var token=new CancellationTokenSource();
        var server=Task.Run(()=>{
            try{
                var accept=listener.AcceptTcpClientAsync();if(!accept.Wait(5000))throw new IOException("no incoming request");
                using(var socket=accept.Result)
                using(var stream=socket.GetStream()){
                    stream.ReadTimeout=4000; stream.WriteTimeout=4000;
                    var header="";int next;
                    while(!header.EndsWith("\r\n\r\n") && header.Length<8192 && (next=stream.ReadByte())>=0)header+=(char)next;
                    int size=Int32.Parse(header.Split('\n').First(l=>l.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)).Split(':')[1].Trim());
                    var payload=new byte[size];int done=0;
                    while(done<size){int read=stream.Read(payload,done,size-done);if(read<=0)throw new IOException();done+=read;}
                    Raw=header+Encoding.UTF8.GetString(payload);
                    if(cancel)token.Cancel();
                    if(delay>0)Thread.Sleep(delay);
                    var headers=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" Test\r\nContent-Type: application/json\r\n"+
                        (status==302?"Location: http://127.0.0.1:1/never\r\n":"")+"Connection: close\r\nContent-Length: "+response.Length+"\r\n\r\n");
                    stream.Write(headers,0,headers.Length);stream.Write(response,0,response.Length);
                }
            }catch(IOException){if(!cancel && response.Length<65536)throw;}
        });
        try{return Translator.Send(address,"sample-model","test-only-placeholder",rows,token.Token).GetAwaiter().GetResult();}
        finally{listener.Stop();server.GetAwaiter().GetResult();token.Dispose();}
    }
    public static void Run(Action<bool,string> verify){
        verify(Translator.Endpoint("http://localhost:11434/v1/chat/completions/").AbsolutePath=="/v1/chat/completions","exact loopback endpoint");
        verify(Translator.Endpoint("https://example.org").AbsolutePath=="/v1/chat/completions","host-only default endpoint");
        foreach(var raw in new[]{"http://example.org/v1","http://127.0.0.1.example.org","https://user@example.org",
            "https://example.org/?key=placeholder","file:///client","https://example.org/#test","http://192.0.2.42:9200","not a url"})
            verify(Fails(()=>Translator.Endpoint(raw)),"reject insecure or ambiguous endpoint");
        verify(Fails(()=>Translator.Validate(Translator.Endpoint("https://example.org"),"demo model",rows)),"invalid model name");
        verify(Fails(()=>Translator.Validate(Translator.Endpoint("https://example.org"),"a",new string[0])),"empty selection not sent");
        verify(Fails(()=>Translator.Validate(Translator.Endpoint("https://example.org"),"a",Enumerable.Range(0,13).Select(i=>"Phrase "+i).ToArray())),"enforce item cap");
        verify(Fails(()=>Translator.Validate(Translator.Endpoint("https://example.org"),"a",Enumerable.Range(0,12).Select(i=>String.Concat(Enumerable.Repeat("test item ",30))+i).ToArray())),"enforce total text cap");
        verify(Fails(()=>Translator.Validate(Translator.Endpoint("https://example.org"),"a",new[]{"Open Folder","Open Folder"})),"duplicate source not sent");
        var translated=Once(Format(expected),200);
        verify(translated.SequenceEqual(new[]{"预览工作区","打开 $ITEM$"}),"loopback HTTP reply restored to original order by ID");
        verify(Raw.StartsWith("POST /v1/chat/completions ") && Raw.Contains("Authorization: Bearer test-only-placeholder") &&
            Raw.Contains("sample-model") && Raw.Contains("\"stream\":false") && Raw.Contains("Preview workspace") && Raw.Contains("Open $ITEM$"),"Chat Completions transport and authorization header");
        var work=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"simulated-"+Guid.NewGuid().ToString("N"));
        var vocabulary=new WordStore(work);
        var updated=new LocalPack(new Dictionary<string,string>{{"700","Preview workspace"},{"701","Open $ITEM$"}},new Dictionary<string,string>(),new Dictionary<string,string>());
        var before=new Lexicon(updated,vocabulary.Load());
        verify(before.Plan.Pending.Contains(rows[0]) && !vocabulary.Load().Any(),"new label is pending and a response alone cannot activate it");
        vocabulary.Save(new Dictionary<string,string>{{rows[0],translated[0]}});
        var applied=new OverlayMap(new Lexicon(updated,vocabulary.Load()),false);
        var viewport=new System.Drawing.Rectangle(0,0,220,35);
        var tags=Painter.Layout(applied,new[]{new Anchor(LabelKind.Button,rows[0],viewport)},viewport,1);
        verify(tags.Count==1 && tags[0].Text=="预览工作区","loopback model to review to saved user term to the actual overlay renderer");
        var file=File.ReadAllText(Path.Combine(work,"YiBan-data","zh-CN.json"));
        verify(!file.Contains("sample-model") && !file.Contains("test-only-placeholder") && !file.Contains("127.0.0.1") && !file.Contains("Open $ITEM$"),"reviewed translation file holds no credentials, API metadata or skipped rows");
        updated.Simplified["700"]="预览新工作区";
        var fallback=new Lexicon(updated,vocabulary.Load());
        verify(new OverlayMap(fallback,false).Lookup(rows[0],LabelKind.Button)==null &&
           new OverlayMap(fallback,true).Lookup(rows[0],LabelKind.Button)=="预览新工作区","shipped correction retires a previously reviewed window label");
        string payload=Raw.Split(new[]{"\r\n\r\n"},StringSplitOptions.None)[1];
        verify(!payload.Contains("test-only-placeholder")&&!payload.Contains("YiBan-data")&&!payload.Contains(@"C:\")&&!payload.Contains("Settings")&&!payload.Contains("工作区"),"no credentials, unselected terms or local paths in request body");
        verify(Translator.Parse(Format("\u0060\u0060\u0060json\n"+expected+"\n\u0060\u0060\u0060"),rows).Length==2,"common fenced JSON accepted");
        foreach(string broken in new[]{expected.Replace("$ITEM$","$OTHER$"),expected.Replace("\"id\":2","\"id\":1"),expected.Replace("\"id\":2","\"id\":3"),
            expected.Replace("预览工作区","Preview workspace"),expected.Replace("预览工作区","查阅 https://example.org"),
            "{\"translations\":[]}","not JSON","{\"choices\":[]}"})
            verify(Fails(()=>Translator.Parse(Format(broken),rows)),"reject invalid or untrusted structured reply");
        foreach(int status in new[]{302,401,403,429,500}){
            try{Once(Encoding.UTF8.GetBytes("do not print this placeholder"),status);verify(false,"bad HTTP");}
            catch(UserNotice ex){verify(!ex.Message.Contains("placeholder") && (status!=302 || ex.Message.Contains("跳转")),"sanitized HTTP "+status);}
        }
        verify(Fails(()=>Once(new byte[70000],200)),"oversize response rejected");
        verify(Fails(()=>Once(Format(expected.Replace("预览工作区","预览test-only-placeholder")),200)),"credential echo discarded");
        bool cancelled=false;
        try{Once(Format(expected),200,250,true);}catch(OperationCanceledException){cancelled=true;}
        verify(cancelled,"cancel in progress closes loopback request");
    }
}
