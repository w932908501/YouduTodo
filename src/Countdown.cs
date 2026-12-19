using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

partial class PanelWindow {
    Window countdownWindow;
    int lastCountdownMinutes=25;

    void ShowCountdownSettings(){
        if(countdownWindow!=null){countdownWindow.Activate();return;}
        Window dialog=null;
        int minutes=lastCountdownMinutes;
        var input=Input(minutes.ToString(CultureInfo.InvariantCulture));
        input.MaxLength=4;
        input.MinHeight=27;
        var presets=Even(
            Btn("25 分钟",()=>input.Text="25",red,tint),
            Btn("45 分钟",()=>input.Text="45",red,tint),
            Btn("60 分钟",()=>input.Text="60",red,tint));
        var start=Btn("开始倒计时",()=>dialog.DialogResult=true,contrast,red);
        start.IsDefault=true;
        start.Padding=new Thickness(12,5,12,5);
        var hint=Txt("1–1440 分钟",f-2,muted);
        hint.HorizontalAlignment=HorizontalAlignment.Right;
        input.TextChanged+=delegate{
            start.IsEnabled=Int32.TryParse(input.Text,out minutes)&&minutes>=1&&minutes<=1440;
            start.Opacity=start.IsEnabled?1:.45;
            hint.Foreground=start.IsEnabled?muted:red;
        };
        var caption=Bar(null,Txt("自定义分钟数",f-2,muted,true),hint);
        var body=Col(presets,MarginOf(caption,0,12,0,5),Field(input,"输入分钟数"));
        dialog=Dialog("倒计时",body,Bar(null,null,Row(Btn("取消",()=>dialog.Close(),muted),start)),218);
        if(dialog.ShowDialog()!=true)return;
        lastCountdownMinutes=minutes;
        StartCountdown(TimeSpan.FromMinutes(minutes));
    }

    static string CountdownText(TimeSpan remaining){
        int seconds=(int)Math.Ceiling(Math.Max(0,remaining.TotalSeconds));
        return String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}",seconds/60,seconds%60);
    }

    void StartCountdown(TimeSpan duration){
        var popup=new Window{
            Title="倒计时",Width=214,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
            WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
            SizeToContent=SizeToContent.Height,FontFamily=FontFamily,UseLayoutRounding=true
        };
        var digits=Txt(CountdownText(duration),30,ink,true);
        digits.FontFamily=new FontFamily("Consolas");
        var label=Txt("倒计时",11,muted);
        var readout=Col(label,digits);
        readout.Background=Brushes.Transparent;
        readout.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)popup.DragMove();};
        bool paused=false;
        TimeSpan left=duration;
        DateTime endsAt=DateTime.UtcNow+duration;
        var pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        Button pause=null;
        pause=Glyph("\uE769","暂停",()=>{
            if(paused){
                endsAt=DateTime.UtcNow+left;
                paused=false;pulse.Start();
            }else{
                left=endsAt-DateTime.UtcNow;
                if(left<=TimeSpan.Zero)return;
                paused=true;pulse.Stop();
            }
            pause.Content=paused?"\uE768":"\uE769";
            pause.ToolTip=paused?"继续":"暂停";
            label.Text=paused?"已暂停":"倒计时";
            if(paused)digits.Text=CountdownText(left);
        });
        var runningActions=Row(pause,Glyph("\uE8BB","关闭计时并返回清单",popup.Close));
        StackPanel finishedActions=null;
        var repeat=Btn("再来一次",()=>{
            left=duration;
            endsAt=DateTime.UtcNow+duration;
            paused=false;
            pause.IsEnabled=true;
            label.Text="倒计时";
            label.Foreground=muted;
            digits.Text=CountdownText(duration);
            digits.Foreground=ink;
            finishedActions.Visibility=Visibility.Collapsed;
            runningActions.Visibility=Visibility.Visible;
            pulse.Start();
        },contrast,red,"沿用上一轮时长",12);
        var back=Btn("返回清单",popup.Close,muted,null,null,12);
        finishedActions=Col(repeat,back);
        finishedActions.Visibility=Visibility.Collapsed;
        finishedActions.VerticalAlignment=VerticalAlignment.Center;
        var actions=new Grid();
        actions.Children.Add(runningActions);
        actions.Children.Add(finishedActions);
        pulse.Tick+=delegate{
            left=endsAt-DateTime.UtcNow;
            digits.Text=CountdownText(left);
            if(left>TimeSpan.Zero)return;
            pulse.Stop();pause.IsEnabled=false;
            label.Text="时间到";label.Foreground=red;digits.Foreground=red;
            runningActions.Visibility=Visibility.Collapsed;
            finishedActions.Visibility=Visibility.Visible;
        };
        popup.Content=Box(Bar(null,readout,actions),card,12,10,true);
        popup.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)popup.Close();};
        popup.Closed+=delegate{
            pulse.Stop();
            if(countdownWindow!=popup)return;
            countdownWindow=null;
            Restore();
        };
        countdownWindow=popup;
        DismissHealth();
        HideToTray();
        var screen=PanelScreen();
        var area=ToWindowRect(screen.Primary?WorkArea():screen.WorkingArea);
        popup.Left=Within(Left+(Width-popup.Width)/2,area.Left,area.Right-popup.Width);
        popup.Top=Within(Top+14,area.Top,area.Bottom-78);
        try{popup.Show();pulse.Start();}
        catch{
            countdownWindow=null;
            Restore();
            throw;
        }
    }

    void CloseCountdownOnExit(){
        var popup=countdownWindow;
        countdownWindow=null;
        if(popup!=null)popup.Close();
    }
}
