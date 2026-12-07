using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace RoundClip {
internal static class Program {
    [STAThread] static int Main(string[] args){
        if(args.Contains("--probe"))return Probe.Run();
        if(args.Contains("--probe-window"))return Probe.Run(true);
        if(args.Contains("--test-notification")){try{using(var signal=EventWaitHandle.OpenExisting("Local\\CS2RoundClip.NotifyTest-"+Environment.UserName))signal.Set();return 0;}catch(WaitHandleCannotBeOpenedException){return 1;}}
        bool created;using(var mutex=new Mutex(true,"Local\\CS2RoundClip-"+Environment.UserName,out created)){
            if(!created){MessageBox.Show("CS2 RoundClip is already running. Open it from the hidden icons area of your taskbar.","CS2 RoundClip");return 0;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException+=(s,e)=>{Log.Write(e.Exception.ToString());MessageBox.Show(e.Exception.Message,"RoundClip error");};
            Application.Run(new MainForm(true));Log.Close();return 0;
        }
    }
}
internal sealed class MainForm : Form {
    readonly Color bg=Color.FromArgb(17,20,27),card=Color.FromArgb(25,30,40),muted=Color.FromArgb(158,170,188),accent=Color.FromArgb(99,232,177);
    Settings settings;Controller controller;NotifyIcon tray;Label status,last,folder;ComboBox minimum;CheckBox auto,enabled;bool exiting,notificationError,initializing=true;string latest="";EventWaitHandle testSignal;RegisteredWaitHandle testWait;
    public MainForm(bool hidden){
        settings=Settings.Load();if(settings.GameFolder=="")settings.GameFolder=GameIntegration.FindGame();
        Text="CS2 RoundClip";ClientSize=new Size(740,646);MinimumSize=MaximumSize=Size;StartPosition=FormStartPosition.CenterScreen;BackColor=bg;ForeColor=Color.White;Font=new Font("Segoe UI",10);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;Icon=SystemIcons.Application;
        AddLabel(this,"ROUNDCLIP",30,22,350,40,24,Color.White,FontStyle.Bold);AddLabel(this,"COUNTER-STRIKE 2  /  FULL ROUND HIGHLIGHTS",32,66,670,24,9,muted,FontStyle.Regular);
        var state=PanelAt(30,109,680,104);AddLabel(state,"CAPTURE STATUS",20,13,620,22,9,accent,FontStyle.Bold);status=AddLabel(state,"Starting…",20,39,638,49,11,Color.White,FontStyle.Regular);
        var options=PanelAt(30,229,680,161);AddLabel(options,"Keep rounds with at least",20,19,330,27,12,Color.White,FontStyle.Bold);
        minimum=new ComboBox{Left=490,Top=17,Width=165,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=bg,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};minimum.Items.AddRange(new object[]{"1 kill / 1K","2 kills / 2K","3 kills / 3K","4 kills / 4K","5 kills / 5K"});minimum.SelectedIndex=settings.MinimumKills-1;options.Controls.Add(minimum);
        AddLabel(options,"1920 × 1080  ·  60 FPS  ·  NVIDIA NVENC",20,58,630,25,11,accent,FontStyle.Regular);
        AddLabel(options,"CS2 window + CS2 audio only  ·  microphone off  ·  desktop audio off",20,91,640,24,9,muted,FontStyle.Regular);
        AddLabel(options,"Includes freeze time, the full round, and 3 seconds after round end.",20,123,640,24,9,muted,FontStyle.Regular);
        var storage=PanelAt(30,406,680,80);AddLabel(storage,"SAVE CLIPS TO",20,9,510,21,9,muted,FontStyle.Bold);folder=AddLabel(storage,settings.SaveFolder,20,35,520,33,10,Color.White,FontStyle.Regular);folder.AutoEllipsis=true;ButtonAt(storage,"Change",558,24,98,33,ChooseFolder);
        enabled=new CheckBox{Left=32,Top=505,Width=290,Text="Auto clip qualifying rounds",Checked=settings.Enabled,ForeColor=Color.White,AutoSize=false};Controls.Add(enabled);
        auto=new CheckBox{Left=355,Top=505,Width=350,Text="Start with Windows (in the tray)",Checked=Settings.AutoStart,ForeColor=Color.White};Controls.Add(auto);
        last=AddLabel(this,"Clips are saved as MP4 (H.264 + AAC) for sharing.",32,541,670,24,9,muted,FontStyle.Regular);last.AutoEllipsis=true;
        ButtonAt(this,"Open clips",30,584,131,36,(s,e)=>OpenFolder(settings.SaveFolder));
        ButtonAt(this,"Diagnostics",320,584,131,36,(s,e)=>OpenFolder(Settings.DataFolder));ButtonAt(this,"Hide to tray",559,584,151,36,(s,e)=>Hide());
        var menu=new ContextMenuStrip{ShowCheckMargin=true};
        var menuStatus=new ToolStripMenuItem("Starting…"){Enabled=false};menu.Items.Add(menuStatus);
        menu.Items.Add(new ToolStripMenuItem("1080p · 60 FPS · CS2 audio only"){Enabled=false});menu.Items.Add(new ToolStripSeparator());
        var menuEnabled=new ToolStripMenuItem("Auto clipping enabled",null,(s,e)=>enabled.Checked=!enabled.Checked);menu.Items.Add(menuEnabled);
        var killsMenu=new ToolStripMenuItem("Minimum kills");
        for(int i=1;i<=5;i++){int kills=i;var item=new ToolStripMenuItem(i+"K — "+i+(i==1?" kill":" kills"),null,(s,e)=>minimum.SelectedIndex=kills-1);killsMenu.DropDownItems.Add(item);}menu.Items.Add(killsMenu);
        var menuStartup=new ToolStripMenuItem("Start with Windows",null,(s,e)=>auto.Checked=!auto.Checked);menu.Items.Add(menuStartup);
        menu.Items.Add(new ToolStripSeparator());menu.Items.Add("Open clips folder",null,(s,e)=>OpenFolder(settings.SaveFolder));
        var changeFolder=new ToolStripMenuItem("Change save folder…",null,ChooseFolder);menu.Items.Add(changeFolder);
        menu.Items.Add("Test notification",null,(s,e)=>Notify("RoundClip notification test","Notifications are working. Saved clips will appear here with their kill count.",false));
        menu.Items.Add("Diagnostics",null,(s,e)=>OpenFolder(Settings.DataFolder));
        menu.Items.Add("More settings…",null,(s,e)=>ShowWindow());menu.Items.Add(new ToolStripSeparator());menu.Items.Add("Quit",null,(s,e)=>{exiting=true;Close();});
        menu.Opening+=(s,e)=>{menuStatus.Text=status.Text;menuEnabled.Checked=enabled.Checked;menuStartup.Checked=Settings.AutoStart;killsMenu.Text="Minimum kills: "+(minimum.SelectedIndex+1)+"K";for(int i=0;i<5;i++)((ToolStripMenuItem)killsMenu.DropDownItems[i]).Checked=i==minimum.SelectedIndex;changeFolder.ToolTipText=settings.SaveFolder;};
        tray=new NotifyIcon{Icon=Icon,Text="CS2 RoundClip",Visible=true,ContextMenuStrip=menu};tray.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left){SetForegroundWindow(Handle);menu.Show(Cursor.Position);}};tray.BalloonTipClicked+=(s,e)=>{if(notificationError){OpenFolder(Settings.DataFolder);return;}if(latest!=""&&File.Exists(latest))Process.Start("explorer.exe","/select,\""+latest+"\"");else OpenFolder(settings.SaveFolder);};
        minimum.SelectedIndexChanged+=(s,e)=>SaveOptions();enabled.CheckedChanged+=(s,e)=>SaveOptions();auto.CheckedChanged+=(s,e)=>{try{Settings.SetAutoStart(auto.Checked);}catch(Exception ex){ShowError(ex.Message);}};
        controller=new Controller(settings);controller.Status+=text=>Ui(()=>{status.Text=text;tray.Text=text.Length>63?text.Substring(0,63):text;});controller.Saved+=(text,path)=>Ui(()=>{notificationError=false;latest=path;last.Text=Path.GetFileName(path);Notify(text,"Saved "+Path.GetFileName(path)+" to "+Path.GetDirectoryName(path),false);});controller.Error+=text=>Ui(()=>{notificationError=true;Notify("RoundClip needs attention",text,true);});
        initializing=false;var windowHandle=Handle;
        testSignal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\CS2RoundClip.NotifyTest-"+Environment.UserName);
        testWait=ThreadPool.RegisterWaitForSingleObject(testSignal,(s,t)=>Ui(()=>Notify("RoundClip notification test","Notifications are working. Saved clips will appear here with their kill count.",false)),null,Timeout.Infinite,false);
        controller.Start();
        Shown+=(s,e)=>{try{ClipFiles.EnsureFolders(settings.SaveFolder);settings.Save();}catch(Exception ex){ShowError(ex.Message);}if(hidden)Hide();};
        tray.BalloonTipShown+=(s,e)=>Log.Write("Windows notification displayed");
        FormClosing+=(s,e)=>{if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}tray.Visible=false;testWait.Unregister(null);testSignal.Dispose();controller.Dispose();tray.Dispose();};
    }
    void Notify(string title,string message,bool error){
        notificationError=error;Log.Write("Notification requested: "+title+" | "+message);
        tray.ShowBalloonTip(6000,title,message,error?ToolTipIcon.Warning:ToolTipIcon.Info);
    }
    void Ui(Action a){if(IsDisposed||Disposing)return;try{BeginInvoke(a);}catch(InvalidOperationException){}}
    void ShowWindow(){Show();WindowState=FormWindowState.Normal;Activate();}
    Panel PanelAt(int x,int y,int w,int h){var p=new Panel{Left=x,Top=y,Width=w,Height=h,BackColor=card};Controls.Add(p);return p;}
    static Label AddLabel(Control parent,string text,int x,int y,int w,int h,float size,Color color,FontStyle style){var l=new Label{Text=text,Left=x,Top=y,Width=w,Height=h,Font=new Font("Segoe UI",size,style),ForeColor=color};parent.Controls.Add(l);return l;}
    void ButtonAt(Control p,string title,int x,int y,int w,int h,EventHandler click){var b=new Button{Text=title,Left=x,Top=y,Width=w,Height=h,FlatStyle=FlatStyle.Flat,BackColor=card,ForeColor=Color.White,Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=Color.FromArgb(55,67,83);b.Click+=click;p.Controls.Add(b);}
    void SaveOptions(){if(initializing)return;try{ClipFiles.EnsureFolders(settings.SaveFolder);settings.MinimumKills=minimum.SelectedIndex+1;settings.Enabled=enabled.Checked;settings.Save();controller.Apply(settings);}catch(Exception ex){ShowError(ex.Message);}}
    void ChooseFolder(object sender,EventArgs e){using(var dialog=new FolderBrowserDialog{Description="Choose where CS2 rounds are saved",SelectedPath=settings.SaveFolder})if(dialog.ShowDialog()==DialogResult.OK){settings.SaveFolder=dialog.SelectedPath;folder.Text=settings.SaveFolder;SaveOptions();}}
    void ShowError(string message){Log.Write(message);MessageBox.Show(message,"CS2 RoundClip",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    static void OpenFolder(string path){Directory.CreateDirectory(path);Process.Start("explorer.exe","\""+path+"\"");}
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
}
}
