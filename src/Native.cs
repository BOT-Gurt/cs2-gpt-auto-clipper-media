using System;
using System.Runtime.InteropServices;
namespace RoundClip {
internal static class Obs {
    const string D = "obs.dll";
    [StructLayout(LayoutKind.Sequential)] internal struct VideoInfo {
        [MarshalAs(UnmanagedType.LPStr)] public string graphics;
        public uint fpsNum, fpsDen, baseWidth, baseHeight, width, height;
        public int format; public uint adapter;
        [MarshalAs(UnmanagedType.I1)] public bool gpu;
        public int colorspace, range, scale;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct AudioInfo { public uint rate; public int speakers; }
    [StructLayout(LayoutKind.Sequential)] internal struct Vec2 { public float x,y; public Vec2(float a,float b){x=a;y=b;} }
    [StructLayout(LayoutKind.Sequential)] internal struct CallData { public IntPtr stack; public UIntPtr size, capacity; [MarshalAs(UnmanagedType.I1)] public bool fixedStack; }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void LogHandler(int level, IntPtr format, IntPtr args, IntPtr param);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void base_set_log_handler(LogHandler callback,IntPtr param);
    [DllImport("msvcrt.dll",EntryPoint="_vsnprintf",CallingConvention=CallingConvention.Cdecl)] internal static extern int vsnprintf([Out] byte[] buffer,UIntPtr size,IntPtr format,IntPtr args);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool obs_startup(string locale,string config,IntPtr profiler);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_shutdown();
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool obs_wait_for_destroy_queue();
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_add_data_path(string path);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern int obs_reset_video(ref VideoInfo info);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool obs_reset_audio(ref AudioInfo info);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern int obs_open_module(out IntPtr module,string path,string data);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool obs_init_module(IntPtr module);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_post_load_modules();
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_data_create_from_json(byte[] json);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_data_release(IntPtr data);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_source_create(string id,string name,IntPtr settings,IntPtr hotkeys);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_source_release(IntPtr source);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern uint obs_source_get_width(IntPtr source);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern uint obs_source_get_height(IntPtr source);
    [DllImport(D,EntryPoint="obs_scene_create_private",CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_scene_create(string name);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_scene_get_source(IntPtr scene);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_scene_add(IntPtr scene,IntPtr source);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_scene_release(IntPtr scene);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_sceneitem_set_bounds_type(IntPtr item,int type);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_sceneitem_set_bounds(IntPtr item,ref Vec2 bounds);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_sceneitem_set_alignment(IntPtr item,uint alignment);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_set_output_source(uint channel,IntPtr source);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_get_video();
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_get_audio();
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_video_encoder_create(string id,string name,IntPtr settings,IntPtr hotkeys);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_audio_encoder_create(string id,string name,IntPtr settings,UIntPtr mixer,IntPtr hotkeys);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_encoder_set_video(IntPtr encoder,IntPtr video);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_encoder_set_audio(IntPtr encoder,IntPtr audio);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_encoder_release(IntPtr encoder);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_output_create(string id,string name,IntPtr settings,IntPtr hotkeys);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_output_set_video_encoder(IntPtr output,IntPtr encoder);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_output_set_audio_encoder(IntPtr output,IntPtr encoder,UIntPtr index);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool obs_output_start(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_output_stop(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_output_force_stop(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool obs_output_active(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_output_get_last_error(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern int obs_output_get_total_frames(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern int obs_output_get_frames_dropped(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_output_release(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern void obs_output_update(IntPtr output,IntPtr settings);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr obs_output_get_proc_handler(IntPtr output);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool proc_handler_call(IntPtr handler,string name,ref CallData data);
    [DllImport(D,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.I1)] internal static extern bool calldata_get_data(ref CallData data,string name,out byte value,UIntPtr size);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern bool SetDllDirectory(string path);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr LoadLibrary(string path);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetClassName(IntPtr window,System.Text.StringBuilder text,int count);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
    [DllImport("kernel32.dll",SetLastError=true)] internal static extern IntPtr OpenProcess(uint access,bool inherit,int id);
    [DllImport("kernel32.dll")] internal static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll")] internal static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern bool QueryFullProcessImageName(IntPtr process,int flags,System.Text.StringBuilder name,ref int size);
    // Exe path without MainModule's remote module walk.
    internal static string ImagePath(int pid){IntPtr h=OpenProcess(0x1000,false,pid);if(h==IntPtr.Zero)return null;try{var b=new System.Text.StringBuilder(1024);int n=b.Capacity;return QueryFullProcessImageName(h,0,b,ref n)?b.ToString():null;}finally{CloseHandle(h);}}
    internal static string Utf8(IntPtr p) { if(p==IntPtr.Zero)return ""; int n=0;while(Marshal.ReadByte(p,n)!=0)n++;byte[] b=new byte[n];Marshal.Copy(p,b,0,n);return System.Text.Encoding.UTF8.GetString(b); }
}
}
