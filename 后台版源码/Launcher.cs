using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// 由微信生成的快捷方式含小程序启动协议，交给 Windows 解析。
static class Launcher {
    internal const string Shortcut="雷霆战机：集结.lnk";
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);

    static bool Present(){
        IntPtr found=IntPtr.Zero;
        int count=0;
        Native.EnumWindows(delegate(IntPtr h,IntPtr _){
            if(!Native.IsWindowVisible(h) || Native.Class(h)!="Chrome_WidgetWin_0" ||
               Native.Title(h)!="雷霆战机：集结") return true;
            try{
                using(var p=Process.GetProcessById(Native.Pid(h))){
                    if(!String.Equals(p.ProcessName,"WeChatAppEx",StringComparison.OrdinalIgnoreCase))return true;
                }
                count++;found=h;
            } catch(ArgumentException){} catch(InvalidOperationException){}
            return true;
        },IntPtr.Zero);
        if(count>1)throw new Exception("发现多个游戏窗口，请只保留一个。");
        if(found==IntPtr.Zero)return false;
        if(Native.IsIconic(found)) ShowWindowAsync(found,9);
        return true;
    }

    static void OpenShortcut(string path){
        var info=new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)};
        using(var process=Process.Start(info)){}
    }

    internal static bool Open(string dir,Func<bool> present,Action<string> open,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(present())return false;
        string path=Path.Combine(dir,Shortcut);
        if(!File.Exists(path))throw new FileNotFoundException("请把「"+Shortcut+"」复制到本版程序旁。");
        token.ThrowIfCancellationRequested();open(path);
        return true;
    }

    public static Game Connect(CancellationToken token,Action<string> status,out bool launched){
        launched=Open(Settings.folder,Present,OpenShortcut,token);
        status(launched?"已请求微信打开游戏，正在等待画面…":"检测到游戏已打开，正在连接…");
        Settings settings=Settings.Load();
        var timer=Stopwatch.StartNew();
        Exception last=null;
        do{
            token.ThrowIfCancellationRequested();
            try{
                var game=new Game(settings);
                using(var frame=game.Capture()){}
                return game;
            }catch(Exception ex){last=ex;}
            Mouse.Wait(400,token);
        }while(timer.Elapsed.TotalSeconds<(launched?40:5));
        if(launched)throw new Exception("游戏尚未就绪，请检查微信登录状态及快捷方式，进入游戏后刷新画面。");
        throw new Exception("无法连接。"+last.Message);
    }
}
