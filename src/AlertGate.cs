using System;
using System.Collections.Generic;
namespace RoundClip {
internal sealed class AlertGate {
    readonly HashSet<string> active=new HashSet<string>();
    readonly Dictionary<string,DateTime> last=new Dictionary<string,DateTime>();
    public bool ShouldNotify(string key,DateTime now){if(!active.Add(key))return false;DateTime previous;if(last.TryGetValue(key,out previous)&&now-previous<TimeSpan.FromMinutes(2))return false;last[key]=now;return true;}
    public bool IsActive(string key){return active.Contains(key);}
    public void Resolve(string key){active.Remove(key);}
    public void ResolveAll(){active.Clear();}
}
}
