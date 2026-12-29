using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

// 灰度归一化互相关。先用分散的像素筛选候选位置，再比较整张模板。
class Pattern {
    readonly int w,h;
    readonly byte[] pixels;
    readonly int[] sample=new int[64];
    readonly double average,norm,sampleMean,sampleNorm;
    static byte[] Gray(Bitmap b){
        int width=b.Width,height=b.Height;
        var data=b.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        var result=new byte[width*height];var line=new byte[width*3];
        try{
            for(int y=0;y<height;y++){
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),line,0,line.Length);
                for(int i=0;i<width;i++) result[y*width+i]=(byte)((line[3*i]*29+line[3*i+1]*150+line[3*i+2]*77)>>8);
            }
        } finally {b.UnlockBits(data);}
        return result;
    }
    public Pattern(string file){
        using(var img=new Bitmap(Path.Combine(Settings.folder,file))){
            w=img.Width;h=img.Height;
            using(var b=new Bitmap(w,h,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(b)) g.DrawImageUnscaled(img,0,0);
                pixels=Gray(b);
            }
        }
        double sum=0,sq=0;
        foreach(int x in pixels){sum+=x;sq+=x*x;}
        average=sum/pixels.Length; norm=Math.Sqrt(sq-sum*average);
        sum=sq=0;
        for(int i=0;i<64;i++){
            int p=((i/8*2+1)*h/16)*w+(i%8*2+1)*w/16;
            sample[i]=p;int x=pixels[p];sum+=x;sq+=x*x;
        }
        sampleMean=sum/64;sampleNorm=Math.Sqrt(sq-sum*sampleMean);
        if(norm<1 || sampleNorm<1) throw new Exception(file+" 缺少可识别的图案。");
    }
    public bool Matches(Bitmap b){
        int width=b.Width,height=b.Height;
        if(width<w || height<h) throw new Exception("识别图大于游戏窗口。");
        byte[] frame=Gray(b);
        int[] offsets=new int[64];
        for(int i=0;i<64;i++) offsets[i]=sample[i]/w*width+sample[i]%w;
        for(int y=0;y<=height-h;y++) for(int x=0;x<=width-w;x++){
            int start=y*width+x,s=0,ss=0,xy=0;
            for(int i=0;i<64;i++){
                int v=frame[start+offsets[i]];
                s+=v;ss+=v*v;xy+=v*pixels[sample[i]];
            }
            double diff=xy-sampleMean*s;
            if(diff<=0 || diff*diff<0.25*sampleNorm*sampleNorm*(ss-s*(double)s/64)) continue;
            long sum=0,sq=0,cross=0;
            for(int row=0,k=0;row<h;row++){
                int q=start+row*width;
                for(int col=0;col<w;col++){
                    int v=frame[q+col];
                    sum+=v;sq+=v*v;cross+=v*pixels[k++];
                }
            }
            double variance=sq-(double)sum*sum/pixels.Length;
            if(variance>0 && cross-sum*average>=0.8*norm*Math.Sqrt(variance)) return true;
        }
        return false;
    }
}

class Runner {
    readonly Settings s;
    readonly IGame game;
    readonly CancellationToken token;
    readonly Action<string> report;
    readonly Action<int,CancellationToken> pause;
    Pattern crash,retry;
    public Runner(Settings cfg,IGame g,CancellationToken cancel,Action<string> log,Action<int,CancellationToken> delay){
        s=cfg;game=g;token=cancel;report=log;pause=delay;
    }
    void Sleep(int seconds){
        for(int i=0;i<seconds;i++){
            pause(1000,token);token.ThrowIfCancellationRequested();game.Check();
        }
    }
    void Click(int[] point,int times){
        for(int i=0;i<times;i++){
            token.ThrowIfCancellationRequested();
            game.Gesture(point,null,token); Sleep(1);
        }
    }
    void Battle(bool world,string label){
        report(label+" · "+(world?"选择金币场":"进入好友竞赛"));
        Click(world?s.gold_field:s.friend_competition,1);
        report(label+" · 出击 / 匹配");Click(s.attack_match,4);
        if(world){
            report(label+" · 等待匹配");Sleep(20);
            int attempts=0;
            while(game.Detect(retry)){
                if(++attempts>5) throw new Exception("连续重新匹配失败，请检查游戏页面和 pipei.png。");
                report(label+" · 重新匹配 "+attempts);
                Click(s.re_match,1);Sleep(22);
            }
        }
        report(label+" · 冲刺 "+s.dash_time+" 秒");
        Sleep(s.dash_time);Click(s.move_before,1);
        game.Gesture(s.move_before,s.move_after,token);
        report(label+" · 等待复活界面");
        for(int i=0;!game.Detect(crash);i++){
            if(i>=90) throw new Exception("约 3 分钟未识别到复活按钮，请检查 cha.png 和窗口尺寸。");
            Sleep(2);
        }
        report(label+" · 关闭复活界面，领取宝箱");
        Click(s.crash_x,1);Click(s.claim_chest,5);Click(s.@continue,2);
        if(world) Click(s.back,1);
    }
    public void Run(int rounds,bool thenFriend,bool inRank){
        crash=new Pattern("cha.png");
        if(rounds>0) retry=new Pattern("pipei.png");
        if(!inRank){report("进入无尽模式");Click(s.endless_mode,1);}
        if(rounds>0){
            report("进入世界竞赛");Click(s.world_competition,1);
            for(int i=1;i<=rounds;i++) Battle(true,"世界 "+i+" / "+rounds);
            Click(s.back,1);
            if(!thenFriend) return;
        }
        for(int i=1;;i++) Battle(false,"好友 · 第 "+i+" 局");
    }
}
