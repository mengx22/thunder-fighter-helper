using System;
using System.Threading;
using System.Drawing;

class FlowTests:IPlay {
    ScreenId page=ScreenId.Home;
    int wanted=1,qty=3,units,done,total,drags,confirm,level=3;
    int ignored;
    bool world,flash,warning,blocked,incorrect,freeze,wrongCost;
    public void Check(){}
    static void Expect(bool p,string msg){if(!p)throw new Exception("Test: "+msg);}
    public View Inspect(){
        return new View(page){qty=wrongCost?0:qty,minus=qty>1,plus=qty<level,world=incorrect?!world:world};
    }
    public void Move(Settings s,CancellationToken t){
        Expect(page==ScreenId.Playing,"drag state");drags++;page=ScreenId.Revive;
    }
    public void Tap(int x,int y,CancellationToken t){
        total++;
        switch(page){
            case ScreenId.Home:Expect(x==98,"home");page=ScreenId.Rank;return;
            case ScreenId.Rank:Expect(x==(world?260:155),"rank");page=world?ScreenId.Arena:ScreenId.Partner;return;
            case ScreenId.Arena:
                if(x==355 && y==710){page=ScreenId.Rank;return;}
                Expect(x==115&&y==416,"gold only");page=ScreenId.Partner;return;
            case ScreenId.Partner:Expect(x==209&&y==696,"partner");page=ScreenId.Ready;return;
            case ScreenId.Ready:
                Expect(x==(flash?157:260),"attack");
                if(flash){page=ScreenId.Flash;return;}
                units++;page=ScreenId.Playing;return;
            case ScreenId.Flash:
                if(y==369){
                    if(!freeze)qty+=(x==136?-1:1);
                    Expect(qty<=level&&qty>0,"quantity");return;
                }
                confirm++;
                Expect(x==209&&y==624&&qty==wanted&&!blocked,"unexpected submit");
                units+=qty;page=warning?ScreenId.Items:ScreenId.Playing;return;
            case ScreenId.Items:Expect(x==282&&y==452,"dialog");page=ScreenId.Playing;return;
            case ScreenId.Revive:Expect(x==345&&y==354,"no paid revive");page=ScreenId.Result;return;
            case ScreenId.Result:Expect(x==210&&y==655,"score");if(ignored-->0)return;
                done++;page=world?ScreenId.WorldResult:ScreenId.Rank;return;
            case ScreenId.WorldResult:Expect(x==355&&y==710,"return from result");page=ScreenId.Arena;return;
            default:throw new Exception("unexpected tap");
        }
    }
    Flow Engine(CancellationToken t){
        return new Flow(this,Settings.Load(),t,delegate{},delegate{});
    }
    static void Reject(FlowTests test){
        test.page=ScreenId.Flash;test.blocked=true;
        bool failed=false;
        try{test.Engine(CancellationToken.None).Select(test.wanted,false);}
        catch(Exception){failed=true;}
        Expect(failed&&test.confirm==0,"should not confirm");
    }
    public static void Run(){
        int samples=0;
        foreach(string row in System.IO.File.ReadAllLines(System.IO.Path.Combine(Settings.folder,"后台版源码","识别测试数据.txt"))){
            if(String.IsNullOrWhiteSpace(row))continue;
            int[] data=Array.ConvertAll(row.Split(' '),int.Parse);bool coin=data[0]==1;
            using(var b=new Bitmap(417,750)){
                for(int j=0;j<(coin?3:2);j++){
                    int x=j==0?212:j==1?(coin?233:259):266,y=j==0?357:574;
                    for(int i=0;i<23;i++)for(int k=0;k<(j==2?30:12);k++)
                        if((data[3+j*23+i]&(1<<k))!=0)b.SetPixel(x+k,y+i,Color.White);
                }
                int actual=new Vision(b).Count(coin);
                Expect(actual==data[1],"read qty="+actual+" expected="+data[1]+" width="+data[2]+" coin="+coin);
                using(var paint=Graphics.FromImage(b))paint.FillRectangle(Brushes.Black,coin?266:259,574,34,23);
                Expect(new Vision(b).Count(coin)==0,"reject missing cost");
                samples++;
            }
        }
        Console.WriteLine(samples+" captured number/fee cases OK");
        int cases=0;
        foreach(var k in new[]{Kind.Friend,Kind.World,Kind.Flash,Kind.WorldFlash})
        foreach(var batches in new[]{1,2,3})foreach(bool warn in new[]{false,true})
        foreach(int q in new[]{1,2,3})foreach(int initial in new[]{1,2,3}){
            bool f=k==Kind.Flash||k==Kind.WorldFlash;
            if(!f&&(q!=1||initial!=1||warn))continue;
            var t=new FlowTests{flash=f,world=k==Kind.World||k==Kind.WorldFlash,warning=warn,wanted=q,qty=initial};
            t.Engine(CancellationToken.None).Run(k,batches,q,false);
            Expect(t.done==batches && t.units==batches*q && t.drags==batches && t.confirm==(f?batches:0),"batch parity");
            cases++;
        }
        Reject(new FlowTests{wrongCost=true});
        Reject(new FlowTests{qty=1,wanted=3,level=1});
        Reject(new FlowTests{freeze=true});
        Reject(new FlowTests{incorrect=true});
        for(int i=0;i<=3;i++){
            var f=new FlowTests{page=ScreenId.Result,ignored=i};
            bool failed=false;
            try{f.Engine(CancellationToken.None).FinishScore();}catch(Exception){failed=true;}
            Expect(f.total==Math.Min(3,i+1) && failed==(i==3),"score animation retry");
            if(!failed)Expect(f.page==ScreenId.Rank && f.done==1,"score recovery");
        }
        Console.WriteLine("4 score animation / retry cases OK");
        var stopped=new FlowTests();
        try{stopped.Engine(new CancellationToken(true)).Run(Kind.Flash,1,1,false);}catch(OperationCanceledException){}
        Expect(stopped.total==0,"cancel");
        foreach(var wh in new[]{new[]{417,750},new[]{500,900},new[]{550,1000},new[]{665,1200}})
        foreach(var dpi in new[]{96,120,144,192}){
            var size=Geometry.Field(wh[0],wh[1],dpi);
            foreach(var pt in new[]{new[]{157,695},new[]{209,624},new[]{345,354},new[]{115,416}}){
                Point p=Geometry.Map(wh[0],wh[1],dpi,new[]{417,750},pt);
                Expect(size.Contains(p),"coordinate bounds");
            }
        }
        Console.WriteLine("{0} mode/batch cases, 5 stop checks, 16 DPI/size mappings OK",cases);
    }
}
