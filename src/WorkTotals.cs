using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

partial class PanelWindow {
    sealed class WorkTotal {
        public string Title, ParentTitle;
        public long Ticks;
    }

    static List<WorkTotal> DayWorkTotals(IEnumerable<WorkSlice> slices){
        return slices.Where(s=>s.Duration>0)
            .GroupBy(s=>s.Session.ItemId)
            .Select(group=>{
                var latest=group.Last().Session;
                return new WorkTotal{Title=latest.Title,ParentTitle=latest.ParentTitle,
                    Ticks=group.Sum(part=>part.Duration)};
            }).OrderByDescending(t=>t.Ticks).ThenBy(t=>t.Title).ToList();
    }

    static Point RingPoint(double angle){
        return new Point(57+49*Math.Sin(angle),57-49*Math.Cos(angle));
    }
    static string TotalClock(long ticks){
        var span=TimeSpan.FromTicks(ticks);
        return String.Format("{0:00}:{1:00}:{2:00}",(long)span.TotalHours,span.Minutes,span.Seconds);
    }
    FrameworkElement DailyTimeChart(List<WorkTotal> totals){
        var swatches=(DarkTheme
            ?new[]{"8BD7BA","AABCF4","F4BD70","E8AEC9","CDB9EF","90D4E3","EE987F"}
            :new[]{"338364","577CBA","B57621","9F5E83","7B6BAD","3A8996","BE6253"}).Select(B).ToArray();
        var ring=new Grid{Width=114,Height=114,VerticalAlignment=VerticalAlignment.Center};
        ring.Children.Add(new Ellipse{Width=112,Height=112,Stroke=line,StrokeThickness=14});
        var legend=Col();
        long total=totals.Sum(t=>t.Ticks);
        double angle=0;
        for(int i=0;i<totals.Count;i++){
            var entry=totals[i];
            var color=swatches[i%swatches.Length];
            double sweep=2*Math.PI*entry.Ticks/total;
            string name=entry.ParentTitle==""?entry.Title:entry.ParentTitle+" / "+entry.Title;
            string details=name+" · "+WorkDuration(entry.Ticks);
            if(totals.Count==1){
                ring.Children.Add(new Ellipse{Width=112,Height=112,Stroke=color,StrokeThickness=14,Tag=entry,ToolTip=details});
            }else{
                var arc=new ArcSegment(RingPoint(angle+sweep),new Size(49,49),0,sweep>Math.PI,SweepDirection.Clockwise,true);
                var figure=new PathFigure{StartPoint=RingPoint(angle),IsFilled=false};
                figure.Segments.Add(arc);
                var geometry=new PathGeometry();
                geometry.Figures.Add(figure);
                ring.Children.Add(new Path{Data=geometry,Stroke=color,StrokeThickness=14,Tag=entry,ToolTip=details});
            }
            angle+=sweep;
            var marker=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(2),Background=color,
                VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(1,5,7,0)};
            var title=Txt(entry.Title,f-1,ink,true);
            title.ToolTip=name;
            if(entry.ParentTitle!="")
                System.Windows.Automation.AutomationProperties.SetHelpText(title,"所属待办 "+entry.ParentTitle);
            var duration=Txt(WorkDuration(entry.Ticks),f-2,muted);
            legend.Children.Add(MarginOf(Bar(marker,Col(title,MarginOf(duration,0,2)),null),0,2,6,5));
        }
        var sum=Txt(TotalClock(total),16,ink,true);
        sum.HorizontalAlignment=HorizontalAlignment.Center;
        var caption=Txt("当日总用时",11,muted);
        caption.HorizontalAlignment=HorizontalAlignment.Center;
        var readout=Col(sum,caption);
        readout.VerticalAlignment=VerticalAlignment.Center;
        readout.IsHitTestVisible=false;
        ring.Children.Add(readout);
        if(totals.Count==0)legend.Children.Add(Txt("暂无用时",f-1,muted));
        var detail=Scroll(legend);
        detail.MaxHeight=122;
        detail.VerticalAlignment=VerticalAlignment.Center;
        return Box(Bar(MarginOf(ring,0,0,10),detail,null),card,9,8,true);
    }
}
