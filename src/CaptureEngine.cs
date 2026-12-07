using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
namespace RoundClip {
internal sealed class CaptureEngine : IDisposable {
    IntPtr source,gameAudio,scene,video,audio,output;
    bool initialized;
    string recording;
    readonly Obs.LogHandler logCallback;
    public bool Recording {get{return output!=IntPtr.Zero;}}
    public bool Healthy {get{return initialized&&video!=IntPtr.Zero&&audio!=IntPtr.Zero;}}
    [ThreadStatic] static byte[] logBuffer;
    public bool Ready {get{return source!=IntPtr.Zero&&Obs.obs_source_get_width(source)>0&&Obs.obs_source_get_height(source)>0;}}
    public CaptureEngine(){logCallback=NativeLog;}
    void NativeLog(int level,IntPtr fmt,IntPtr args,IntPtr param){if(level>300)return;try{byte[] b=logBuffer??(logBuffer=new byte[16384]);int count=Obs.vsnprintf(b,(UIntPtr)b.Length,fmt,args);if(count>0)Log.Write("capture: "+Encoding.UTF8.GetString(b,0,Math.Min(count,b.Length-1)));}catch{Log.Write("capture: "+Obs.Utf8(fmt));}}
    internal static IntPtr Data(object value){return Obs.obs_data_create_from_json(Encoding.UTF8.GetBytes(Settings.Json.Serialize(value)+"\0"));}
    public void Initialize(){
        if(initialized)return;
        string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime"),bin=Path.Combine(root,"bin","64bit");
        if(!File.Exists(Path.Combine(bin,"obs.dll")))throw new InvalidOperationException("Capture runtime missing. Run build.ps1 -DownloadRuntime.");
        Obs.SetDllDirectory(bin);Environment.CurrentDirectory=bin;Environment.SetEnvironmentVariable("PATH",bin+";"+Environment.GetEnvironmentVariable("PATH"));
        if(Obs.LoadLibrary(Path.Combine(bin,"obs.dll"))==IntPtr.Zero)throw new InvalidOperationException("Cannot load capture runtime. Install Microsoft Visual C++ 2022 x64 Redistributable.");
        Obs.base_set_log_handler(logCallback,IntPtr.Zero);
        if(!Obs.obs_startup("en-US",Settings.DataFolder,IntPtr.Zero))throw new Exception("Capture initialization failed.");
        initialized=true;
        Obs.obs_add_data_path(Path.Combine(root,"data","libobs").Replace('\\','/')+"/");
        var ai=new Obs.AudioInfo{rate=48000,speakers=2};if(!Obs.obs_reset_audio(ref ai))throw new Exception("Audio engine initialization failed.");
        var vi=new Obs.VideoInfo{graphics=Path.Combine(bin,"libobs-d3d11.dll").Replace('\\','/'),fpsNum=60,fpsDen=1,baseWidth=1920,baseHeight=1080,width=1920,height=1080,format=2,adapter=0,gpu=true,colorspace=2,range=1,scale=3};
        int err=Obs.obs_reset_video(ref vi);if(err!=0)throw new Exception("Direct3D capture initialization failed: "+err);
        foreach(string module in new[]{"win-wasapi","win-capture","obs-ffmpeg","obs-nvenc"}){
            IntPtr m;string path=Path.Combine(root,"core",module,module+".dll").Replace('\\','/');
            if(Obs.obs_open_module(out m,path,Path.Combine(root,"core",module,"data").Replace('\\','/'))!=0||!Obs.obs_init_module(m))throw new Exception("Could not load "+module+". See diagnostics.");
        }
        Obs.obs_post_load_modules();
        var vs=Data(new{rate_control="cqp",cqp=22,preset="p1",multipass="disabled",tune="hq",profile="high",lookahead=false,adaptive_quantization=false,bf=0,keyint_sec=2});
        try{video=Obs.obs_video_encoder_create("obs_nvenc_h264_tex","RoundClip NVENC",vs,IntPtr.Zero);}finally{Obs.obs_data_release(vs);}
        if(video==IntPtr.Zero)throw new Exception("NVIDIA hardware encoding unavailable. Update your NVIDIA driver.");
        Obs.obs_encoder_set_video(video,Obs.obs_get_video());
        var aset=Data(new{bitrate=192});try{audio=Obs.obs_audio_encoder_create("ffmpeg_aac","CS2 audio",aset,UIntPtr.Zero,IntPtr.Zero);}finally{Obs.obs_data_release(aset);}
        if(audio==IntPtr.Zero)throw new Exception("AAC audio encoder unavailable.");Obs.obs_encoder_set_audio(audio,Obs.obs_get_audio());
    }
    public bool AttachCs2(){
        return AttachProcess("cs2");
    }
    internal bool AttachFixture(){return AttachProcess("RoundClip.CaptureFixture");}
    bool AttachProcess(string processName){
        if(source!=IntPtr.Zero)return Ready;
        Process game=null;foreach(var p in Process.GetProcessesByName(processName)){if(p.MainWindowHandle!=IntPtr.Zero&&game==null){game=p;}else p.Dispose();}
        if(game==null)return false;
        using(game){Initialize();var cls=new StringBuilder(256);Obs.GetClassName(game.MainWindowHandle,cls,cls.Capacity);
            string window=Escape(game.MainWindowTitle)+":"+Escape(cls.ToString())+":"+processName+".exe";
            IntPtr s=Data(new{window=window,method=2,priority=2,cursor=false,client_area=true,force_sdr=true,capture_audio=false});
            try{source=Obs.obs_source_create("window_capture","CS2 ONLY",s,IntPtr.Zero);}finally{Obs.obs_data_release(s);}
            if(source==IntPtr.Zero)throw new Exception("CS2 window capture unavailable.");
            IntPtr a=Data(new{window=window,priority=2});try{gameAudio=Obs.obs_source_create("wasapi_process_output_capture","CS2 process audio ONLY",a,IntPtr.Zero);}finally{Obs.obs_data_release(a);}
            if(gameAudio==IntPtr.Zero)throw new Exception("CS2 process audio unavailable.");
            scene=Obs.obs_scene_create("CS2 RoundClip");IntPtr item=Obs.obs_scene_add(scene,source);var bounds=new Obs.Vec2(1920,1080);Obs.obs_sceneitem_set_alignment(item,5);Obs.obs_sceneitem_set_bounds_type(item,2);Obs.obs_sceneitem_set_bounds(item,ref bounds);
            Obs.obs_scene_add(scene,gameAudio);
            Obs.obs_set_output_source(0,Obs.obs_scene_get_source(scene));
        }return Ready;
    }
    static string Escape(string s){return s.Replace("#","#22").Replace(":","#3A");}
    internal void ProbeSource(){
        string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");IntPtr module;
        if(Obs.obs_open_module(out module,Path.Combine(root,"core","image-source","image-source.dll").Replace('\\','/'),Path.Combine(root,"core","image-source","data").Replace('\\','/'))!=0||!Obs.obs_init_module(module))throw new Exception("Probe source module failed.");
        IntPtr data=Data(new{width=1920,height=1080,color=4282690000L});try{source=Obs.obs_source_create("color_source_v3","Hardware encoder test",data,IntPtr.Zero);}finally{Obs.obs_data_release(data);}
        if(source==IntPtr.Zero)throw new Exception("Probe source unavailable.");scene=Obs.obs_scene_create("Probe");Obs.obs_scene_add(scene,source);Obs.obs_set_output_source(0,Obs.obs_scene_get_source(scene));
    }
    public void Detach(){if(Recording)throw new InvalidOperationException("Stop before detach.");if(scene!=IntPtr.Zero){Obs.obs_set_output_source(0,IntPtr.Zero);Obs.obs_scene_release(scene);scene=IntPtr.Zero;}if(source!=IntPtr.Zero){Obs.obs_source_release(source);source=IntPtr.Zero;}if(gameAudio!=IntPtr.Zero){Obs.obs_source_release(gameAudio);gameAudio=IntPtr.Zero;}}
    public void Start(string folder){
        if(Recording)throw new InvalidOperationException("Already recording.");if(!Ready)throw new Exception("CS2 video is not ready. Use Fullscreen Windowed and keep CS2 visible.");
        Directory.CreateDirectory(folder);if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace<2L*1024*1024*1024)throw new IOException("Less than 2 GB free on the clips drive.");
        string name=NewName();recording=Path.Combine(folder,name+".mkv");
        // split_file keeps NVENC and the mux process alive across rounds; Split() only switches files.
        IntPtr settings=Data(new{path=recording,directory=folder,format=name,extension="mkv",allow_spaces=false,split_file=true});try{output=Obs.obs_output_create("ffmpeg_muxer","Full round",settings,IntPtr.Zero);}finally{Obs.obs_data_release(settings);}
        if(output==IntPtr.Zero)throw new Exception("Recording output unavailable.");
        Obs.obs_output_set_video_encoder(output,video);Obs.obs_output_set_audio_encoder(output,audio,UIntPtr.Zero);
        if(!Obs.obs_output_start(output)){string error=Obs.Utf8(Obs.obs_output_get_last_error(output));Obs.obs_output_release(output);output=IntPtr.Zero;throw new Exception("Hardware recording failed: "+error);}
    }
    static string NewName(){return "round-"+Guid.NewGuid().ToString("N");}
    static bool Closed(string path){try{using(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){}return true;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
    // Ends the current file at the next keyframe and continues into a new one; falls back to Stop().
    public string Split(string folder){
        if(!Recording)return null;
        Directory.CreateDirectory(folder);string name=NewName(),next=Path.Combine(folder,name+".mkv"),old=recording;
        IntPtr s=Data(new{directory=folder,format=name});try{Obs.obs_output_update(output,s);}finally{Obs.obs_data_release(s);}
        IntPtr stack=System.Runtime.InteropServices.Marshal.AllocHGlobal(256);bool requested;
        // Same as calldata_init_fixed: size starts at one zeroed size_t terminator.
        try{System.Runtime.InteropServices.Marshal.Copy(new byte[256],0,stack,256);var cd=new Obs.CallData{stack=stack,size=(UIntPtr)8,capacity=(UIntPtr)256,fixedStack=true};byte enabled;requested=Obs.proc_handler_call(Obs.obs_output_get_proc_handler(output),"split_file",ref cd)&&Obs.calldata_get_data(ref cd,"split_file_enabled",out enabled,(UIntPtr)1)&&enabled!=0;}
        finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(stack);}
        if(requested){var timeout=Stopwatch.StartNew();
            while(timeout.ElapsedMilliseconds<8000&&Obs.obs_output_active(output)){if(File.Exists(next)&&Closed(old)){recording=next;if(new FileInfo(old).Length<4096)throw new IOException("Recording split produced an empty file: "+old);return old;}Thread.Sleep(25);}
            Log.Write("Recording split did not finish; stopping output");
        }
        try{return Stop();}finally{try{if(File.Exists(next))File.Delete(next);}catch(IOException){}}
    }
    public string Stop(){
        if(!Recording)return null;IntPtr o=output;Obs.obs_output_stop(o);var timeout=Stopwatch.StartNew();while(Obs.obs_output_active(o)&&timeout.ElapsedMilliseconds<12000)Thread.Sleep(20);
        bool timedOut=Obs.obs_output_active(o);if(timedOut)Obs.obs_output_force_stop(o);
        string error=Obs.Utf8(Obs.obs_output_get_last_error(o));int frames=Obs.obs_output_get_total_frames(o);Log.Write("Recording stopped: frames="+frames+", dropped="+Obs.obs_output_get_frames_dropped(o)+", error="+error);
        Obs.obs_output_release(o);output=IntPtr.Zero;string path=recording;recording=null;
        if(timedOut||!string.IsNullOrEmpty(error)||!File.Exists(path)||new FileInfo(path).Length<4096||frames==0)throw new IOException("Recording did not finish correctly. Temporary file retained: "+path+" "+error);
        return path;
    }
    public void Dispose(){if(Recording){try{Stop();}catch(Exception e){Log.Write(e.Message);}}Detach();if(audio!=IntPtr.Zero)Obs.obs_encoder_release(audio);if(video!=IntPtr.Zero)Obs.obs_encoder_release(video);audio=video=IntPtr.Zero;if(initialized){Obs.obs_wait_for_destroy_queue();Obs.obs_shutdown();}initialized=false;}
}
}
