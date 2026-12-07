using System;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;
namespace RoundClip {
public sealed class Settings {
    public static readonly string DefaultSaveFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"cs2 media");
    public int MinimumKills=1;
    public string SaveFolder=DefaultSaveFolder;
    public string GameFolder="";
    public bool Enabled=true;
    public string Token=Guid.NewGuid().ToString("N");
    public int Port=38473;
    public static readonly string DataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CS2 RoundClip");
    public static JavaScriptSerializer Json {get{return new JavaScriptSerializer();}}
    static bool IsOldUserVideosPath(string path){try{var folder=new DirectoryInfo(path);return String.Equals(folder.Name,"cs2 media",StringComparison.OrdinalIgnoreCase)&&folder.Parent!=null&&String.Equals(folder.Parent.Name,"Videos",StringComparison.OrdinalIgnoreCase)&&folder.Parent.Parent!=null&&folder.Parent.Parent.Parent!=null&&String.Equals(folder.Parent.Parent.Parent.Name,"Users",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
    public static Settings Load(){Directory.CreateDirectory(DataFolder);string p=Path.Combine(DataFolder,"settings.json");if(!File.Exists(p))return new Settings();try {var s=Json.Deserialize<Settings>(File.ReadAllText(p));s.MinimumKills=Math.Max(1,Math.Min(5,s.MinimumKills));if(string.IsNullOrWhiteSpace(s.SaveFolder)||IsOldUserVideosPath(s.SaveFolder))s.SaveFolder=DefaultSaveFolder;if(string.IsNullOrWhiteSpace(s.Token))s.Token=Guid.NewGuid().ToString("N");if(s.Port<1024||s.Port>65535)s.Port=38473;return s;}catch(Exception e){File.Copy(p,p+".invalid-"+DateTime.Now.ToString("yyyyMMddHHmmss"),true);Log.Write("Settings reset: "+e.Message);return new Settings();}}
    public void Save(){Directory.CreateDirectory(DataFolder);string p=Path.Combine(DataFolder,"settings.json"),tmp=p+".tmp";File.WriteAllText(tmp,Json.Serialize(this));if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);}
    public static bool AutoStart { get {using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){return k!=null&&k.GetValue("CS2 RoundClip")!=null;}} }
    public static void SetAutoStart(bool enabled){using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(enabled)k.SetValue("CS2 RoundClip","\""+System.Windows.Forms.Application.ExecutablePath+"\" --tray");else k.DeleteValue("CS2 RoundClip",false);}}
}
// Callers (including libobs threads) only enqueue; one background thread owns the file.
internal static class Log {
    static readonly System.Collections.Concurrent.BlockingCollection<string> queue=new System.Collections.Concurrent.BlockingCollection<string>(8192);
    static readonly System.Threading.Thread pump=Pump();
    static System.Threading.Thread Pump(){var t=new System.Threading.Thread(Run){IsBackground=true,Name="RoundClip log",Priority=System.Threading.ThreadPriority.BelowNormal};t.Start();return t;}
    public static void Write(string text){try{queue.TryAdd(DateTime.Now.ToString("s")+" "+text);}catch(InvalidOperationException){}}
    public static void Close(){queue.CompleteAdding();pump.Join(2000);}
    static void Run(){
        string p=Path.Combine(Settings.DataFolder,"roundclip.log");StreamWriter w=null;
        foreach(string line in queue.GetConsumingEnumerable()){try{
            if(w==null){Directory.CreateDirectory(Settings.DataFolder);if(File.Exists(p)&&new FileInfo(p).Length>4000000)File.Move(p,p+"."+DateTime.Now.ToString("yyyyMMddHHmmss"));w=new StreamWriter(p,true,new System.Text.UTF8Encoding(false));}
            w.WriteLine(line);if(queue.Count==0){w.Flush();if(w.BaseStream.Length>4000000){w.Dispose();w=null;}}
        }catch{if(w!=null){try{w.Dispose();}catch{}w=null;}}}
        if(w!=null)try{w.Dispose();}catch{}
    }
}
}
