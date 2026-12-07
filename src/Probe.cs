using System;
using System.IO;
using System.Threading;
namespace RoundClip {
internal static class Probe {
    public static int Run(bool window=false){
        try{using(var e=new CaptureEngine()){e.Initialize();Console.WriteLine("NVENC and AAC encoders initialized.");if(window){e.AttachFixture();for(int i=0;i<40&&!e.Ready;i++)Thread.Sleep(100);Thread.Sleep(1000);}else{e.ProbeSource();Thread.Sleep(600);}e.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"probe"));Thread.Sleep(3000);string first=e.Split(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"probe"));Console.WriteLine("Split segment saved: "+first+" (still recording: "+e.Recording+")");Thread.Sleep(3000);string result=e.Stop();Console.WriteLine("Hardware recording saved: "+result);}Log.Close();return 0;}
        catch(Exception e){Console.Error.WriteLine(e.ToString());Log.Write(e.ToString());return 1;}
    }
}
}
