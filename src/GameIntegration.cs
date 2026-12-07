using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace RoundClip {
internal static class GameIntegration {
    public static string FindGame(){
        foreach(var process in Process.GetProcessesByName("cs2")){using(process){try{string exe=Obs.ImagePath(process.Id);if(exe==null)continue;string root=Directory.GetParent(Path.GetDirectoryName(exe)).Parent.Parent.FullName;if(Directory.Exists(Path.Combine(root,"game","csgo","cfg")))return root;}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}}}
        var roots=new List<string>();using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")){if(k!=null)roots.Add(Convert.ToString(k.GetValue("SteamPath")));}
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach(string root in roots.ToArray()){if(string.IsNullOrWhiteSpace(root))continue;string vdf=Path.Combine(root,"steamapps","libraryfolders.vdf");if(File.Exists(vdf))foreach(Match m in Regex.Matches(File.ReadAllText(vdf),"\"path\"\\s*\"([^\"]+)\""))roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));}
        foreach(string root in roots){if(string.IsNullOrWhiteSpace(root))continue;string game=Path.Combine(root,"steamapps","common","Counter-Strike Global Offensive");if(Directory.Exists(Path.Combine(game,"game","csgo","cfg")))return game;}return "";
    }
    public static void Install(Settings s){
        if(!Directory.Exists(Path.Combine(s.GameFolder,"game","csgo","cfg")))throw new DirectoryNotFoundException("Select your Counter-Strike Global Offensive install folder.");
        string text="\"CS2 RoundClip\"\n{\n  \"uri\" \"http://127.0.0.1:"+s.Port+"/\"\n  \"timeout\" \"2.0\"\n  \"buffer\" \"0.1\"\n  \"throttle\" \"0.1\"\n  \"heartbeat\" \"1.0\"\n  \"auth\" { \"token\" \""+s.Token+"\" }\n  \"data\"\n  {\n    \"provider\" \"1\"\n    \"map\" \"1\"\n    \"round\" \"1\"\n    \"player_id\" \"1\"\n    \"player_state\" \"1\"\n    \"player_match_stats\" \"1\"\n  }\n}\n";
        string path=Path.Combine(s.GameFolder,"game","csgo","cfg","gamestate_integration_roundclip.cfg");
        if(!File.Exists(path)||File.ReadAllText(path)!=text)File.WriteAllText(path,text,new UTF8Encoding(false));
    }
    static string cachedGame="";
    // Periodic check reuses the found folder; the full search runs only when it is gone.
    public static bool EnsureInstalled(Settings settings){string found=Directory.Exists(Path.Combine(cachedGame,"game","csgo","cfg"))?cachedGame:cachedGame=FindGame();if(found==""&&Directory.Exists(Path.Combine(settings.GameFolder,"game","csgo","cfg")))found=settings.GameFolder;if(found=="")return false;var config=new Settings{GameFolder=found,Port=settings.Port,Token=settings.Token};Install(config);return true;}
}
internal sealed class GsiServer : IDisposable {
    readonly TcpListener listener;
    readonly string token;
    readonly Action<GameState> receive;
    volatile bool stopped;
    public GsiServer(Settings s,Action<GameState> callback){token=s.Token;receive=callback;listener=new TcpListener(IPAddress.Loopback,s.Port);listener.Start(8);Task.Run((Func<Task>)Listen);}
    async Task Listen(){while(!stopped){try{var client=await listener.AcceptTcpClientAsync();Dispatch(client);}catch(Exception e){if(!stopped)Log.Write("GSI listener: "+e.Message);}}}
    void Dispatch(TcpClient client){Task.Run(()=>Handle(client));}
    async Task Handle(TcpClient client){using(client){try{
        using(var deadline=new CancellationTokenSource(3000)){
            NetworkStream stream=client.GetStream();byte[] head=new byte[8192];int have=0,end=-1;
            while(end<0){if(have==head.Length){await Reply(stream,400);return;}int n=await stream.ReadAsync(head,have,head.Length-have,deadline.Token);if(n==0)return;int from=Math.Max(0,have-3);have+=n;end=HeaderEnd(head,from,have);}
            string h=Encoding.ASCII.GetString(head,0,end);var m=Regex.Match(h,@"(?im)^Content-Length:\s*(\d+)\s*$");int length;if(!h.StartsWith("POST / HTTP/1.")||!m.Success||!int.TryParse(m.Groups[1].Value,out length)||length<2||length>262144){await Reply(stream,400);return;}
            byte[] body=new byte[length];int offset=Math.Min(length,have-end-4);Buffer.BlockCopy(head,end+4,body,0,offset);while(offset<length){int n=await stream.ReadAsync(body,offset,length-offset,deadline.Token);if(n==0)return;offset+=n;}
            var d=Settings.Json.DeserializeObject(Encoding.UTF8.GetString(body)) as Dictionary<string,object>;
            if(d==null||Convert.ToString(GameState.At(d,"auth","token"))!=token||Convert.ToString(GameState.At(d,"provider","appid"))!="730"){await Reply(stream,403);return;}
            receive(GameState.Parse(d));await Reply(stream,200);
        }
    }catch(OperationCanceledException){}catch(Exception e){if(!stopped)Log.Write("GSI request: "+e.Message);}}}
    static int HeaderEnd(byte[] b,int from,int count){for(int i=from;i+3<count;i++)if(b[i]==13&&b[i+1]==10&&b[i+2]==13&&b[i+3]==10)return i;return -1;}
    static Task Reply(NetworkStream stream,int code){byte[] response=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+(code==200?" OK":" Error")+"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");return stream.WriteAsync(response,0,response.Length);}
    public void Dispose(){stopped=true;listener.Stop();}
}
}
