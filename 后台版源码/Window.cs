using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;

class Settings {
    public int[] window_size {get;set;}
    public int dash_time {get;set;}
    public int[] endless_mode {get;set;}
    public int[] friend_competition {get;set;}
    public int[] world_competition {get;set;}
    public int[] gold_field {get;set;}
    public int[] attack_match {get;set;}
    public int[] re_match {get;set;}
    public int[] crash_x {get;set;}
    public int[] claim_chest {get;set;}
    public int[] @continue {get;set;}
    public int[] back {get;set;}
    public int[] move_before {get;set;}
    public int[] move_after {get;set;}
    public static string folder=AppDomain.CurrentDomain.BaseDirectory;
    public static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"ThunderFighter","settings.json");
    public static Settings Load(){
        string file=File.Exists(config)?config:Path.Combine(folder,"后台版默认坐标.json");
        Settings s=new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(file));
        if(s==null || s.window_size==null || s.window_size.Length!=2 ||
           s.window_size[0]<200 || s.window_size[1]<400 || s.window_size[0]>2048 || s.window_size[1]>4096 ||
           s.dash_time<0 || s.dash_time>600) throw new Exception("请检查原版窗口大小和冲刺时间。");
        foreach(var p in new[]{s.endless_mode,s.friend_competition,s.world_competition,s.gold_field,s.attack_match,
                s.re_match,s.crash_x,s.claim_chest,s.@continue,s.back,s.move_before,s.move_after})
            if(p==null || p.Length!=2 || p[0]<0 || p[1]<0 || p[0]>=s.window_size[0] || p[1]>=s.window_size[1])
                throw new Exception("请在原版重新保存坐标，有坐标缺失或越界。");
        return s;
    }
}

static class Native {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect {public int left,top,right,bottom;}
    public delegate bool EnumProc(IntPtr h,IntPtr arg);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f,IntPtr arg);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h,EnumProc f,IntPtr arg);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int length);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int length);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsChild(IntPtr root,IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool PostMessageW(IntPtr h,uint msg,IntPtr key,IntPtr pos);
    public static string Title(IntPtr h){var s=new StringBuilder(256);GetWindowText(h,s,256);return s.ToString();}
    public static string Class(IntPtr h){var s=new StringBuilder(256);GetClassName(h,s,256);return s.ToString();}
    public static int Pid(IntPtr h){int p; GetWindowThreadProcessId(h,out p);return p;}
    public static void Send(IntPtr h,uint msg,int key,Point p){
        if(h==IntPtr.Zero || !PostMessageW(h,msg,(IntPtr)key,(IntPtr)((p.Y<<16)|(p.X & 65535))))
            throw new Win32Exception(Marshal.GetLastWin32Error(),"后台消息发送失败，请检查窗口权限。");
    }
}

static class Geometry {
    // 以 125% 缩放下的 417×750 窗口作为识图基准，扣除微信标题栏与底边。
    public static Rectangle Field(int w,int h,int dpi){
        int top=(int)Math.Round(44*dpi/96.0),bottom=(int)Math.Round(7*dpi/96.0);
        int height=Math.Min(h-top-bottom,(int)Math.Round((w-24*dpi/96.0)*16/9));
        if(height<300) throw new Exception("游戏内容区过小。");
        int width=(int)Math.Round(height*9.0/16);
        return new Rectangle((w-width)/2,top+(h-top-bottom-height)/2,width,height);
    }
    public static Point Map(int w,int h,int dpi,int[] reference,int[] a){
        var area=Field(w,h,dpi);
        double x=a[0]*417.0/reference[0],y=a[1]*750.0/reference[1];
        return new Point((int)Math.Round(area.Left+(x-15)*area.Width/386.0),
                         (int)Math.Round(area.Top+(y-55)*area.Height/686.0));
    }
    public static Bitmap Normalize(Bitmap raw,int dpi){
        var area=Field(raw.Width,raw.Height,dpi);
        var result=new Bitmap(417,750,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(result)){
            g.DrawImage(raw,new Rectangle(15,55,386,686),area,GraphicsUnit.Pixel);
        }
        return result;
    }
}

interface IGame {
    void Check();
    void Gesture(int[] a,int[] b,CancellationToken token);
    bool Detect(Pattern pattern);
}

