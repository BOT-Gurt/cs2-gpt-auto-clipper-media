using System;
using System.Collections.Generic;

namespace RoundClip {
public sealed class GameState {
    public string Map="",MapPhase="",Phase="",ProviderId="",PlayerId="",Activity="",Team="";
    public int Round,RoundKills=-1,TotalKills=-1;
    public long Timestamp;
    public static GameState Parse(string json){
        var d=Settings.Json.DeserializeObject(json) as Dictionary<string,object>;if(d==null)throw new FormatException("Expected object");return Parse(d);
    }
    public static GameState Parse(Dictionary<string,object> d){
        return new GameState{Map=S(d,"map","name"),MapPhase=S(d,"map","phase"),Phase=S(d,"round","phase"),Round=N(d,"map","round",-1),ProviderId=S(d,"provider","steamid"),PlayerId=S(d,"player","steamid"),Activity=S(d,"player","activity"),Team=S(d,"player","team"),RoundKills=N(d,"player","state","round_kills",-1),TotalKills=N(d,"player","match_stats","kills",-1),Timestamp=N(d,"provider","timestamp",0)};
    }
    public static object At(Dictionary<string,object>d,params string[] keys){object v=d;foreach(var k in keys){var obj=v as Dictionary<string,object>;if(obj==null||!obj.TryGetValue(k,out v))return null;}return v;}
    static string S(Dictionary<string,object>d,params string[] keys){return Convert.ToString(At(d,keys));}
    static int N(Dictionary<string,object>d,string a,string b,int fallback){object v=At(d,a,b);return v==null?fallback:Convert.ToInt32(v);}
    static int N(Dictionary<string,object>d,string a,string b,string c,int fallback){object v=At(d,a,b,c);return v==null?fallback:Convert.ToInt32(v);}
    public bool OwnPlayer {get{return ProviderId!=""&&ProviderId==PlayerId&&(Activity=="playing"||Activity=="textinput")&&(Team=="CT"||Team=="T");}}
}
public sealed class RoundTracker {
    public event Action Begin;
    public event Action<int,bool,string,int> End;
    public bool Active {get;private set;}
    public bool InFreeze {get;private set;}
    public int Kills {get;private set;}
    public string Map {get;private set;}
    public int Number {get;private set;}
    DateTime? over;
    long lastTimestamp;
    bool hasFreeze,boundaryKnown;
    string boundaryMap="",lastMapPhase="";
    public bool CanCaptureFromStart {get{return Active&&hasFreeze;}}
    public bool WaitingForNextRound {get{return !Active&&boundaryKnown;}}
    int lastTotal=-1;
    public int LastOwnTotal {get{return lastTotal;}}
    public int LastObservedRound {get;private set;}
    public bool LastPayloadOwn {get;private set;}
    public void Push(GameState s,DateTime now){
        if(s.Timestamp>0&&s.Timestamp<lastTimestamp)return;if(s.Timestamp>0)lastTimestamp=s.Timestamp;
        lastMapPhase=s.MapPhase;LastObservedRound=s.Round;LastPayloadOwn=s.OwnPlayer;
        if(boundaryKnown&&(s.Map!=boundaryMap||s.MapPhase!="live"))boundaryKnown=false;
        if(!Active&&s.MapPhase=="live"&&s.Phase=="over"){boundaryKnown=true;boundaryMap=s.Map;return;}
        bool finalRound=Active&&s.Map==Map&&s.MapPhase=="gameover";
        if((s.MapPhase!="live"&&!finalRound)||s.Map==""||s.Round<0){if(Active){if(over.HasValue)Finish(true);else Finish(false);}lastTotal=-1;return;}
        if(Active&&Map!=s.Map)Finish(false);
        bool isFreeze=s.Phase=="freezetime";
        bool newRound=!Active&&(isFreeze||s.Phase=="live");
        if(Active&&((isFreeze&&(!InFreeze||s.Round!=Number))||(s.Phase=="live"&&over.HasValue))){Finish(true);newRound=true;}
        if(newRound){Active=true;InFreeze=isFreeze;hasFreeze=isFreeze||(boundaryKnown&&boundaryMap==s.Map);boundaryKnown=false;Kills=0;Map=s.Map;Number=s.Round;over=null;if(Begin!=null)Begin();}
        if(!Active)return;
        if(s.OwnPlayer){
            if(!isFreeze){if(s.RoundKills>=0)Kills=Math.Max(Kills,s.RoundKills);
            else if(s.TotalKills>=0&&lastTotal>=0&&s.TotalKills>=lastTotal)Kills+=s.TotalKills-lastTotal;}
            if(s.TotalKills>=0)lastTotal=s.TotalKills;
        }
        InFreeze=isFreeze;
        if((s.Phase=="over"||finalRound)&&!over.HasValue)over=now;
    }
    public void Tick(DateTime now){if(over.HasValue&&now-over.Value>=TimeSpan.FromSeconds(3))Finish(true);}
    public void Reset(){if(Active)Finish(false);over=null;boundaryKnown=false;lastTotal=-1;lastTimestamp=0;}
    void Finish(bool complete){int k=Kills;bool full=complete&&hasFreeze;string map=Map;int n=Number;Active=false;InFreeze=false;over=null;boundaryKnown=complete&&lastMapPhase=="live";boundaryMap=map;if(End!=null)End(k,full,map,n);}
}
}
