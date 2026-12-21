using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

partial class PanelWindow {
    Grid chartViewport;
    bool adjustingChart;
    double LimitChart(double requested){
        double max=Math.Max(60,Height-410-(f-14)*5);
        double natural=Math.Min(280,Height*.20);
        return Math.Round(Math.Min(max,Math.Max(60,requested==0?natural:requested)));
    }
    static readonly ControlTemplate chartGripTemplate=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'>
                <Grid Background='Transparent'><Border Width='48' Height='4' CornerRadius='2' Opacity='.65' Background='{TemplateBinding Foreground}'/></Grid>
              </ControlTemplate>");
    Thumb ChartGrip(){
        var grip=new Thumb{Height=16,Cursor=Cursors.SizeNS,Foreground=muted,ToolTip="上下拖动调整显示区域，双击恢复默认高度",
            Template=chartGripTemplate};
        grip.MouseEnter+=delegate{grip.Foreground=red;};
        grip.MouseLeave+=delegate{grip.Foreground=muted;};
        grip.DragDelta+=(s,e)=>{
            adjustingChart=true;
            chartViewport.Height=LimitChart(Math.Max(1,chartViewport.Height+e.VerticalChange));
        };
        grip.DragCompleted+=(s,e)=>{
            adjustingChart=false;
            if(!e.Canceled){state.ChartHeight=(int)chartViewport.Height;Save();}
            else chartViewport.Height=LimitChart(state.ChartHeight);
        };
        grip.PreviewMouseLeftButtonDown+=(s,e)=>{
            if(e.ClickCount!=2)return;
            e.Handled=true;state.ChartHeight=0;chartViewport.Height=LimitChart(0);Save();
        };
        return grip;
    }
    void ToggleChart(){
        state.Chart=!state.Chart;
        Refresh();
    }
    static DateTime WeekStart(DateTime day,int offset){
        int sinceMonday=((int)day.DayOfWeek+6)%7;
        return day.Date.AddDays(7*offset-sinceMonday);
    }
    const double ElapsedOpacity=.28;
    FrameworkElement Chart(){
        chartViewport=null;
        if(!state.Chart)return MarginOf(Bar(null,Link("周期视图",ToggleChart,f+1,ink,true),Glyph("\uE70D","展开周期视图",ToggleChart)),13,0,10,6);
        var today=DateTime.Today;
        var start=state.Month?new DateTime(today.Year,today.Month,1).AddMonths(offset):WeekStart(today,offset);
        int days=state.Month?DateTime.DaysInMonth(start.Year,start.Month):state.SingleWeek?7:14;
        var end=start.AddDays(days);
        var label=state.Month?start.ToString("yyyy 年 M 月"):start.ToString("M/d")+" – "+end.AddDays(-1).ToString("M/d");
        int selected=state.Month?2:state.SingleWeek?0:1;
        var scales=Row();
        for(int index=0;index<3;index++){
            int k=index;
            var option=Btn(new[]{"1 周","2 周","月"}[k],()=>{
                if(k==selected)return;
                if(k==2||state.Month)offset=0;
                state.Month=k==2;state.SingleWeek=k==0;Refresh();
            },selected==k?contrast:ink,selected==k?red:null,new[]{"周一至周日","连续两周","自然月"}[k],Math.Min(13,f-2));
            option.Padding=new Thickness(5,2,5,2);
            if(selected==k)option.FontWeight=FontWeights.SemiBold;
            scales.Children.Add(option);
        }
        var range=Link(label,()=>{offset=0;Draw();},11,muted);
        var heading=Heading("周期视图",f+1);
        heading.Cursor=Cursors.Hand;
        heading.ToolTip="收起周期视图";
        heading.MouseLeftButtonUp+=delegate{ToggleChart();};
        var scaleGroup=Box(scales,bg,0,6,true);
        scaleGroup.VerticalAlignment=VerticalAlignment.Center;
        var todayButton=Btn("今天",()=>{offset=0;Draw();},ink,null,"回到今天",12);
        todayButton.BorderBrush=line;
        var nav=Row(Glyph("\uE76B","上个周期",()=>{offset--;Draw();}),todayButton,
            Glyph("\uE76C","下个周期",()=>{offset++;Draw();}));
        var title=Col(heading,range);
        var top=Bar(null,title,Row(scaleGroup,MarginOf(nav,5)));
        var panel=Col(top);
        var dates=new Grid();var grid=new Grid();
        for(int i=0;i<days;i++){
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var day=start.AddDays(i);
            bool now=day==today;
            bool skip=state.Month&&!now&&(day.Day%2==0||Math.Abs((day-today).Days)==1);
            if(days==7){
                var weekday=Txt("周"+"一二三四五六日"[i],11,now?red:muted,now);
                weekday.HorizontalAlignment=HorizontalAlignment.Center;
                Grid.SetColumn(weekday,i);dates.Children.Add(weekday);
                weekday.VerticalAlignment=VerticalAlignment.Top;
            }
            var num=Txt(skip?"":day.Day.ToString(),state.Month?9:days==7?13:11,now?contrast:ink,now);
            num.HorizontalAlignment=HorizontalAlignment.Center;num.TextTrimming=TextTrimming.None;
            var cell=Box(num,now?red:Brushes.Transparent,0,days==7?12:5);
            cell.Height=days==7?24:20;
            if(days==7){cell.Width=24;cell.Margin=new Thickness(0,17,0,0);}
            if(state.Month){
                cell.Width=16;
                cell.Margin=new Thickness(-4,0,-4,0);
            }
            cell.ToolTip=day.ToLongDateString();
            Grid.SetColumn(cell,i);dates.Children.Add(cell);
            var column=new Border{BorderBrush=line,BorderThickness=new Thickness(0,0,.5,0)};
            Grid.SetColumn(column,i);grid.Children.Add(column);
            if(days==14&&i==6){
                var divider=new Border{Width=1,Background=muted,Opacity=.45,HorizontalAlignment=HorizontalAlignment.Right,IsHitTestVisible=false};
                Grid.SetColumn(divider,i);grid.Children.Add(divider);
            }
        }
        panel.Children.Add(MarginOf(dates,0,5,7));
        var rows=Col();Grid.SetColumnSpan(rows,days);grid.Children.Add(rows);
        Action<Item,Item> bar=(t,parent)=>{
            bool child=parent!=null;
            var a=Item.Parse(t.Start);var b=t.End().Date;
            if(a>=end||b<start)return;
            int from=Math.Max(0,(a-start).Days),to=Math.Min(days,(b-start).Days+1);
            int passedUntil=Math.Min(to,Math.Max(from,(today-start).Days));
            bool hasPast=passedUntil>from,hasFuture=to>passedUntil;
            bool joined=hasPast&&hasFuture;
            var strip=new Grid{Height=child?f+6:f+12,ClipToBounds=true};
            Brush categoryColor=CategoryColor(t.Category);
            Brush brush=child?tint:categoryColor;
            if(t.Late())brush=new LinearGradientBrush(B("B74A37").Color,B("F08E62").Color,20);
            if(t.Due==""){
                var fade=((SolidColorBrush)brush).Color;
                brush=new LinearGradientBrush(new GradientStopCollection{new GradientStop(fade,0),new GradientStop(fade,.62),new GradientStop(Color.FromArgb(0,fade.R,fade.G,fade.B),1)},0);
            }
            var span=Box(null,brush,0,3);span.HorizontalAlignment=HorizontalAlignment.Left;
            span.Height=strip.Height-5;
            if(joined)span.CornerRadius=new CornerRadius(0,3,3,0);
            var pastColor=t.Late()?B(DarkTheme?"F08E62":"B74A37"):categoryColor;
            var past=Box(null,pastColor,0,3);
            if(joined)past.CornerRadius=new CornerRadius(3,0,0,3);
            past.Opacity=child?.17:ElapsedOpacity;
            past.HorizontalAlignment=HorizontalAlignment.Left;
            past.Height=span.Height;
            past.Name="ElapsedSegment";
            if(hasPast)strip.Children.Add(past);
            if(hasFuture)strip.Children.Add(span);
            var text=Link(t.Title,()=>Edit(t,parent),Math.Max(10,f-(child?3:2)),ink,!child);
            text.HorizontalAlignment=HorizontalAlignment.Left;
            text.ClipToBounds=true;
            text.Foreground=contrast;
            if(!hasFuture||child||(state.Theme==State.Pine&&categoryColor!=barColor))text.Foreground=ink;
            if(hasFuture&&t.Late())text.Foreground=Brushes.White;
            text.ToolTip=t.Title+"   "+t.Start+" 至 "+(t.Due==""?"无限期":t.Due+" "+t.Time);
            strip.Children.Add(text);
            foreach(var segment in new FrameworkElement[]{span,past}){
                segment.Cursor=Cursors.Hand;
                segment.MouseLeftButtonUp+=delegate{Edit(t,parent);};
                segment.ToolTip=text.ToolTip;
            }
            strip.SizeChanged+=delegate{
                double w=strip.ActualWidth/days;
                double dpi=VisualTreeHelper.GetDpi(strip).DpiScaleX;
                double x=Math.Round(w*from*dpi)/dpi,right=Math.Round(w*to*dpi)/dpi;
                double split=Math.Round(w*passedUntil*dpi)/dpi;
                if(hasPast){past.Width=split-x;past.Margin=new Thickness(x,0,0,0);}
                if(hasFuture){span.Width=right-split;span.Margin=new Thickness(split,0,0,0);}
                double titleStart=hasFuture?split:x;
                double segmentWidth=right-titleStart;
                double padding=Math.Min(5,segmentWidth*.15);
                text.Margin=new Thickness(titleStart+padding,0,0,0);
                text.Width=Math.Max(0,segmentWidth-2*padding);
            };
            rows.Children.Add(strip);
        };
        foreach(var t in state.Items.Where(x=>!x.Done).OrderByDescending(x=>x.Pin).ThenBy(x=>x.End())){
            bar(t,null);
            if(!state.HideChartSubtasks)
                foreach(var sub in t.Subs.Where(s=>!s.Done))bar(sub,t);
        }
        double h=LimitChart(state.ChartHeight);
        if(rows.Children.Count==0){
            var msg=Txt("这段时间暂无安排",f-1,muted);msg.HorizontalAlignment=HorizontalAlignment.Center;msg.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumnSpan(msg,days);grid.Children.Add(msg);
        }
        var scroll=Scroll(grid);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Visible;
        scroll.VerticalContentAlignment=VerticalAlignment.Stretch;
        var viewport=new Grid{Height=h};
        chartViewport=viewport;
        viewport.SizeChanged+=delegate{grid.MinHeight=viewport.ActualHeight;};
        viewport.Children.Add(scroll);
        panel.Children.Add(viewport);
        var legend=Row();
        Brush[] colors={barColor,tint,B("DF8455"),new LinearGradientBrush(((SolidColorBrush)barColor).Color,Colors.Transparent,0)};
        int ix=0;
        foreach(string s in new[]{"进行中","子事项","逾期","无限期"}){
            legend.Children.Add(MarginOf(new Border{Width=12,Height=7,CornerRadius=new CornerRadius(1),Background=colors[ix++]},3,0,4));
            legend.Children.Add(MarginOf(Txt(s,f-3,muted),0,0,8));
        }
        var elapsedKey=new Border{Width=12,Height=7,CornerRadius=new CornerRadius(1),
            Background=barColor,Opacity=ElapsedOpacity,VerticalAlignment=VerticalAlignment.Center};
        legend.Children.Add(MarginOf(elapsedKey,3,0,4));
        legend.Children.Add(Txt("已过",f-3,muted));
        bool showSubtasks=!state.HideChartSubtasks;
        var subtasks=Btn(showSubtasks?"隐藏子事项":"显示子事项",()=>{
            state.HideChartSubtasks=!state.HideChartSubtasks;
            Draw();Save();
        },showSubtasks?red:ink,showSubtasks?tint:bg,"切换周期视图中的子事项",Math.Max(9,f-4));
        subtasks.BorderBrush=showSubtasks?red:muted;
        subtasks.FontWeight=FontWeights.SemiBold;
        subtasks.MinHeight=21;
        subtasks.Padding=new Thickness(6,2,6,2);
        var legendScale=new Viewbox{Child=legend,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left};
        panel.Children.Add(MarginOf(Bar(subtasks,MarginOf(legendScale,8),null),0,4,0,0));
        return MarginOf(panel,12,0,9);
    }
}
