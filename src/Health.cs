using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

[Flags]
enum BreakKind { None=0, Walk=1, Water=2, Both=3 }

// Elapsed seconds, independent of wall-clock adjustments.
class BreakClock {
    double walk,water,previous=-1;
    int wm=-1,hm=-1;
    public void Snooze(BreakKind kind,double now){
        if((kind&BreakKind.Walk)!=0)walk=now+300;
        if((kind&BreakKind.Water)!=0)water=now+300;
    }
    public BreakKind Poll(double now,int move,int drink,bool away,bool busy){
        bool reset=previous<0||now-previous>120||now<previous;
        previous=now;
        if(reset||wm!=move||away)walk=now+60.0*move;
        if(reset||hm!=drink||(away&&now>=water))water=now+60.0*drink;
        wm=move;hm=drink;
        if(away||busy)return BreakKind.None;
        bool a=move>0&&now>=walk,b=drink>0&&now>=water;
        if(!a&&!b)return BreakKind.None;
        var result=BreakKind.None;
        if(move>0&&walk<=now+60){result|=BreakKind.Walk;walk=now+60.0*move;}
        if(drink>0&&water<=now+60){result|=BreakKind.Water;water=now+60.0*drink;}
        return result;
    }
}

partial class PanelWindow {
    [StructLayout(LayoutKind.Sequential)]struct LastInput {public uint size,ticks;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
    [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int n,int v);
    readonly Stopwatch uptime=Stopwatch.StartNew();
    BreakClock breaks=new BreakClock();
    double checkAt,hideAt;
    Window notice;
    bool previewNotice;
    void DismissHealth(){
        previewNotice=false;
        if(notice!=null){var old=notice;notice=null;old.Close();}
    }
    void HealthTick(){
        double now=uptime.Elapsed.TotalSeconds;
        if(now<checkAt)return;
        checkAt=now+1;
        if(notice!=null&&now>=hideAt&&!notice.IsMouseOver)DismissHealth();
        if(!state.HealthEnabled)return;
        var info=new LastInput{size=(uint)Marshal.SizeOf(typeof(LastInput))};
        bool away=GetLastInputInfo(ref info)&&unchecked((uint)Environment.TickCount-info.ticks)>=300000u;
        if(away&&!previewNotice)DismissHealth();
        bool busy=OwnedWindows.Count>0||notice!=null||selecting||countdownWindow!=null;
        var due=breaks.Poll(now,state.WalkMinutes,state.WaterMinutes,away,busy);
        if(due!=BreakKind.None)ShowHealth(due);
    }
    FrameworkElement HealthCard(BreakKind kind,Action dismiss,Action later){
        var title=kind==BreakKind.Both?"起来走走，顺便接杯水":kind==BreakKind.Walk?"起来走走吧":"喝口水，休息一下";
        var hint=kind==BreakKind.Both?"走动 5 分钟，喝几口水。":kind==BreakKind.Walk?"离开座位，轻松走动 5 分钟。":"小口慢饮，刚喝过可以跳过。";
        var head=Bar(null,Txt(title,16,ink,true),Glyph("\uE8BB","跳过这次",dismiss));
        var ok=Btn("  好的  ",dismiss,contrast,red,null,13);
        var actions=Row(Btn("5 分钟后",later,muted,bg,null,13),MarginOf(ok,8));
        var label=Txt(kind==BreakKind.Water?"喝水提醒":kind==BreakKind.Walk?"久坐提醒":"健康提醒",12,red,true);
        var content=Col(head,MarginOf(Txt(hint,13,muted),0,3,0,12),Bar(label,null,actions));
        var box=Box(content,card,14,12,true);box.BorderBrush=red;return box;
    }
    void ShowHealth(BreakKind kind,bool preview=false){
        DismissHealth();
        previewNotice=preview;
        var popup=new Window{ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,
            AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
            Topmost=true,Width=Math.Min(350,Width-14),SizeToContent=SizeToContent.Height,
            FontFamily=FontFamily,UseLayoutRounding=true,Title=Brand.Name+" · 健康提醒"};
        popup.Content=HealthCard(kind,DismissHealth,()=>{
            if(!preview)breaks.Snooze(kind,uptime.Elapsed.TotalSeconds);
            DismissHealth();
        });
        popup.SourceInitialized+=delegate{
            var h=new WindowInteropHelper(popup).Handle;
            const int exStyle=-20,noActivate=0x08000000,toolWindow=0x80;
            SetWindowLong(h,exStyle,GetWindowLong(h,exStyle)|noActivate|toolWindow);
        };
        popup.Left=Left+(Width-popup.Width)/2;
        popup.Top=Top+Math.Max(10,Height-322);
        notice=popup;hideAt=uptime.Elapsed.TotalSeconds+15;
        popup.Show();
        popup.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));
    }
    void ShowHealthSettings(){
        DismissHealth();
        Window window=null;
        var done=Btn("完成",()=>window.Close(),contrast,red);
        window=Dialog("健康提醒",Col(HealthSettings()),done,268+(f-14)*4);
        window.ShowDialog();
        if(previewNotice)DismissHealth();
    }
    FrameworkElement HealthSettings(){
        Button demo=Btn("预览提醒",delegate{
            var kind=state.WalkMinutes==0&&state.WaterMinutes>0?BreakKind.Water:
                state.WaterMinutes==0&&state.WalkMinutes>0?BreakKind.Walk:BreakKind.Both;
            ShowHealth(kind,true);
        },red,tint);
        Func<int[],int,Action<int>,Button> picker=(values,current,change)=>{
            var names=values.Select(x=>x==0?"关闭":x+" 分钟").ToArray();
            return Picker(names,Math.Max(0,Array.IndexOf(values,current)),k=>{
                change(values[k]);DismissHealth();Save();
            });
        };
        var move=picker(new[]{0,20,30,40,45,60},state.WalkMinutes,m=>state.WalkMinutes=m);
        var drink=picker(new[]{0,45,60,90,120},state.WaterMinutes,m=>state.WaterMinutes=m);
        var controls=Even(MarginOf(Labelled("起身活动",move),0,0,6),Labelled("喝水",drink));
        var hint=Txt("",f-2,muted);
        var knob=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(8),Width=16,Height=16};
        var track=Box(knob,red,2,10);track.Width=36;
        var label=Txt("",f-2,muted);
        Action paint=delegate{
            bool enabled=state.HealthEnabled;
            controls.IsEnabled=enabled;controls.Opacity=enabled?1:.48;
            label.Text=enabled?"已开启":"已关闭";
            knob.HorizontalAlignment=enabled?HorizontalAlignment.Right:HorizontalAlignment.Left;
            track.Background=enabled?red:muted;
            hint.Text=enabled?"静音显示 15 秒，可推迟 5 分钟":"已暂停计时，保留原间隔";
        };
        var toggle=Btn("",delegate{
            state.HealthEnabled=!state.HealthEnabled;
            DismissHealth();breaks=new BreakClock();paint();Save();
        },ink,null,"开启或关闭全部健康提醒");
        toggle.Content=Row(label,MarginOf(track,6));
        paint();
        return Box(Col(Bar(null,Txt("提醒开关",f,ink,true),toggle),controls,
            MarginOf(Bar(null,hint,demo),0,9)),card,10,9,true);
    }
}
