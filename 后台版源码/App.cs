using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.IO;

class App : Form {
    readonly PictureBox preview=new PictureBox();
    readonly Button launch=new Button(),save=new Button();
    readonly Button read=new Button(),start=new Button(),apply=new Button(),stop=new Button();
    readonly CheckBox follow=new CheckBox(),loop=new CheckBox();
    readonly ComboBox mode=new ComboBox(),sizes=new ComboBox();
    readonly NumericUpDown dash=new NumericUpDown(),count=new NumericUpDown(),qty=new NumericUpDown(),wide=new NumericUpDown(),high=new NumericUpDown();
    readonly Label cost=new Label();
    readonly Label state=new Label(),detail=new Label();
    readonly Color ink=Color.FromArgb(24,43,69),blue=Color.FromArgb(23,85,196);
    CancellationTokenSource source;
    bool closing;
    bool syncing;
    void Put(Control c,int x,int y,int w,int h,string text){
        c.SetBounds(x,y,w,h); c.Text=text; Controls.Add(c);
    }
    void Caption(string text,int x,int y,int w){
        Label l=new Label();l.ForeColor=Color.FromArgb(79,97,123);
        Put(l,x,y,w,26,text);
    }
    void Style(Button b,Color color){
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.ForeColor=Color.White;b.BackColor=color;
    }
    public App(){
        Text="雷霆战鸡   |   后台自动版 v2.3";StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        Font=new Font("Microsoft YaHei UI",10,FontStyle.Regular,GraphicsUnit.Point);
        AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.FromArgb(244,247,251);ForeColor=ink;
        ClientSize=new Size(710,608);
        preview.SizeMode=PictureBoxSizeMode.Zoom;preview.BackColor=ink;
        Put(preview,20,20,258,505,"");
        Put(read,20,545,258,42,"刷新画面  ·  仅截图");Style(read,ink);
        var heading=new Label(); heading.Font=new Font(Font.FontFamily,15,FontStyle.Bold);
        Put(heading,300,16,248,38,"雷霆战机：集结");
        Put(launch,555,15,133,37,"启动游戏");Style(launch,blue);
        launch.Click+=delegate{Start(-3);};
        Put(detail,302,58,395,28,"正在读取窗口…");
        Caption("游戏窗口尺寸（物理像素）",302,94,378);
        sizes.DropDownStyle=ComboBoxStyle.DropDownList;
        sizes.Items.AddRange(new string[]{"自定义","417 × 750","500 × 900","550 × 1000","665 × 1200"});
        Put(sizes,304,122,129,32,"");sizes.SelectedIndex=0;
        wide.Maximum=1600;wide.Minimum=340; high.Maximum=3000;high.Minimum=600;
        Put(wide,440,122,70,32,"417");wide.Value=417;
        Caption("×",514,123,23);
        Put(high,536,122,73,32,"750");high.Value=750;
        Put(apply,616,120,72,32,"应用");Style(apply,ink);
        sizes.SelectedIndexChanged+=delegate{
            if(syncing || sizes.SelectedIndex<=0)return;
            string[] values=sizes.Text.Split('×');
            syncing=true;wide.Value=int.Parse(values[0]);high.Value=int.Parse(values[1]);syncing=false;
        };
        wide.ValueChanged+=delegate{if(!syncing)sizes.SelectedIndex=0;};
        high.ValueChanged+=delegate{if(!syncing)sizes.SelectedIndex=0;};
        Caption("对战模式",302,173,190);
        Caption("局 / 批",514,173,80);Caption("每批闪击",603,173,96);
        mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new string[]{"好友竞赛","好友闪击","世界金币场","世界金币场闪击","自动循环（三阶段）"});
        Put(mode,304,203,202,34,"");mode.SelectedIndex=0;
        count.Minimum=qty.Minimum=1;count.Maximum=999;qty.Maximum=3;
        Put(count,516,203,76,34,"1");Put(qty,605,203,83,34,"1");
        Caption("冲刺时长（秒）",302,251,158);
        dash.Minimum=0;dash.Maximum=600;
        int original=30;
        try{original=Settings.Load().dash_time;}catch(Exception){}
        int initial=DashSetting.Read(original);
        Put(dash,466,247,90,30,initial.ToString());dash.Value=initial;
        Put(save,565,245,123,33,"保存时长");Style(save,ink);
        save.Click+=delegate{
            try{
                DashSetting.Save((int)dash.Value);
                state.Text="已保存 "+dash.Value+" 秒，下次运行生效。";
                detail.Text=System.Text.RegularExpressions.Regex.Replace(detail.Text,@"冲刺 \d+ 秒","冲刺 "+dash.Value+" 秒");
            }
            catch(Exception e){state.Text="保存失败 · "+e.Message;}
        };
        Put(follow,304,285,384,31,"金币场结束后继续好友循环");
        Put(loop,304,285,384,31,"持续好友循环，直到手动停止");
        Put(cost,302,317,395,65,"");cost.ForeColor=Color.FromArgb(135,73,9);
        Put(start,304,387,185,45,"开始运行");Style(start,blue);
        Put(stop,502,387,186,45,"停止运行");Style(stop,Color.FromArgb(164,53,59));
        Put(state,302,443,392,85,"");state.ForeColor=blue;
        Caption("从游戏主页或无尽排行启动。",302,533,395);
        Caption("可遮挡；最小化时会恢复到后台。",302,563,400);
        mode.SelectedIndexChanged+=delegate{follow.Checked=false;loop.Checked=false;Options();};
        count.ValueChanged+=delegate{Options();};qty.ValueChanged+=delegate{Options();};
        follow.CheckedChanged+=delegate{Options();};loop.CheckedChanged+=delegate{Options();};
        read.Click+=delegate{Start(-1);};
        apply.Click+=delegate{Start(-2);};
        start.Click+=delegate{
            var plan=mode.SelectedIndex==4?"每批自动选 1–3 次":loop.Checked?"持续循环":(count.Value+(qty.Enabled?" 批 × "+qty.Value+" 次闪击":" 局"));
            if(MessageBox.Show(this,mode.Text+" · "+plan+"\n"+cost.Text+"\n确认开始？","确认消耗",MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)Start((int)count.Value);
        };
        stop.Click+=delegate{Cancel();};
        Shown+=delegate{Start(-1);};
        FormClosing+=delegate(object obj,FormClosingEventArgs args){
            if(source!=null){args.Cancel=true;closing=true; Cancel();}
            else if(preview.Image!=null) preview.Image.Dispose();
        };
        if(DeviceDpiValue()>100) Scale(new SizeF(DeviceDpiValue()/96f,DeviceDpiValue()/96f));
        Busy(false);
    }
    float DeviceDpiValue(){using(var g=CreateGraphics()) return g.DpiX;}
    void Options(){
        bool automatic=mode.SelectedIndex==4;
        bool flash=mode.SelectedIndex%2==1,world=mode.SelectedIndex==2||mode.SelectedIndex==3;
        loop.Visible=mode.SelectedIndex==0;follow.Visible=world;
        qty.Enabled=flash && source==null;count.Enabled=!automatic && !loop.Checked && source==null;
        if(automatic){
            cost.Text="世界金币场闪击 → 好友闪击 → 持续普通好友\n闪击最多 12000 金币、12 体力。之后每局继续消耗体力，直至停止。";
            return;
        }
        int units=(int)(count.Value*(flash?qty.Value:1));
        cost.Text=loop.Checked?"持续消耗体力，直到手动停止或页面异常。":
            "预计消耗 "+units+" 点体力"+(world?"、"+(units*2000)+" 金币":"")+"。"+
            (follow.Checked?"\n之后持续消耗好友对战体力。":flash?"\n每批打一场，按选择次数结算。":"");
    }
    void Busy(bool yes){
        foreach(var c in new Control[]{save,dash,launch,read,start,apply,follow,count,qty,mode,sizes,wide,high,loop})c.Enabled=!yes;
        stop.Enabled=yes;if(!yes) Options();
    }
    void Cancel(){
        if(source!=null){source.Cancel();state.Text="正在停止…";stop.Enabled=false;}
    }
    void Report(string message){
        BeginInvoke((Action)delegate{state.Text=message;});
    }
    void ShowFrame(Bitmap b,string info){
        BeginInvoke((Action)delegate{
            var old=preview.Image;preview.Image=b;if(old!=null) old.Dispose();
            detail.Text=info;
        });
    }
    void Start(int rounds){
        if(source!=null) return;
        Kind selected=(Kind)mode.SelectedIndex;bool auto=follow.Checked,repeat=loop.Checked;
        int seconds=(int)dash.Value;
        int w=(int)wide.Value,h=(int)high.Value,q=(int)qty.Value;
        Busy(true);
        source=new CancellationTokenSource();var token=source.Token;
        state.Text=rounds==-3?"正在连接微信小游戏…":"正在检查游戏窗口…";
        ShowFrame(null,"正在读取窗口…");
        var worker=new Thread(new ThreadStart(delegate{
            string result="";
            try{
                bool launched=false;
                Game game=rounds==-3?Launcher.Connect(token,Report,out launched):null;
                Settings cfg=Settings.Load();cfg.dash_time=seconds;
                if(game==null)game=new Game(cfg);
                if(rounds>0)DashSetting.Save(seconds);
                if(rounds==-2){
                    game.Resize(w,h);Mouse.Wait(1000,token);game=new Game(cfg);
                }
                string info=game.Width+" × "+game.Height+" px   /   缩放 "+Math.Round(game.Dpi*100.0/96)+"%   /   冲刺 "+cfg.dash_time+" 秒";
                if(rounds<0)BeginInvoke((Action)delegate{
                    syncing=true;
                    wide.Value=Math.Max(wide.Minimum,Math.Min(wide.Maximum,game.Width));
                    high.Value=Math.Max(high.Minimum,Math.Min(high.Maximum,game.Height));
                    sizes.SelectedIndex=Math.Max(0,sizes.Items.IndexOf(game.Width+" × "+game.Height));
                    syncing=false;
                });
                ShowFrame(game.Capture(),info);
                token.ThrowIfCancellationRequested();
                if(rounds<0){
                    var view=game.Inspect();
                    if(rounds==-3)result=launched?"游戏窗口已打开。请等游戏加载完成后再开始。":"游戏已打开，已刷新预览。";
                    else if(view.id==ScreenId.Flash)result=(view.world?"世界金币场":"好友")+"闪击 · "+
                        (view.qty==0?"次数或费用无法核对，暂不提交。":"今日剩 "+(view.left<0?"未知":view.left.ToString())+" 次，选择 "+view.qty+" 次，"+view.qty+" 体力"+(view.world?"、"+view.qty*2000+" 金币":"")+"。");
                    else if(rounds==-2)result=game.Width==w&&game.Height==h?"窗口尺寸已应用。":"微信调整了窗口大小，请核对顶部的实际尺寸。";
                    else result="已读取画面。启动时自动识别当前页面。";
                }
                else {
                    for(int n=3;n>0;n--){Report(n+" 秒后执行…");Mouse.Wait(1000,token);}
                    string stage="";
                    var flow=new Flow(game,cfg,token,delegate(string msg){stage=msg;Report(msg);},Mouse.Wait);
                    try{do {flow.Run(selected,rounds,q,auto);}while(repeat);}
                    catch(OperationCanceledException){throw;}
                    catch(Exception error){throw new Exception(stage+"\n"+error.Message);}
                    finally{try{ShowFrame(game.Capture(),info);}catch(Exception){}}
                    result="已完成 "+rounds+" 局 / 批。";
                }
            } catch(OperationCanceledException){result=rounds==-3?"已停止等待，游戏窗口不会关闭。":"已停止。再启动前请核对游戏页面。";}
            catch(Exception ex){result=rounds==-1?"未连接。可点「启动游戏」。"+ex.Message:"已停止 · "+ex.Message;}
            BeginInvoke((Action)delegate{
                source.Dispose();source=null;Busy(false);state.Text=result;
                if(detail.Text=="正在读取窗口…") detail.Text="未连接";
                if(closing) Close();
            });
        }));
        worker.IsBackground=true;worker.Start();
    }
    [STAThread] static void Main(){
        Native.SetProcessDPIAware();
        bool first;
        using(var guard=new Mutex(true,@"Local\ThunderWindowHelper_25",out first)){
            if(!first){MessageBox.Show("后台版已经打开。");return;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new App());
        }
    }
}
