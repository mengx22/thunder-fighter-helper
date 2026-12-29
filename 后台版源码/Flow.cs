using System;
using System.Threading;
interface IPlay {
    View Inspect();
    void Tap(int x,int y,CancellationToken token);
    void Move(Settings cfg,CancellationToken token);
    void Check();
}
enum Kind { Friend, Flash, World, WorldFlash, Auto }
partial class Flow {
    readonly IPlay g;readonly Settings cfg;readonly CancellationToken token;
    readonly Action<string> say;readonly Action<int,CancellationToken> delay;
    string prefix="";
    public Flow(IPlay game,Settings config,CancellationToken t,Action<string> show,Action<int,CancellationToken> wait){
        g=game;cfg=config;token=t;say=show;delay=wait;
    }
    void Log(string s){say(prefix+s);}
    void Pause(int ms){delay(ms,token);token.ThrowIfCancellationRequested();g.Check();}
    View See(){token.ThrowIfCancellationRequested();return g.Inspect();}
    View Await(int ticks,params ScreenId[] allowed){
        for(int i=0;i<ticks;i++){
            var v=See();
            if(Array.IndexOf(allowed,v.id)>=0)return v;
            Pause(400);
        }
        throw new Exception("画面与预期不符，已停止点击。请核对游戏页面、次数和窗口大小。");
    }
    void Tap(ScreenId page,int x,int y,string name,int ms=780){
        Log(name);
        if(See().id!=page)throw new Exception("画面已变化，请刷新。");
        token.ThrowIfCancellationRequested();g.Tap(x,y,token);Pause(ms);
    }
    public void Select(int wanted,bool world,int remaining=-1){
        if(wanted<1||wanted>3) throw new Exception("每批支持 1 至 3 次闪击。");
        var v=Await(8,ScreenId.Flash);
        for(int i=0;i<6;i++){
            if(v.world!=world) throw new Exception("当前闪击类型与选择不符，未提交。");
            if(v.qty==wanted && v.minus==(wanted>1))break;
            bool minus=v.qty>wanted || v.qty==0 || wanted==1;
            if(minus?!v.minus:!v.plus) break;
            Tap(ScreenId.Flash,minus?136:281,369,"调整闪击次数",480);
            var updated=Await(3,ScreenId.Flash);
            if(v.qty>0 && updated.qty>0 && updated.qty!=v.qty+(minus?-1:1))
                throw new Exception("次数没有按预期变化，未提交。");
            v=updated;
        }
        for(int i=0;i<2;i++){
            Pause(200);v=See();
            if(v.id!=ScreenId.Flash || v.world!=world || v.qty!=wanted || v.minus!=(wanted>1) ||
                (remaining>=0&&(v.left!=remaining||v.left<wanted)))
                throw new Exception("次数或费用不符。请检查今日额度，建议恢复 417×750，未提交闪击。");
        }
        Log("确认闪击 "+wanted+" 次");token.ThrowIfCancellationRequested();
        g.Tap(209,624,token);Pause(780);
    }
    public void FinishScore(){
        Log("等待结算动画");
        Pause(1600);
        for(int i=0;i<3;i++){
            if(See().id!=ScreenId.Result)return;
            Tap(ScreenId.Result,210,655,i==0?"结算后继续":"复核得分页后继续",1450);
        }
        if(See().id==ScreenId.Result)throw new Exception("结算页未响应，已停止。");
    }
    internal void Fight(bool world){
        View v;
        bool items=false,limit=false;
        while(true){
            v=Await(180,ScreenId.Items,ScreenId.RewardLimit,ScreenId.Playing,ScreenId.Revive,ScreenId.Result);
            if(world && v.id==ScreenId.RewardLimit && !limit){
                limit=true;Tap(v.id,282,452,"已到奖励上限，继续本场",1250);
            }else if(v.id==ScreenId.Items && !items){
                items=true;Tap(v.id,282,452,"道具不足，按现有配置继续",1250);
            }else if(v.id==ScreenId.Items||v.id==ScreenId.RewardLimit)throw new Exception("弹窗未退出，请检查游戏。");
            else break;
        }
        Log("战斗中，冲刺 "+cfg.dash_time+" 秒");
        bool moved=false;
        for(int n=0;n<1200;n++){
            if(v.id==ScreenId.Revive){
                Tap(v.id,345,354,"关闭复活提示",1600);
                v=Await(60,ScreenId.Result,ScreenId.WorldResult,ScreenId.Playing);
            }
            if(world && v.id==ScreenId.WorldResult)return;
            if(v.id==ScreenId.Result){
                FinishScore();
                return;
            }
            if(v.id==ScreenId.Playing && n>=cfg.dash_time && !moved){
                g.Move(cfg,token);moved=true;Log("已移动，等待结算");
            }
            Pause(1000);v=See();
        }
        throw new Exception("战斗等待超时，未再次开局。");
    }
    public void Run(Kind kind,int rounds,int qty,bool follow){
        if(kind==Kind.Auto){RunAutomatic();return;}
        if(rounds<1||rounds>999||qty<1||qty>3)throw new ArgumentException("局数或闪击次数无效。");
        for(int i=1;i<=rounds;i++){
            bool world=kind==Kind.World||kind==Kind.WorldFlash,flash=kind==Kind.Flash||kind==Kind.WorldFlash;
            prefix=(world?"世界":flash?"闪击":"好友")+" "+i+"/"+rounds+" · ";
            var v=See();
            if(!world&&!flash && v.id!=ScreenId.Rank&&v.id!=ScreenId.Home)
                throw new Exception("普通好友模式请从主页或无尽排行开始，避免误入金币场。");
            if(v.id==ScreenId.Home){
                Tap(v.id,98,681,"进入无尽排行");
                v=Await(15,ScreenId.Rank);
            }
            if(v.id==ScreenId.Rank){
                Tap(v.id,world?260:155,696,world?"进入世界竞赛":"进入好友竞赛");
                v=world?Await(12,ScreenId.Arena):Await(12,ScreenId.Partner,ScreenId.Ready);
            }
            if(world){
                World(v,flash,qty);
            }else{
                if(v.id==ScreenId.Partner){
                    Tap(v.id,209,696,"使用当前机友");
                    v=Await(12,ScreenId.Ready);
                }
                if(v.id==ScreenId.Ready)
                    Tap(v.id,flash?157:260,696,flash?"打开闪击":"普通出击");
                else if(v.id!=ScreenId.Flash||!flash)
                    throw new Exception("请从主页、无尽排行或好友战前准备开始。");
                if(flash)Select(qty,false);
                Fight(false);
            }
            Await(20,ScreenId.Rank);
        }
        if((kind==Kind.World||kind==Kind.WorldFlash)&&follow)while(true)Run(Kind.Friend,1,1,false);
    }
    void World(View v,bool flash,int qty){
        if(v.id!=ScreenId.Arena) throw new Exception("世界模式请从主页、无尽排行或赛场选择页开始。");
        Tap(v.id,115,416,"进入金币场");
        CheckLimit();
        Await(15,ScreenId.Partner);
        Tap(ScreenId.Partner,209,696,"选择当前机友");
        Await(15,ScreenId.Ready);
        Tap(ScreenId.Ready,flash?157:260,696,flash?"世界闪击":"开始匹配");
        if(flash)Select(qty,true);
        Fight(true);
        ExitWorld();
    }
    void ExitWorld(){
        var end=Await(30,ScreenId.Arena,ScreenId.Rank,ScreenId.WorldResult);
        if(end.id==ScreenId.WorldResult){
            Tap(end.id,355,710,"退出胜负页");
            end=Await(15,ScreenId.Arena,ScreenId.Rank);
        }
        if(end.id==ScreenId.Arena)Tap(end.id,355,710,"返回无尽排行");
    }
}
