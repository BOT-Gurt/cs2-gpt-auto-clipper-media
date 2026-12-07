using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace RoundClip {
internal sealed class Controller : IDisposable {
    readonly BlockingCollection<Action> work=new BlockingCollection<Action>(128);
    readonly Thread thread;
    readonly RoundTracker rounds=new RoundTracker();
    readonly AlertGate alerts=new AlertGate();
    DateTime sessionStarted=DateTime.MinValue;
    Settings settings;
    CaptureEngine engine;
    GsiServer server;
    DateTime lastGsi=DateTime.MinValue,lastAttach=DateTime.MinValue,lastError=DateTime.MinValue,lastConfig=DateTime.MinValue;
    string gameSession="";
    IntPtr gameHandle;
    bool configured,inMap;
    string lastStatus="";
    string lastState="";
    bool startedAtFreeze,prearmed,stop,enabled;
    sealed class PendingClip {public string File,Folder,Map;public int Kills,Minimum,LastTotal,Round,EndRound;public bool Full;public DateTime Created;}
    readonly List<PendingClip> pending=new List<PendingClip>();
    int threshold;
    string roundFolder;
    public event Action<string> Status;
    public event Action<string,string> Saved;
    public event Action<string> Error;
    public Controller(Settings s){settings=Clone(s);enabled=s.Enabled;rounds.Begin+=Begin;rounds.End+=End;thread=new Thread(Run){IsBackground=true,Name="RoundClip capture"};thread.SetApartmentState(ApartmentState.MTA);}
    public void Start(){thread.Start();}
    static Settings Clone(Settings s){return Settings.Json.Deserialize<Settings>(Settings.Json.Serialize(s));}
    public void Apply(Settings s){Settings copy=Clone(s);Enqueue(()=>{if(enabled&&!copy.Enabled){rounds.Reset();CancelPrepared();}if(enabled!=copy.Enabled){alerts.ResolveAll();sessionStarted=DateTime.UtcNow;}settings=copy;enabled=copy.Enabled;Report(enabled?"Waiting for CS2 round data":"Auto clipping paused");});}
    void Enqueue(Action action){if(!work.IsAddingCompleted)work.TryAdd(action);}
    void Run(){
        try{server=new GsiServer(settings,s=>Enqueue(()=>Push(s)));Report("Auto connecting to CS2…");
            while(!stop){Action action;if(work.TryTake(out action,200)){try{action();}catch(Exception e){Fail(e);}}try{Tick();}catch(Exception e){Fail(e);}}
        }catch(Exception e){NotifyError("Cannot start auto clipping: "+e.Message);}
        finally{if(server!=null)server.Dispose();try{rounds.Reset();CancelPrepared();FlushUnverified(DateTime.UtcNow,true);}catch(Exception e){Log.Write(e.ToString());}if(engine!=null)engine.Dispose();if(gameHandle!=IntPtr.Zero)Obs.CloseHandle(gameHandle);}
    }
    void Push(GameState state){lastGsi=DateTime.UtcNow;inMap=state.Map!="";string detail="CS2 state: map="+state.Map+", match="+state.MapPhase+", round="+state.Round+", phase="+state.Phase+", ownPlayer="+state.OwnPlayer+", activity="+state.Activity+", team="+state.Team+", roundKills="+state.RoundKills+", totalKills="+state.TotalKills;if(detail!=lastState){lastState=detail;Log.Write(detail);}alerts.Resolve("no-data");alerts.Resolve("data-lost");ResolvePending(state);if(!enabled)return;rounds.Push(state,lastGsi);UpdateStatus();}
    void Tick(){
        DateTime now=DateTime.UtcNow;FlushUnverified(now,false);
        if(now-lastConfig>TimeSpan.FromSeconds(30)){lastConfig=now;try{configured=GameIntegration.EnsureInstalled(settings);if(configured)alerts.Resolve("setup");}catch(Exception e){NotifyError("Automatic CS2 setup failed and will retry. Check the game folder permissions. "+e.Message,"setup");}}
        if(now-lastAttach>TimeSpan.FromSeconds(2)){
            lastAttach=now;string session=FindSession();
            if(session!=gameSession){rounds.Reset();CancelPrepared();if(engine!=null)engine.Detach();lastGsi=DateTime.MinValue;inMap=false;gameSession=session;sessionStarted=now;alerts.ResolveAll();lastConfig=DateTime.MinValue;Log.Write(session==""?"CS2 closed; waiting for next launch":"CS2 launch detected: "+session);}
            // Capture only while CS2 is in a map: no window capture or scene rendering in menus.
            bool wanted=enabled&&session!=""&&inMap;
            if(wanted&&now-lastError>TimeSpan.FromSeconds(8)){if(engine==null)engine=new CaptureEngine();engine.AttachCs2();}
            else if(!wanted&&engine!=null&&!engine.Recording)engine.Detach();
            if(lastGsi==DateTime.MinValue)Report(!enabled?"Auto clipping paused":session==""?(configured?"Waiting for CS2 — connects automatically":"Waiting for CS2 installation — setup is automatic"):"CS2 detected — waiting for game data (first setup may need one game restart)");
        }
        if(!enabled){if(engine!=null&&!engine.Recording)engine.Detach();return;}
        // Keep the window capture attached: re-creating it on a data gap costs more than it fixes.
        if(lastGsi!=DateTime.MinValue&&now-lastGsi>TimeSpan.FromSeconds(12)){rounds.Reset();lastGsi=DateTime.MinValue;CancelPrepared();sessionStarted=now;if(gameSession!="")NotifyError("Lost CS2 game data. Auto clipping is reconnecting. If the connection does not return, restart CS2 once.","data-lost");}
        if(gameSession!=""&&now-sessionStarted>TimeSpan.FromSeconds(30)){
            if(lastGsi==DateTime.MinValue)NotifyError("CS2 is open but no game data is arriving. Auto clipping cannot detect kills yet. Restart CS2 once if this is first-time setup; reconnection retries automatically.","no-data");
            else if(inMap&&(engine==null||!engine.Ready))NotifyError("CS2 is connected but its video is not ready. Use Fullscreen Windowed and unminimize CS2. Capture retries automatically.","video-not-ready");
        }
        if(engine!=null&&engine.Ready){alerts.Resolve("video-not-ready");alerts.Resolve("capture");}
        if(rounds.CanCaptureFromStart&&engine!=null&&engine.Ready&&!engine.Recording)StartRecording();
        rounds.Tick(now);
        if(prearmed&&!rounds.WaitingForNextRound&&!rounds.Active)CancelPrepared();
        if(rounds.WaitingForNextRound&&engine!=null&&engine.Ready&&!engine.Recording){threshold=settings.MinimumKills;roundFolder=settings.SaveFolder;engine.Start(Path.Combine(roundFolder,".roundclip-temp"));prearmed=true;Report("Recording next round from its start · "+threshold+"K minimum");}
    }
    // A SYNCHRONIZE handle tells when CS2 exits without enumerating every process each check.
    string FindSession(){
        if(gameHandle!=IntPtr.Zero){if(Obs.WaitForSingleObject(gameHandle,0)==0x102)return gameSession;Obs.CloseHandle(gameHandle);gameHandle=IntPtr.Zero;}
        string session="";foreach(var p in Process.GetProcessesByName("cs2")){using(p){try{if(session==""){session=p.Id+":"+p.StartTime.ToUniversalTime().Ticks;gameHandle=Obs.OpenProcess(0x00100000,false,p.Id);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}}return session;
    }
    void Begin(){if(prearmed&&engine!=null&&engine.Recording){startedAtFreeze=true;prearmed=false;return;}startedAtFreeze=false;threshold=settings.MinimumKills;roundFolder=settings.SaveFolder;if(rounds.CanCaptureFromStart&&engine!=null&&engine.Ready)StartRecording();}
    void CancelPrepared(){if(!prearmed)return;prearmed=false;if(engine!=null&&engine.Recording){string temp=engine.Stop();if(temp!=null)File.Delete(temp);}}
    void StartRecording(){if(engine==null||engine.Recording)return;engine.Start(Path.Combine(roundFolder,".roundclip-temp"));startedAtFreeze=true;UpdateStatus();}
    void End(int kills,bool complete,string map,int number){
        if(engine==null||!engine.Recording)return;
        var clip=new PendingClip{Folder=roundFolder,Map=map,Kills=kills,Minimum=threshold,Full=complete&&startedAtFreeze,LastTotal=rounds.LastOwnTotal,Round=number,EndRound=rounds.LastObservedRound,Created=DateTime.UtcNow};
        // Between rounds the encoder keeps running and only the file is switched: no NVENC restart per round.
        if(rounds.WaitingForNextRound){threshold=settings.MinimumKills;roundFolder=settings.SaveFolder;try{clip.File=engine.Split(Path.Combine(roundFolder,".roundclip-temp"));}finally{prearmed=engine.Recording;}if(prearmed)Report("Recording next round from its start · "+threshold+"K minimum");}
        else clip.File=engine.Stop();
        if(clip.File==null)return;
        if(!rounds.LastPayloadOwn){pending.Add(clip);Report("Round recorded - checking your final kills after respawn");Log.Write("Pending kill verification: round="+number+", seen="+kills+", lastOwnTotal="+clip.LastTotal);return;}
        Save(clip,kills);
    }
    // File errors keep the MKV in .roundclip-temp and never restart capture.
    void Save(PendingClip p,int kills){try{FinishClip(p,kills);alerts.Resolve("save");}catch(Exception e){NotifyError("Could not save the clip; its recording stays in .roundclip-temp. "+e.Message,"save");Log.Write(e.ToString());}}
    void ResolvePending(GameState state){
        if(!state.OwnPlayer||state.TotalKills<0)return;
        for(int i=pending.Count-1;i>=0;i--){var p=pending[i];if(state.Map!=p.Map)continue;bool oldOver=state.Phase=="over"&&state.Round==p.EndRound;if(!oldOver&&state.Round!=Math.Max(p.Round+1,p.EndRound))continue;
            int resolved;bool sameOver=state.Phase=="over"&&state.Round==p.EndRound;
            if(!KillRecovery.TryResolve(p.Kills,p.LastTotal,state.TotalKills,state.RoundKills,sameOver,out resolved))continue;
            pending.RemoveAt(i);Log.Write("Reconciled round "+p.Round+": "+p.Kills+" -> "+resolved+" kills using own total "+state.TotalKills);Save(p,resolved);
        }
    }
    void FlushUnverified(DateTime now,bool force){
        for(int i=pending.Count-1;i>=0;i--){var p=pending[i];if(!force&&now-p.Created<TimeSpan.FromSeconds(30))continue;pending.RemoveAt(i);
            try{string folder=Path.Combine(p.Folder,"Recovered","Unverified");Directory.CreateDirectory(folder);
                string mp4=Mp4Exporter.Export(p.File);string path=Path.Combine(folder,"round-"+(p.Round+1)+"-"+Guid.NewGuid().ToString("N")+".mp4");File.Move(mp4,path);File.Delete(p.File);
                Log.Write("Saved unverified round: "+path);Report("Saved round for review - final kills unavailable");if(Saved!=null)Saved("Saved round - kill count unverified",path);
            }catch(Exception e){NotifyError("Could not save the clip; its recording stays in .roundclip-temp. "+e.Message,"save");Log.Write(e.ToString());}
        }
    }
    void FinishClip(PendingClip p,int kills){
        if(kills<p.Minimum){File.Delete(p.File);Report("Round ended - "+kills+"K - below your "+p.Minimum+"K minimum");return;}
        string folder=p.Full?p.Folder:Path.Combine(p.Folder,"Recovered");Directory.CreateDirectory(folder);
        string mp4=Mp4Exporter.Export(p.File);string path=ClipFiles.Move(mp4,folder,kills,p.Full);File.Delete(p.File);
        Log.Write("Saved "+path);Report((p.Full?"Clipped full ":"Recovered interrupted ")+kills+"K");if(Saved!=null)Saved((p.Full?"Clipped full ":"Recovered interrupted ")+kills+"K",path);
    }

    void UpdateStatus(){if(!enabled)return;if(rounds.Active)Report(engine!=null&&engine.Recording?"Recording full round "+(rounds.Number+1)+" · "+rounds.Kills+"K / "+threshold+"K minimum":rounds.InFreeze?"Preparing CS2 capture for this round":"Waiting for next round to capture it in full");else if(lastGsi!=DateTime.MinValue)Report("CS2 connected · waiting for next match round");}
    void Report(string text){if(lastStatus==text)return;lastStatus=text;Log.Write("Status: "+text);if(Status!=null)Status(text);}
    // An ongoing alert is reported once, not on every tick.
    void NotifyError(string text,string key="capture"){if(alerts.IsActive(key))return;Report(text);if(!alerts.ShouldNotify(key,DateTime.UtcNow))return;if(Error!=null)Error(text);Log.Write(text);}
    // Restart libobs (new D3D device + NVENC) only when the engine itself is broken.
    void Fail(Exception e){lastError=DateTime.UtcNow;alerts.Resolve("capture");NotifyError(e.Message);Log.Write(e.ToString());try{rounds.Reset();CancelPrepared();}catch(Exception nested){Log.Write(nested.Message);}if(engine!=null&&(!engine.Healthy||engine.Recording)){try{engine.Dispose();}catch(Exception nested){Log.Write(nested.Message);}engine=null;}else if(engine!=null)engine.Detach();}
    public void Dispose(){stop=true;work.CompleteAdding();if(server!=null)server.Dispose();thread.Join(16000);}
}
}
