using System;
namespace RoundClip {
internal static class KillRecovery {
    public static bool TryResolve(int seen,int previousTotal,int total,int currentRoundKills,bool sameRoundOver,out int kills){
        kills=seen;
        if(previousTotal<0||total<previousTotal||(!sameRoundOver&&currentRoundKills<0))return false;
        int missed=total-previousTotal-(sameRoundOver?0:currentRoundKills);
        if(missed<0)return false;
        kills=seen+missed;return true;
    }
}
}
