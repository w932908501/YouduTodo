using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class PanelWindow {
    Button workTimer;
    long lastWorkSecond=-1;

    Button TaskTimer(Item item,Item parent){
        bool running=state.Timing.IsRunning(item);
        var hint=running?"结束专注":"事项专注时间";
        var button=Glyph(running?"\uE71A":"\uE916",hint,()=>{
            if(running)EndWorkTimer();
            else ShowCountdownSettings(item,parent);
        },running);
        button.Width=23;
        button.Height=24;
        System.Windows.Automation.AutomationProperties.SetName(button,hint+" · "+item.Title);
        return MarginOf(button,0,0,4);
    }
    void StopTimingFor(Item item){
        if(state.Timing.IsRunning(item)||item.Subs.Any(state.Timing.IsRunning))
            state.Timing.Stop(DateTime.UtcNow.Ticks);
    }
    void EndWorkTimer(){
        if(state.Timing.Stop(DateTime.UtcNow.Ticks)){Draw();Save();}
    }
    FrameworkElement WorkTimerFooter(){
        workTimer=null;
        lastWorkSecond=-1;
        if(state.Timing.Active==null)return null;
        var button=Btn("",EndWorkTimer,red,tint,"结束专注 · "+state.Timing.Active.Title,f-3);
        button.HorizontalAlignment=HorizontalAlignment.Left;
        button.MinHeight=21;
        button.Padding=new Thickness(7,1,7,1);
        System.Windows.Automation.AutomationProperties.SetName(button,"结束当前事项的专注");
        workTimer=button;
        UpdateWorkTimer();
        return MarginOf(button,8,2,4,2);
    }
    void UpdateWorkTimer(){
        if(workTimer==null||state.Timing.Active==null)return;
        long seconds=Math.Max(0,DateTime.UtcNow.Ticks-state.Timing.Active.StartedUtc)/TimeSpan.TicksPerSecond;
        if(seconds==lastWorkSecond)return;
        lastWorkSecond=seconds;
        string elapsed=seconds>=3600
            ?String.Format("{0}:{1:00}:{2:00}",seconds/3600,seconds/60%60,seconds%60)
            :String.Format("{0:00}:{1:00}",seconds/60,seconds%60);
        workTimer.Content="■  "+elapsed;
    }
    static string TimeOfDay(long utc){
        return new DateTime(utc,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss");
    }
    static string WorkDuration(long ticks){
        var span=TimeSpan.FromTicks(ticks);
        var units=new List<string>(3);
        if(span.TotalHours>=1)units.Add((long)span.TotalHours+" 小时");
        if(span.Minutes>0)units.Add(span.Minutes+" 分钟");
        if(span.Seconds>0)units.Add(span.Seconds+" 秒");
        return units.Count>0?String.Join(" ",units):ticks>0?"不足 1 秒":"0 秒";
    }
    FrameworkElement WorkDurationBar(WorkSlice part,long longest){
        var meter=new Grid{Height=5,Tag=part,IsHitTestVisible=false};
        meter.Children.Add(new Border{CornerRadius=new CornerRadius(3),Background=line});
        double share=longest>0?(double)part.Duration/longest:0;
        if(share>0){
            meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(share,GridUnitType.Star),MinWidth=1});
            meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-share,GridUnitType.Star)});
            Grid.SetColumnSpan(meter.Children[0],2);
            meter.Children.Add(new Border{CornerRadius=new CornerRadius(3),Background=part.Running?red:barColor});
        }
        return meter;
    }
    FrameworkElement WorkTimelineRow(WorkSlice part,long longest,bool last){
        var session=part.Session;
        var interval=TimeOfDay(part.FromUtc)+" – "+(part.Running?"进行中":part.EndsAtMidnight?"24:00":TimeOfDay(part.ToUtc));
        var when=Txt(interval,f-2,part.Running?red:muted,true);
        var name=Txt(session.Title,f+1,ink,true);
        name.TextWrapping=TextWrapping.Wrap;
        var entry=Col(when,MarginOf(name,0,6));
        if(session.ParentTitle!=""){
            var parent=Txt("所属待办  "+session.ParentTitle,f-2,muted);
            parent.TextWrapping=TextWrapping.Wrap;
            entry.Children.Add(MarginOf(parent,0,4));
        }
        var length=Txt((part.Running?"已计时  ":"用时  ")+WorkDuration(part.Duration),f-3,muted);
        entry.Children.Add(MarginOf(length,0,7,0,5));
        entry.Children.Add(WorkDurationBar(part,longest));
        var panel=Box(entry,part.Running?tint:card,10,7,true);
        var track=new Grid{Width=17};
        track.Children.Add(new Border{Width=1,Height=last?20:Double.NaN,Background=line,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=last?VerticalAlignment.Top:VerticalAlignment.Stretch});
        track.Children.Add(new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Background=part.Running?red:barColor,
            VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,16,0,0)});
        return Bar(track,MarginOf(panel,4,0,0,8),null);
    }
    FrameworkElement WorkPeriod(string name,string range,List<WorkSlice> entries,long longest){
        var label=Box(Txt(name,f-1,red,true),tint,5,5);
        label.MinWidth=36;
        var heading=Row(label,MarginOf(Txt(range,f-3,muted),8));
        var sum=entries.Count==0?"":WorkDuration(entries.Sum(part=>part.Duration));
        var section=Col(MarginOf(Bar(null,heading,Txt(sum,f-3,muted)),3,10,2,8));
        if(entries.Count==0)section.Children.Add(MarginOf(Txt("无记录",f-2,muted),8,1,0,8));
        for(int i=0;i<entries.Count;i++)section.Children.Add(WorkTimelineRow(entries[i],longest,i==entries.Count-1));
        return section;
    }
    void ShowWorkTimeline(){
        var day=DateTime.Today;
        var rows=Col();
        var summary=Txt("",f-2,muted);
        Button date=null,next=null;
        Action paint=()=>{
            date.Content=Item.Day(day);
            next.IsEnabled=day<DateTime.Today;
            rows.Children.Clear();
            var parts=state.Timing.OnDay(day,DateTime.UtcNow.Ticks).ToList();
            var totals=DayWorkTotals(parts);
            summary.Text="用时分布  ·  "+totals.Count+" 项";
            rows.Children.Add(DailyTimeChart(totals));
            var title=Txt("时间轴",f,ink,true);
            var scale=parts.Count>0?Txt("横条越长，用时越久",f-3,muted):null;
            rows.Children.Add(MarginOf(Bar(null,title,scale),3,16,2,2));
            if(parts.Count==0){
                rows.Children.Add(MarginOf(Txt("这天没有计时记录",f+1,ink,true),10,14));
                var hint=Txt("回到待办清单，点事项旁的秒表设置专注时间。",f-1,muted);
                hint.TextWrapping=TextWrapping.Wrap;
                rows.Children.Add(MarginOf(hint,10,6));
            }
            else{
                long noon=day.Date.AddHours(12).ToUniversalTime().Ticks;
                var segments=parts.SelectMany(part=>part.SplitAt(noon)).ToList();
                long longest=segments.Max(part=>part.Duration);
                rows.Children.Add(WorkPeriod("上午","00:00–12:00",segments.Where(part=>part.FromUtc<noon).ToList(),longest));
                rows.Children.Add(WorkPeriod("下午","12:00–24:00",segments.Where(part=>part.FromUtc>=noon).ToList(),longest));
            }
        };
        date=DateButton(Item.Day(day),value=>{day=Item.Parse(value);paint();},true,false);
        date.ToolTip="选择记录日期";
        var prev=Glyph("\uE76B","前一天",()=>{if(day>DateTime.MinValue.Date){day=day.AddDays(-1);paint();}});
        next=Glyph("\uE76C","后一天",()=>{if(day<DateTime.Today){day=day.AddDays(1);paint();}});
        var today=Btn("今天",()=>{day=DateTime.Today;paint();},red,tint);
        var header=Col(Bar(null,Row(prev,date,next),today),MarginOf(summary,2,10,0,10));
        Window dialog=null;
        Button stop=null;
        stop=Btn("结束当前专注",()=>{
            EndWorkTimer();
            stop.Visibility=Visibility.Collapsed;
            paint();
        },red,tint);
        stop.Visibility=state.Timing.Active==null?Visibility.Collapsed:Visibility.Visible;
        dialog=Dialog("专注记录",rows,Bar(stop,null,Btn("完成",()=>dialog.Close(),contrast,red)),660,header);
        paint();
        dialog.ShowDialog();
    }
}
