using System;

partial class Flow {
    // 负数表示尚未读取，零表示从画面或已结算批次确认耗尽。
    int ReadQuota(bool world,int previous,int budget){
        var v=Await(20,ScreenId.Flash,ScreenId.EmptyFlash,ScreenId.NoFlash);
        Pause(v.id==ScreenId.NoFlash?100:350);
        var other=See();
        if(v.id!=other.id || v.left!=other.left || v.left<0 || v.left>6 ||
            v.world!=world || other.world!=world)
            throw new Exception("无法稳定识别今日剩余次数，未提交。请核对闪击弹窗。");
        if((previous>=0 && v.left!=previous) || v.left>budget)
            throw new Exception("剩余额度与上批结算或本次预算不符，已停止。");
        return v.left;
    }

    void BackFromEmpty(bool world){
        var v=See();
        if(v.id==ScreenId.NoFlash || v.id==ScreenId.Ready){
            if(v.id==ScreenId.Ready) v=new View(ScreenId.NoFlash){left=0};
            if(v.left!=0)throw new Exception("未确认额度耗尽。");
        }else{
            if((v.id!=ScreenId.Flash&&v.id!=ScreenId.EmptyFlash)||v.left!=0||v.world!=world)
                throw new Exception("次数显示已变化。");
            Tap(v.id,367,136,"关闭零额度弹窗");
        }
        var ready=Await(12,ScreenId.Ready,ScreenId.NoFlash);
        Tap(ready.id,355,710,"退出战前准备");
        var next=Await(15,ScreenId.Partner,ScreenId.Arena,ScreenId.Rank);
        if(next.id==ScreenId.Partner)Tap(next.id,355,710,"退出选机友");
        if(world)ExitWorld();
        Await(20,ScreenId.Rank);
    }

    void FlashStage(bool world,int budget){
        string label=world?"世界金币场":"好友";
        int remaining=-1,batch=0;
        while(remaining!=0){
            prefix=label+"闪击 · 第 "+(++batch)+" 批 · ";
            Await(20,ScreenId.Rank);
            Tap(ScreenId.Rank,world?260:155,696,"检查今日剩余额度");
            if(world){
                Await(16,ScreenId.Arena);
                Tap(ScreenId.Arena,115,416,"选择金币场");
                CheckLimit();
            }
            var next=Await(15,ScreenId.Partner,ScreenId.Ready,ScreenId.NoFlash);
            if(next.id==ScreenId.Partner){
                Tap(next.id,209,696,"使用当前机友");
                next=Await(15,ScreenId.Ready,ScreenId.NoFlash);
            }
            if(next.id==ScreenId.Ready)Tap(next.id,157,695,"查看今日剩余次数",150);
            remaining=ReadQuota(world,remaining,budget);
            if(remaining==0){BackFromEmpty(world);break;}
            int take=Math.Min(remaining,3);
            prefix=label+"剩 "+remaining+" 次 · 本批 "+take+" 次 · ";
            Select(take,world,remaining);
            Fight(world);
            if(world)ExitWorld();
            Await(20,ScreenId.Rank);
            remaining-=take;
            budget-=take;
        }
        Log("额度已用完");
    }

    void CheckLimit(){
        if(Await(15,ScreenId.Partner,ScreenId.RewardLimit,ScreenId.Ready,ScreenId.NoFlash).id==ScreenId.RewardLimit)
            Tap(ScreenId.RewardLimit,282,452,"挑战币已满，继续金币场");
    }

    // 实机自测可限制各阶段的次数；界面使用 6 / 6 / 持续普通好友。
    public void RunAutomatic(int maxWorld=6,int maxFriend=6,int normalLimit=-1){
        if(maxWorld<0||maxWorld>6||maxFriend<0||maxFriend>6||normalLimit< -1)
            throw new ArgumentOutOfRangeException("budget");
        prefix="自动循环 · ";
        var first=See();
        if(first.id==ScreenId.Home)Tap(first.id,98,681,"进入无尽排行");
        else if(first.id!=ScreenId.Rank)throw new Exception("自动循环请从游戏主页或无尽排行开始。");
        FlashStage(true,maxWorld);
        FlashStage(false,maxFriend);
        for(int i=1;normalLimit<0||i<=normalLimit;i++){
            token.ThrowIfCancellationRequested();
            prefix="普通好友 · 第 "+i+" 局 · ";
            Await(20,ScreenId.Rank);
            Tap(ScreenId.Rank,155,696,"进入好友竞赛");
            var next=Await(15,ScreenId.Partner,ScreenId.Ready,ScreenId.NoFlash);
            if(next.id==ScreenId.Partner){
                Tap(next.id,209,696,"使用当前机友");
                next=Await(15,ScreenId.Ready,ScreenId.NoFlash);
            }
            Tap(next.id,260,696,"普通出击");
            Fight(false);
            Await(20,ScreenId.Rank);
        }
    }
}
