using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows.Forms;

internal sealed class CaptureFixture : Form {
    readonly Timer timer=new Timer{Interval=16};int frame;SoundPlayer sound;
    [STAThread]static void Main(string[] args){Application.EnableVisualStyles();Application.Run(new CaptureFixture(args.Length>0?880:440));}
    CaptureFixture(int hz){Text="RoundClip generated capture fixture "+hz+" Hz";ClientSize=new Size(960,540);DoubleBuffered=true;StartPosition=FormStartPosition.Manual;Location=hz==440?new Point(80,80):new Point(1100,80);
        var ms=new MemoryStream();var w=new BinaryWriter(ms);int samples=48000;w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+samples*2);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(samples);w.Write(samples*2);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(samples*2);for(int i=0;i<samples;i++)w.Write((short)(Math.Sin(2*Math.PI*hz*i/samples)*6000));ms.Position=0;sound=new SoundPlayer(ms);Shown+=(s,e)=>sound.PlayLooping();FormClosed+=(s,e)=>{sound.Stop();sound.Dispose();ms.Dispose();};timer.Tick+=(s,e)=>{frame++;Invalidate();};timer.Start();
    }
    protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Color.FromArgb(20,42,80));using(var b=new SolidBrush(Color.FromArgb(99,232,177)))e.Graphics.FillRectangle(b,(frame*8)%900,100,60,260);using(var f=new Font("Segoe UI",25,FontStyle.Bold))e.Graphics.DrawString("Generated video + process audio",f,Brushes.White,30,30);}
}
