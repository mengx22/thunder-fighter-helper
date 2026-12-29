using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;

class Test : IGame {
    Settings s;
    List<int[]> clicks=new List<int[]>();
    int drags;
    Queue<bool> screens=new Queue<bool>();
    public void Check(){}
    public void Gesture(int[] a,int[] b,CancellationToken token){
        if(b!=null){Assert(a==s.move_before && b==s.move_after,"drag");drags++;}
        else {clicks.Add(a);if(a==s.friend_competition && clicks.Count>1) throw new OperationCanceledException();}
    }
    public bool Detect(Pattern p){return screens.Dequeue();}
    static void Assert(bool condition,string text){if(!condition) throw new Exception(text);}
    void Simulate(){
        s=Settings.Load();
        var runner=new Runner(s,this,CancellationToken.None,delegate{},delegate{});
        foreach(bool ok in new bool[]{true,false,false,true}) screens.Enqueue(ok);
        runner.Run(1,false,false);
        Assert(drags==1 && screens.Count==0 && clicks[0]==s.endless_mode && clicks[1]==s.world_competition &&
            clicks[7]==s.re_match && clicks[clicks.Count-1]==s.back && clicks.Count==19,"world");
        clicks.Clear();screens.Enqueue(true);
        try{runner.Run(0,false,true);}catch(OperationCanceledException){}
        Assert(drags==2 && clicks[0]==s.friend_competition && clicks.Count==15,"friend");
        clicks.Clear();screens.Enqueue(false);screens.Enqueue(true);
        try{runner.Run(1,true,true);}catch(OperationCanceledException){}
        Assert(drags==3 && clicks[clicks.Count-1]==s.friend_competition,"transition");
        Console.WriteLine("world / retry / friend / switch OK");
    }
    class Receiver : NativeWindow, IDisposable {
        public int downs,ups,moves,last;
        public Receiver(){CreateHandle(new CreateParams{Parent=new IntPtr(-3)});}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x201) downs++;
            if(m.Msg==0x202){ups++;last=(int)m.LParam;}
            if(m.Msg==0x200 && (int)m.WParam==1)moves++;
            base.WndProc(ref m);
        }
        public void Dispose(){DestroyHandle();}
    }
    static void Dispatch(){
        using(var r=new Receiver()){
            Point a=new Point(220,685),b=new Point(192,687);
            var token=CancellationToken.None;
            Mouse.Gesture(r.Handle,a,a,false,token,delegate{},()=>true);
            Mouse.Gesture(r.Handle,a,b,true,token,delegate{},()=>true);
            Application.DoEvents();
            Assert(r.downs==2 && r.ups==2 && r.moves==15 && r.last==(b.Y<<16)+b.X,"message delivery");
            using(var c=new CancellationTokenSource()){
                int call=0;
                try {Mouse.Gesture(r.Handle,a,b,true,c.Token,delegate{if(++call==6)c.Cancel();},()=>true);}
                catch(OperationCanceledException){}
                Application.DoEvents();
                Assert(r.downs==3 && r.ups==3 && r.moves==18,"cancel release");
            }
        }
        Console.WriteLine("isolated HWND click / drag / cancel OK");
    }
    static void LaunchTests(){
        int opens=0;
        Action<string> stub=delegate(string path){
            Assert(Path.IsPathRooted(path) && Path.GetFileName(path)==Launcher.Shortcut && File.Exists(path),"shortcut");
            opens++;
        };
        var none=CancellationToken.None;
        string realFolder=Settings.folder;
        string launchFolder=Path.Combine(Path.GetTempPath(),"ThunderLaunch-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(launchFolder);
        File.WriteAllText(Path.Combine(launchFolder,Launcher.Shortcut),"isolated test placeholder");
        try{
        Settings.folder=launchFolder;
        Assert(!Launcher.Open(Settings.folder,()=>true,stub,none) && opens==0,"no duplicate");
        Assert(Launcher.Open(Settings.folder,()=>false,stub,none) && opens==1,"launch once");
        bool missing=false,cancelled=false;
        try{Launcher.Open(Path.Combine(Settings.folder,"missing"),()=>false,stub,none);}
        catch(FileNotFoundException){missing=true;}
        try{Launcher.Open(Settings.folder,()=>false,stub,new CancellationToken(true));}
        catch(OperationCanceledException){cancelled=true;}
        Assert(missing && cancelled && opens==1,"cancel or missing");
        }finally{
            Settings.folder=realFolder;File.Delete(Path.Combine(launchFolder,Launcher.Shortcut));Directory.Delete(launchFolder);
        }
        using(var form=new App()){
            int found=0;
            ComboBox modes=null;NumericUpDown dash=null,rounds=null,qty=null;Button save=null;
            foreach(Control c in form.Controls)if(c is Button && c.Text=="启动游戏"){
                found++;Assert(c.Enabled && form.ClientRectangle.Contains(c.Bounds),"button bounds");
                foreach(Control other in form.Controls)if(other!=c)Assert(!other.Bounds.IntersectsWith(c.Bounds),"launch overlap");
            }
            Assert(found==1,"launch button");
            foreach(Control c in form.Controls){
                if(c is ComboBox && ((ComboBox)c).Items.Contains("自动循环（三阶段）"))modes=(ComboBox)c;
                if(c is Button && c.Text=="保存时长")save=(Button)c;
                if(c is NumericUpDown){
                    var n=(NumericUpDown)c;
                    if(n.Maximum==600)dash=n;
                    if(n.Maximum==999)rounds=n;
                    if(n.Maximum==3)qty=n;
                }
            }
            Assert(modes!=null && save!=null && dash!=null && rounds!=null && qty!=null,"mode controls");
            string previous=Settings.folder;
            string scratch=Path.Combine(Path.GetTempPath(),"ThunderDashUI-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            try{
                Settings.folder=scratch;
                dash.Value=45;
                typeof(Button).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(save,new object[]{EventArgs.Empty});
                Assert(DashSetting.Read(30)==45,"dash save button");
            }finally{
                Settings.folder=previous;File.Delete(Path.Combine(scratch,"冲刺时长.txt"));Directory.Delete(scratch);
            }
            modes.SelectedIndex=4;
            Assert(!rounds.Enabled&&!qty.Enabled&&dash.Enabled&&save.Enabled,"automatic setup");
            modes.SelectedIndex=1;
            Assert(rounds.Enabled&&qty.Enabled,"manual flash setup");
            modes.SelectedIndex=0;
            Assert(rounds.Enabled&&!qty.Enabled,"normal setup");
        }
        Console.WriteLine("launcher shortcut / existing game / missing file / cancellation / UI bounds OK");
    }
    [STAThread] static int Main(string[] args){
        try{
            Settings.folder=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
            Native.SetProcessDPIAware();
            if(args.Length==1 && args[0]=="preview"){
                var s=Settings.Load();
                using(var frame=new Game(s).Capture()){
                    var sw=Stopwatch.StartNew();
                    Console.WriteLine("Preview {0}x{1}, dash={2}, cha={3}, pipei={4}, elapsed={5}ms",
                        frame.Width,frame.Height,s.dash_time,new Pattern("cha.png").Matches(frame),
                        new Pattern("pipei.png").Matches(frame),sw.ElapsedMilliseconds);
                }
                return 0;
            }
            Application.EnableVisualStyles();
            if(args.Length==1 && args[0]=="ui"){
                using(var app=new App()){
                    var handle=app.Handle;
                    typeof(Form).GetMethod("OnShown",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(app,new object[]{EventArgs.Empty});
                    var sw=Stopwatch.StartNew();
                    bool success=false;
                    while(sw.ElapsedMilliseconds<8000 && !success){
                        Application.DoEvents();
                        foreach(Control c in app.Controls){
                            if(c is ComboBox && ((ComboBox)c).Items.Contains("自动循环（三阶段）"))Assert(((ComboBox)c).SelectedIndex==0,"default mode");
                            if(c is NumericUpDown && ((NumericUpDown)c).Minimum==1) Assert(((NumericUpDown)c).Value==1,"count");
                            if(c is PictureBox && ((PictureBox)c).Image!=null) success=true;
                            if(c is Label && c.Text.StartsWith("已停止")) throw new Exception(c.Text);
                        }
                        Thread.Sleep(20);
                    }
                    Assert(success,"preview timed out");
                    Button launch=null;
                    foreach(Control c in app.Controls)if(c.Text=="启动游戏")launch=(Button)c;
                    while(launch!=null && !launch.Enabled && sw.ElapsedMilliseconds<10000){
                        Application.DoEvents();Thread.Sleep(25);
                    }
                    Assert(launch!=null&&launch.Enabled,"button enabled");
                    typeof(Button).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(launch,new object[]{EventArgs.Empty});
                    Assert(!launch.Enabled,"busy");
                    sw.Restart();
                    while(sw.ElapsedMilliseconds<10000&&!launch.Enabled){Application.DoEvents();Thread.Sleep(25);}
                    bool connected=false;
                    foreach(Control c in app.Controls)if(c.Text=="游戏已打开，已刷新预览。")connected=true;
                    Assert(connected&&launch.Enabled,"running game attach");
                    Console.WriteLine("UI startup / actual button / reuse window / game preview OK");
                }
                return 0;
            }
            if(args.Length==1 && args[0]=="layout"){
                using(var app=new App()) using(var b=new Bitmap(app.Width,app.Height)){
                    using(var g=Graphics.FromImage(b)){
                        g.Clear(app.BackColor);
                        foreach(Control c in app.Controls) {
                            using(var component=new Bitmap(c.Width,c.Height)){
                                c.DrawToBitmap(component,new Rectangle(0,0,c.Width,c.Height));
                                g.DrawImageUnscaled(component,c.Left,c.Top);
                            }
                        }
                    }
                    b.Save(Path.Combine("后台版源码","界面测试.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                return 0;
            }
            Settings.config=Path.Combine(Settings.folder,"后台版默认坐标.json");
            foreach(string file in new[]{"cha.png","pipei.png"}){
                Pattern pattern=new Pattern(file);
                using(var frame=new Bitmap(500,900)) using(var t=new Bitmap(Path.Combine(Settings.folder,file))) using(var g=Graphics.FromImage(frame)){
                    g.Clear(Color.DarkBlue);Assert(!pattern.Matches(frame),"blank");
                    g.DrawImageUnscaled(t,500-t.Width,900-t.Height);Assert(pattern.Matches(frame),file);
                }
            }
            Console.WriteLine("both patterns OK");
            LaunchTests();new Test().Simulate();Dispatch();FlowTests.Run();AutoTests.Run();
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
