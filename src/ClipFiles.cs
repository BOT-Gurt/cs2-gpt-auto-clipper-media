using System;
using System.IO;
namespace RoundClip {
internal static class ClipFiles {
    public static void EnsureFolders(string root){for(int k=1;k<=7;k++)Directory.CreateDirectory(Path.Combine(root,k+"k"));}
    public static string Move(string source,string folder,int kills,bool full){
        EnsureFolders(folder);folder=Path.Combine(folder,kills+"k");
        Directory.CreateDirectory(folder);
        string stem=kills+"k"+(full?"":" (interrupted)");
        for(int n=1;;n++){string path=Path.Combine(folder,stem+(n==1?"":" ("+n+")")+Path.GetExtension(source));if(File.Exists(path))continue;try{File.Move(source,path);return path;}catch(IOException){if(!File.Exists(path))throw;}}
    }
}
}
