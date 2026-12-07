using System;
using System.Diagnostics;
using System.IO;
namespace RoundClip {
internal static class Mp4Exporter {
    public static string Export(string source){
        string tool=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ffmpeg.exe");
        if(!File.Exists(tool))throw new IOException("MP4 exporter is missing. Original recording retained: "+source);
        string target=Path.Combine(Path.GetDirectoryName(source),"export-"+Guid.NewGuid().ToString("N")+".mp4");
        var info=new ProcessStartInfo{FileName=tool,Arguments="-nostdin -v error -n -i \""+source+"\" -map 0:v:0 -map 0:a:0? -c copy -movflags +faststart \""+target+"\"",UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
        // Remux runs below the game's CPU priority so it never competes with CS2.
        try{using(var p=Process.Start(info)){try{p.PriorityClass=ProcessPriorityClass.BelowNormal;}catch(Exception){}string error=p.StandardError.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0||!File.Exists(target)||new FileInfo(target).Length<4096)throw new IOException("MP4 export failed; original retained. "+error);}return target;}
        catch{if(File.Exists(target))File.Delete(target);throw;}
    }
}
}