class Game : IGame, IPlay {
    const string Title="雷霆战机：集结", Host="Chrome_RenderWidgetHostHWND";
    readonly IntPtr root;
    IntPtr child;
    readonly int pid, width, height, dpi;
    readonly int[] reference;
    public int Width {get{return width;}}
    public int Height {get{return height;}}
    public int Dpi {get{return dpi;}}
    public Game(Settings settings){
        Native.SetThreadDpiAwarenessContext(new IntPtr(-4));
        reference=settings.window_size;
        List<IntPtr> roots=new List<IntPtr>(), children=new List<IntPtr>();
        Native.EnumWindows(delegate(IntPtr h,IntPtr _){
            if(Native.IsWindowVisible(h) && Native.Class(h)=="Chrome_WidgetWin_0" && Native.Title(h)==Title)
                roots.Add(h);
            return true;
        },IntPtr.Zero);
        if(roots.Count!=1) throw new Exception("请打开且只保留一个微信小游戏「"+Title+"」窗口。");
        root=roots[0]; pid=Native.Pid(root);
        using(var proc=Process.GetProcessById(pid))
            if(!proc.ProcessName.Equals("WeChatAppEx",StringComparison.OrdinalIgnoreCase)) throw new Exception("游戏进程不匹配。");
        Native.EnumChildWindows(root,delegate(IntPtr h,IntPtr _){
            if(Native.Class(h)==Host && Native.Pid(h)==pid) children.Add(h);
            return true;
        },IntPtr.Zero);
        if(children.Count!=1) throw new Exception("无法确定游戏绘图窗口，请关闭弹窗或重新打开游戏。");
        child=children[0];
        Native.Rect rect;
        if(!Native.GetWindowRect(root,out rect)) throw new Exception("无法读取游戏尺寸。");
        width=rect.right-rect.left;height=rect.bottom-rect.top;dpi=(int)Native.GetDpiForWindow(root);
        Check();
    }
    public void Resize(int w,int h){
        Check();
        if(w<340 || w>1600 || h<600 || h>3000 || w*1.55>h || w*2.1<h)
            throw new Exception("请使用竖屏尺寸，宽 340–1600，高 600–3000，高宽比 1.55–2.1。");
        if(!Native.SetWindowPos(root,IntPtr.Zero,0,0,w,h,2|4|16|0x4000))
            throw new Exception("调整游戏窗口失败。");
    }
    Native.Rect Bounds(){
        Native.Rect r;
        if(Native.Pid(root)!=pid || Native.Title(root)!=Title)
            throw new Exception("游戏窗口已经关闭或被替换。请重新连接。");
        if(Native.IsIconic(root)){
            // 保留渲染窗口，恢复时不激活，并放在其他窗口后方。
            IntPtr previous=Native.GetForegroundWindow();
            Native.ShowWindowAsync(root,4);
            for(int i=0;i<40 && Native.IsIconic(root);i++)Thread.Sleep(25);
            if(Native.IsIconic(root))throw new Exception("游戏仍处于最小化，无法取得实时画面，请恢复窗口。");
            Native.SetWindowPos(root,new IntPtr(1),0,0,0,0,1|2|16);
            PreserveForeground(previous);
        }
        if(!Native.IsWindowVisible(root))throw new Exception("游戏主窗口被隐藏，请恢复游戏。");
        if(!Native.IsWindowEnabled(root))throw new Exception("游戏被系统对话框禁用，请关闭对应对话框。");
        if(!Native.IsChild(root,child)||Native.Pid(child)!=pid||Native.Class(child)!=Host){
            var candidates=new List<IntPtr>();
            Native.EnumChildWindows(root,delegate(IntPtr handle,IntPtr z){
                if(Native.Class(handle)==Host&&Native.Pid(handle)==pid)candidates.Add(handle);
                return true;
            },IntPtr.Zero);
            if(candidates.Count!=1)throw new Exception("微信正在重建绘图窗口，请稍后重新连接。");
            child=candidates[0];
        }
        if(!Native.IsWindowEnabled(child))throw new Exception("游戏绘图窗口暂时禁用，请等待弹窗关闭。");
        if(!Native.GetWindowRect(root,out r))throw new Exception("无法读取游戏窗口尺寸。");
        int w=r.right-r.left,h=r.bottom-r.top;
        if(w!=width || h!=height || dpi!=Native.GetDpiForWindow(root)) throw new Exception("窗口尺寸或缩放已改变，请刷新后重试。");
        if(w<200||h<300||w>3000||h>4500) throw new Exception("游戏窗口大小异常。");
        return r;
    }
    void PreserveForeground(IntPtr previous){
        if(previous==IntPtr.Zero||previous==root)return;
        for(int i=0;i<8;i++){
            Thread.Sleep(50);
            if(Native.GetForegroundWindow()==root&&Native.IsWindow(previous)&&!Native.IsIconic(previous))
                Native.SetForegroundWindow(previous);
        }
    }
    public void Check(){Bounds();}
    public Bitmap Capture(){
        Bounds();
        Bitmap b=new Bitmap(width,height,PixelFormat.Format24bppRgb);
        try {
            using(Graphics g=Graphics.FromImage(b)){
                var dc=g.GetHdc();
                try {if(!Native.PrintWindow(root,dc,2)) throw new Exception("无法读取后台画面。");}
                finally {g.ReleaseHdc(dc);}
            }
            Bounds();
            int min=255,max=0;
            for(int y=height/5;y<height*4/5;y+=17)
                for(int x=width/6;x<width*5/6;x+=17){
                    var c=b.GetPixel(x,y);int v=(c.R+c.G+c.B)/3;
                    min=Math.Min(min,v);max=Math.Max(max,v);
                }
            if(max-min<15) throw new Exception("后台画面为空，请恢复游戏窗口。");
            return b;
        } catch { b.Dispose(); throw; }
    }
    public Bitmap Standard(){
        using(var raw=Capture()) return Geometry.Normalize(raw,dpi);
    }
    public View Inspect(){using(var b=Standard())return new Vision(b).Read();}
    public void Tap(int x,int y,CancellationToken token){
        var p=Map(new[]{x,y},new[]{417,750});
        IntPtr previous=Native.GetForegroundWindow();
        try{Mouse.Gesture(child,p,p,false,token,Check,delegate{return Native.IsChild(root,child)&&Native.Pid(child)==pid;});}
        finally{PreserveForeground(previous);}
    }
    public void Move(Settings cfg,CancellationToken token){Gesture(cfg.move_before,cfg.move_after,token);}
    public bool Detect(Pattern pattern){
        using(var b=Standard()) using(var sized=new Bitmap(b,reference[0],reference[1]))
            return pattern.Matches(sized);
    }
    Point Map(int[] a,int[] basis=null){
        var r=Bounds();
        Point local=Geometry.Map(width,height,dpi,basis??reference,a);
        Point p=new Point(r.left+local.X,r.top+local.Y);
        Native.Rect client;
        if(!Native.ScreenToClient(child,ref p) || !Native.GetClientRect(child,out client) ||
           p.X<0 || p.Y<0 || p.X>=client.right || p.Y>=client.bottom)
            throw new Exception("坐标超出游戏内容区。");
        return p;
    }
    public void Gesture(int[] a,int[] b,CancellationToken token){
        Point p=Map(a),q=b==null?p:Map(b);
        IntPtr previous=Native.GetForegroundWindow();
        try{Mouse.Gesture(child,p,q,b!=null,token,Check,delegate{return Native.IsChild(root,child) && Native.Pid(child)==pid;});}
        finally{PreserveForeground(previous);}
    }
}

// 只向指定窗口投递消息。取消拖动时也要抬起左键。
static class Mouse {
    public static void Wait(int ms,CancellationToken token){
        if(token.WaitHandle.WaitOne(ms)) token.ThrowIfCancellationRequested();
    }
    public static void Gesture(IntPtr h,Point a,Point b,bool drag,CancellationToken token,Action check,Func<bool> valid){
        token.ThrowIfCancellationRequested(); check();
        Native.Send(h,0x200,0,a); Wait(70,token);
        check(); token.ThrowIfCancellationRequested();
        Point last=a;
        Native.Send(h,0x201,1,a);
        try {
            Wait(70,token);
            if(drag) for(int i=1;i<=15;i++){
                check(); token.ThrowIfCancellationRequested();
                last=new Point(a.X+(b.X-a.X)*i/15,a.Y+(b.Y-a.Y)*i/15);
                Native.Send(h,0x200,1,last);
                Wait(18,token);
            }
        } finally {if(valid()) Native.Send(h,0x202,0,last);}
    }
}

