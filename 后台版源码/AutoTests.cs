using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.IO;

class AutoTests : IPlay {
    int world,friend,normal,selected,starts,reads,steps,waitSeconds,moves,fee;
    bool coin,unstable,stuck,broken,wrong,warning,resumed;
    int resumedTicks;
    ScreenId state=ScreenId.Rank;
    Settings cfg;
    List<int> batches=new List<int>();
    public void Check(){}
    static void Assert(bool ok,string reason){if(!ok)throw new Exception("Auto tests: "+reason);}
    int Left{get{return coin?world:friend;}}
    public View Inspect(){
        if(resumedTicks>0&&--resumedTicks==0)state=ScreenId.Result;
        if(++steps>4000)throw new Exception("test loop");
        var v=new View(state){world=coin};
        if(state==ScreenId.Flash || state==ScreenId.EmptyFlash || state==ScreenId.NoFlash){
            v.left=broken?-1:Left;
            if(unstable && reads++%2==1)v.left--;
            v.qty=wrong?0:selected;v.minus=selected>1;v.plus=selected<Math.Min(Left,3);
        }
        return v;
    }
    public void Move(Settings s,CancellationToken t){
        Assert(state==ScreenId.Playing && waitSeconds==cfg.dash_time,"dash time");
        moves++;state=ScreenId.Revive;
    }
    public void Tap(int x,int y,CancellationToken token){
        token.ThrowIfCancellationRequested();
        switch(state){
            case ScreenId.Rank:
                coin=x==260;
                Assert((coin||x==155)&&y==696,"rank");
                if(!coin)Assert(world==0,"world first");
                state=coin?ScreenId.Arena:ScreenId.Partner;break;
            case ScreenId.Arena:
                if(x==355)state=ScreenId.Rank;
                else {Assert(x==115&&y==416,"gold");state=ScreenId.Partner;}
                break;
            case ScreenId.Partner:
                if(x==355)state=coin?ScreenId.Arena:ScreenId.Rank;
                else {Assert(x==209,"partner");state=ScreenId.Ready;}
                break;
            case ScreenId.Ready:
            case ScreenId.NoFlash:
                if(x==355){state=ScreenId.Partner;break;}
                if(x==260){
                    Assert(!coin&&friend==0&&world==0,"normal too early");
                    normal++;state=ScreenId.Playing;break;
                }
                Assert(x==157,"flash button");
                selected=Math.Min(Left,3);
                state=Left==0?ScreenId.EmptyFlash:ScreenId.Flash;break;
            case ScreenId.EmptyFlash:Assert(x==367,"zero close");state=ScreenId.Ready;break;
            case ScreenId.Flash:
                if(y==369){selected+=(x==136?-1:1);break;}
                Assert(selected==Math.Min(Left,3)&&selected>0&&y==624,"selected");
                starts++;batches.Add(coin?selected:-selected);
                if(coin){fee+=selected*2000;if(!stuck)world-=selected;}else friend-=selected;
                state=coin&&warning?ScreenId.RewardLimit:ScreenId.Playing;
                break;
            case ScreenId.RewardLimit:Assert(x==282,"limit");state=ScreenId.Playing;break;
            case ScreenId.Revive:
                Assert(x==345&&y==354,"no revive");
                if(resumed){state=ScreenId.Playing;resumedTicks=4;}else state=ScreenId.Result;
                break;
            case ScreenId.Result:state=coin?ScreenId.WorldResult:ScreenId.Rank;break;
            case ScreenId.WorldResult:state=ScreenId.Arena;break;
            default:throw new Exception("unexpected tap");
        }
        if(state==ScreenId.Playing)waitSeconds=0;
    }
    Flow Engine(){
        cfg=Settings.Load();
        cfg.dash_time=(world+friend)%3==0?0:(world+friend)%3==1?30:600;
        return new Flow(this,cfg,CancellationToken.None,delegate{},delegate(int ms,CancellationToken t){
            if(state==ScreenId.Playing && ms==1000)waitSeconds++;
        });
    }
    static void Reject(AutoTests test,int expected){
        bool error=false;
        try{test.Engine().RunAutomatic(6,6,1);}catch(Exception){error=true;}
        Assert(error && test.starts==expected && test.normal==0,"stop on bad evidence");
    }
    public static void Run(){

        foreach(string line in File.ReadAllLines(Path.Combine(Settings.folder,"后台版源码","零额度提示样本.txt"))){
            int split=line.IndexOf(' ');
            bool world=line.Substring(0,split)=="1";
            int[] cells=Array.ConvertAll(line.Substring(split+1).Split(','),int.Parse);
            using(var b=new Bitmap(417,750))using(var pen=Graphics.FromImage(b)){
                pen.FillRectangle(Brushes.DeepSkyBlue,35,376,340,46);
                for(int j=0;j<3;j++)for(int i=0;i<32;i++){
                    int n=cells[j*32+i];
                    for(int y=388+j*20/3;y<388+(j+1)*20/3;y++)
                    for(int x=38+i*340/32;x<38+(i+1)*340/32;x++)if(n-->0)b.SetPixel(x,y,Color.White);
                }
                var v=new Vision(b).Read();
                Assert(v.id==ScreenId.NoFlash&&v.world==world&&v.left==0,"zero toast type");
                pen.FillRectangle(Brushes.DeepSkyBlue,35,376,340,46);
                Assert(new Vision(b).Read().id!=ScreenId.NoFlash,"no text is unknown");
            }
        }
        Console.WriteLine("2 captured zero-quota notices / missing text rejected OK");
        for(int w=0;w<=6;w++)for(int f=0;f<=6;f++){
            var test=new AutoTests{world=w,friend=f,warning=true};
            test.Engine().RunAutomatic(6,6,2);
            Assert(test.starts==(w+2)/3+(f+2)/3 && test.normal==2 && test.moves==test.starts+2,"counts");
            Assert(test.world==0&&test.friend==0&&test.fee==2000*w&&test.state==ScreenId.Rank,"end");
        }
        Reject(new AutoTests{world=5,unstable=true},0);
        var resumedGame=new AutoTests{world=0,friend=0,resumed=true};
        resumedGame.Engine().RunAutomatic(0,0,1);
        Assert(resumedGame.normal==1&&resumedGame.state==ScreenId.Rank,"playing after revive");
        Reject(new AutoTests{world=5,stuck=true},1);
        Reject(new AutoTests{world=3,broken=true},0);
        Reject(new AutoTests{world=3,wrong=true},0);
        var t=new AutoTests{world=4};
        bool refused=false;
        try{t.Engine().RunAutomatic(3,3,1);}catch(Exception){refused=true;}
        Assert(refused&&t.starts==0,"budget");
        using(var b=new Bitmap(417,750)){
            Assert(Quota.Read(b)==-1,"blank");
            // 来自弹窗观察及构造的单个数字，低对比度或缺少蓝色文字时不得视为零。
            var forms=new[]{
                "01110/11011/10001/10001/10001/10001/10001/11011/01110",
                "0110/1110/0110/0110/0110/0110/0110/0110/1111",
                "011110/100011/000011/000011/000110/001100/011000/110000/111111",
                "001110/010011/000011/000011/000110/000011/000001/000001/111110",
                "000110/001110/001110/010110/010110/100110/111111/000110/000110",
                "111110/110000/100000/111100/000110/000010/000010/100110/111100",
                "00110/11000/10000/10000/11111/10001/10001/11001/01111"};
            for(int digit=0;digit<forms.Length;digit++){
                using(var pen=Graphics.FromImage(b)){
                    pen.Clear(Color.Black);
                    pen.FillRectangle(Brushes.DeepSkyBlue,242,408,10,10);
                }
                var rows=forms[digit].Split('/');
                for(int j=0;j<9;j++)for(int k=0;k<rows[j].Length;k++)
                    if(rows[j][k]=='1')b.SetPixel(259+k,408+j,Color.Gold);
                Assert(Quota.Read(b)==digit,"quota digit "+digit+" read "+Quota.Read(b));
            }
        }
        string folder=Settings.folder;
        string scratch=Path.Combine(Path.GetTempPath(),"ThunderTest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try{
            Settings.folder=scratch;
            Assert(DashSetting.Read(30)==30,"fallback");
            foreach(int sec in new[]{0,15,60,600}){DashSetting.Save(sec);Assert(DashSetting.Read(30)==sec,"persist");}
        }finally{Settings.folder=folder;File.Delete(Path.Combine(scratch,"冲刺时长.txt"));Directory.Delete(scratch);}
        Console.WriteLine("49 auto paths / 5 guards / delay 0,30,600 / dash persistence OK");
    }
}
