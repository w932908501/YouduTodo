using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;

partial class PanelWindow {
    readonly string[] categories={"工作","学习","生活","其他"};
    readonly string[] filters={"仅未完成","全部事项","已完成","循环计划","7 天内到期"};
    int filter, offset;
    ScrollViewer list;
    TextBlock status;
    Grid surface;
    Grid resizeLayer;
    Border edgeTab;
    void Save(){
        if(testing)return;
        try{Store.Save(state,Store.Data);if(status!=null){status.Text="●  已保存";status.Foreground=good;}}
        catch(Exception e){if(status!=null){status.Text="保存失败";status.Foreground=red;}MessageBox.Show(this,e.Message,"无法保存，建议在设置中导出备份");}
    }
    void Refresh(bool reset=false){
        state.Advance();Draw(reset);Save();
    }
    Button RailButton(string icon,string hint,Action action,bool selected=false){
        var button=Glyph(icon,hint,action);
        button.Foreground=selected?sidebar:Brushes.White;
        button.Background=selected?sidebarSelection:Brushes.Transparent;
        button.Width=32;button.Height=32;button.FontSize=17;
        System.Windows.Automation.AutomationProperties.SetName(button,hint);
        return MarginOf(button,0,0,0,9);
    }
    FrameworkElement PlannerRail(){
        var column=new DockPanel{Width=46,Background=sidebar};
        var settings=RailButton("\uE713","设置",Settings);
        var foot=Col(settings);
        if(Edge==DockEdge.Right)foot.Children.Add(PanelResizeHandle());
        else foot.Margin=new Thickness(0,0,0,8);
        DockPanel.SetDock(foot,Dock.Bottom);
        column.Children.Add(foot);
        var mark=new Grid{Width=26,Height=26,Margin=new Thickness(0,11,0,23)};
        mark.Children.Add(new System.Windows.Shapes.Ellipse{Stroke=Brushes.White,StrokeThickness=1.6});
        mark.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M 6,13 L 11,18 L 20,8 M 13,2 L 13,4 M 2,13 L 4,13 M 22,13 L 24,13"),
            Stroke=Brushes.White,StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round
        });
        var home=RailButton("\uE9D5","返回待办清单",()=>{filter=0;Draw(true);},true);
        var calendar=RailButton("\uE787",state.Chart?"收起周期视图":"展开周期视图",ToggleChart);
        var countdown=RailButton("\uE916","专注时间",ShowCountdownSettings);
        var health=RailButton("\uEB51","健康提醒",ShowHealthSettings);
        Button palette=null;
        palette=RailButton("\uE790","切换主题",()=>ChooseTheme(palette));
        var pin=RailButton("\uE718",state.Fixed?"取消固定，移开自动隐藏":"固定到屏幕边缘",ToggleDock);
        if(state.Fixed)pin.Foreground=sidebarSelection;
        var flip=RailButton(state.Left?"\uE76C":"\uE76B",state.Left?"切换到右侧":"切换到左侧",Flip);
        column.Children.Add(Col(mark,home,calendar,countdown,health,palette,pin,flip));
        return column;
    }
    TextBlock Heading(string title,double size){
        var text=Txt(title,size,ink,true);
        text.FontFamily=new FontFamily("Georgia, Noto Serif SC, SimSun, Microsoft YaHei UI");
        text.FontWeight=FontWeights.Bold;
        return text;
    }
    FrameworkElement FilterTab(string label,int count,int index){
        bool selected=filter==index;
        var button=Btn(label+" "+count,()=>{filter=index;Draw(true);},selected?red:muted,null,null,f-1);
        button.Padding=new Thickness(0,4,0,6);
        if(selected)button.FontWeight=FontWeights.Bold;
        return new Border{Child=button,BorderBrush=selected?red:line,BorderThickness=new Thickness(0,0,0,selected?2:1)};
    }
    FrameworkElement PlannerHeader(int active,int soon,int done){
        var dragArea=new Grid();
        dragArea.Children.Add(Txt(Brand.Name,f-1,ink,true));
        dragArea.Children.Add(PanelDragHandle());
        var header=Bar(null,dragArea,Row(Glyph("\uE921","最小化到托盘",HideToTray),Glyph("\uE8BB","退出",Close)));
        var today=DateTime.Today;
        var date=Heading(today.ToString("M月d日"),f+16);
        var weekday=Txt("周"+"日一二三四五六"[(int)today.DayOfWeek],f,muted,true);
        var stamp=new Viewbox{StretchDirection=System.Windows.Controls.StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Left,Child=Row(date,MarginOf(weekday,8,6))};
        var create=Btn("＋ 新建待办",()=>Edit(null,null),contrast,red,"新建待办  (Ctrl + N)",f-1);
        create.Padding=new Thickness(10,6,10,6);
        create.FontWeight=FontWeights.SemiBold;
        var tabs=Even(FilterTab("进行中",active,0),FilterTab("7天内到期",soon,4),FilterTab("已完成",done,2));
        var filterButton=Picker(filters,filter,k=>{filter=k;Draw(true);});
        filterButton.BorderThickness=new Thickness(0);
        filterButton.Background=Brushes.Transparent;
        filterButton.FontSize=f-1;
        filterButton.Height=29;
        var workHistory=Btn("专注记录",ShowWorkTimeline,red,tint,"查看每天的专注统计和时间轴",Math.Min(f-1,14));
        workHistory.Padding=new Thickness(8,3,8,3);
        var listTitle=Bar(null,Row(Heading("待办清单",f+3),MarginOf(workHistory,8)),filterButton);
        var chart=Col(Chart());
        if(state.Chart)chart.Children.Add(ChartGrip());
        var timelinePanel=new Border{Background=timeline,Child=chart,BorderBrush=line,
            BorderThickness=new Thickness(0,1,0,1),Padding=new Thickness(0,6,0,0)};
        return Col(MarginOf(header,14,4,8,4),new Border{Height=1,Background=line},
            MarginOf(Bar(null,MarginOf(stamp,0,0,7),create),14,12,13,10),
            timelinePanel,MarginOf(tabs,8,4,8),MarginOf(listTitle,14,7,7,5),MarginOf(new Border{Height=1,Background=line},14,0,13));
    }
    void Draw(bool reset=false){
        double scroll=list==null||reset?0:list.VerticalOffset;
        Palette();
        var layout=new DockPanel{Background=bg};
        var railPanel=PlannerRail();
        DockPanel.SetDock(railPanel,Dock.Left);
        layout.Children.Add(railPanel);
        var active=state.Items.Where(t=>!t.Done&&t.Visible()).ToList();
        var soon=active.Where(t=>t.Due!=""&&!t.Late()&&t.End()<DateTime.Today.AddDays(7)).ToList();
        int done=state.Items.Count(t=>t.Done);
        var header=PlannerHeader(active.Count,soon.Count,done);
        DockPanel.SetDock(header,Dock.Top);
        layout.Children.Add(header);
        status=Txt("●  已保存",f-3,good);
        var footer=Bar(null,WorkTimerFooter(),Row(status,Edge==DockEdge.Right?(UIElement)new Border{Width=12}:PanelResizeHandle()));
        footer.MinHeight=24;
        var bottom=new Border{Child=footer,BorderBrush=line,BorderThickness=new Thickness(0,1,0,0)};
        DockPanel.SetDock(bottom,Dock.Bottom);
        layout.Children.Add(bottom);
        IEnumerable<Item> shown=active;
        if(filter==1)shown=state.Items;
        if(filter==2)shown=state.Items.Where(x=>x.Done);
        if(filter==3)shown=state.Items.Where(x=>x.Repeat>0);
        if(filter==4)shown=soon;
        var sorted=shown.OrderBy(x=>x.Done).ThenByDescending(x=>x.Pin).ThenBy(x=>x.End()).ToList();
        var cards=Col();
        foreach(var t in sorted)cards.Children.Add(Card(t));
        if(sorted.Count==0){
            var msg=Txt(filter!=0?"暂无符合条件的事项":done>0?"当前待办已完成":"还没有待办",f+1,ink,true);
            msg.HorizontalAlignment=HorizontalAlignment.Center;
            var tip=Txt(filter!=0?"切换筛选查看其他任务":"点击「新建待办」或按 Ctrl + N",f-1,muted);
            tip.HorizontalAlignment=HorizontalAlignment.Center;
            var empty=Col(MarginOf(msg,0,18,0,5),MarginOf(tip,0,0,0,18));
            if(filter!=0)empty.Children.Add(MarginOf(Btn("查看未完成",()=>{filter=0;Draw(true);},red,tint),28,0,28,18));
            cards.Children.Add(empty);
        }
        list=Scroll(cards);
        layout.Children.Add(MarginOf(list,10,0,6));
        var frame=Box(layout,bg,0,0,true);
        surface=new Grid{Background=Brushes.Transparent};
        surface.Children.Add(frame);
        resizeLayer=PanelResizeEdges();
        surface.Children.Add(resizeLayer);
        edgeTab=new Border{Background=red,Visibility=Visibility.Collapsed};
        if(Edge==DockEdge.Top){
            edgeTab.Height=4;
            edgeTab.VerticalAlignment=VerticalAlignment.Bottom;
        }else{
            edgeTab.Width=4;
            edgeTab.HorizontalAlignment=Edge==DockEdge.Left?HorizontalAlignment.Right:HorizontalAlignment.Left;
        }
        surface.Children.Add(edgeTab);
        Content=surface;
        list.ScrollToVerticalOffset(scroll);
        SetSlide();
    }
    void TaskMenu(Button anchor,Item task,Action edit){
        var actions=new List<string>{"编辑或删除"};
        if(!task.Done){
            actions.Add("添加子事项");
            actions.Add(task.Pin?"取消置顶":"置顶");
        }
        Choose(anchor,actions.ToArray(),index=>{
            if(index==0)edit();
            else if(index==1)Edit(null,task);
            else {task.Pin=!task.Pin;Refresh(true);}
        });
    }
    UIElement Card(Item t){
        var content=Col();
        Action open=()=>Edit(t,null);
        var name=Link(t.Title,open,f+1,t.Done?muted:ink,true);
        name.TextWrapping=TextWrapping.Wrap;
        name.MaxHeight=(f+1)*3.2;
        if(t.Done)name.TextDecorations=TextDecorations.Strikethrough;
        var tools=Row();
        var stamp=t.Due==""?"无限期":Item.Parse(t.Due).ToString("M/d");
        if(t.Due==Item.Day(DateTime.Today))stamp="今天";
        var due=Link(stamp,open,f-2,!t.Done&&(t.Late()||stamp=="今天")?deadline:muted);
        due.ToolTip=t.Due==""?"无限期":t.Due+" "+t.Time;
        tools.Children.Add(MarginOf(due,5,0,3));
        Button more=null;
        more=Glyph("\uE712","更多操作",()=>TaskMenu(more,t,open));
        tools.Children.Add(more);
        var lead=Row();
        if(t.Subs.Count>0||t.Note!=""){
            var fold=Glyph(t.Fold?"\uE76C":"\uE70D",t.Fold?"展开":"收起",()=>{t.Fold=!t.Fold;Refresh();});
            fold.Width=17;fold.FontSize=10;
            lead.Children.Add(fold);
        }
        lead.Children.Add(Check(t,null));
        var title=new DockPanel();
        var tags=Row();
        tags.Children.Add(TaskTimer(t,null));
        if(t.Category!=""){
            var accent=CategoryColor(t.Category);
            bool colored=state.Theme==State.Pine&&accent!=barColor;
            var tag=Box(Txt(t.Category,Math.Max(10,f-4),colored?ink:state.Theme==State.Starry?accent:red),colored?accent:tint,0,4);
            tag.Padding=new Thickness(5,2,5,2);
            tag.VerticalAlignment=VerticalAlignment.Center;
            tags.Children.Add(tag);
        }
        if(t.Pin&&!t.Done){
            var pin=Glyph("\uE718","取消置顶",()=>{t.Pin=false;Refresh(true);});
            pin.Foreground=deadline;pin.Width=21;
            pin.RenderTransformOrigin=new Point(.5,.5);
            pin.RenderTransform=new RotateTransform(-45);
            tags.Children.Add(pin);
        }
        DockPanel.SetDock(tags,Dock.Right);
        title.Children.Add(tags);
        title.Children.Add(MarginOf(name,4,0,5));
        content.Children.Add(Bar(lead,title,tools));
        double indent=lead.Children.Count==2?47:30;
        var detail=new List<string>();
        if(t.Time!="")detail.Add(t.Time);
        if(t.Late())detail.Add("已逾期");
        else if(!t.Visible())detail.Add(Item.Parse(t.Due).AddDays(-t.Lead).ToString("M/d")+" 出现");
        else if(!t.Done&&t.Due!=""&&stamp!="今天"){
            int days=(Item.Parse(t.Due)-DateTime.Today).Days;
            detail.Add(days==1?"明天":"剩 "+days+" 天");
        }
        if(t.Place!="")detail.Add(t.Place);
        if(t.Repeat>0)detail.Add(new[]{"","每周","每月","每年"}[t.Repeat]);
        if(t.Files.Count>0)detail.Add(t.Files.Count+" 附件");
        if(detail.Count>0)content.Children.Add(MarginOf(Link(string.Join("  ·  ",detail),open,f-3,t.Late()?deadline:muted),indent,1,5,1));
        if(t.Note!=""&&!t.Fold)content.Children.Add(MarginOf(Link(t.Note,open,f-2,muted),indent,3,3,3));
        if(t.Subs.Count>0){
            int n=t.Subs.Count(s=>s.Done);
            var track=new Grid{Height=4,VerticalAlignment=VerticalAlignment.Center,Background=line,MaxWidth=155,HorizontalAlignment=HorizontalAlignment.Stretch};
            var fill=new Border{Background=red,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(2)};
            track.Children.Add(fill);
            track.SizeChanged+=delegate{fill.Width=track.ActualWidth*n/t.Subs.Count;};
            var progress=Bar(MarginOf(Txt(n+"/"+t.Subs.Count,f-2,muted),0,0,9),track,null);
            progress.Width=175;progress.HorizontalAlignment=HorizontalAlignment.Left;
            content.Children.Add(MarginOf(progress,indent,3,5,2));
        }
        if(!t.Fold&&t.Subs.Count>0){
            var children=Col();
            foreach(var sub in t.Subs){
                var text=Link(sub.Title,()=>Edit(sub,t),f-1,sub.Done?muted:ink);
                if(sub.Done)text.TextDecorations=TextDecorations.Strikethrough;
                string date=sub.Due==""?"":Item.Parse(sub.Due).ToString("M/d")+" "+sub.Time;
                var branch=new Border{Height=1,Width=10,Background=line,VerticalAlignment=VerticalAlignment.Center};
                var actions=Row(TaskTimer(sub,t),Link(date,()=>Edit(sub,t),f-3,sub.Late()?deadline:muted));
                children.Children.Add(MarginOf(Bar(Row(branch,Check(sub,t)),MarginOf(text,3,0,4),actions),0,2,0,2));
            }
            if(!t.Done){
                var add=Btn("＋ 添加子事项",()=>Edit(null,t),red,null,null,f-2);
                add.HorizontalAlignment=HorizontalAlignment.Left;
                children.Children.Add(MarginOf(add,9));
            }
            content.Children.Add(MarginOf(new Border{Child=children,BorderBrush=line,BorderThickness=new Thickness(1,0,0,0)},indent-17,5,6));
        }
        return new Border{Child=content,Padding=new Thickness(0,10,0,10),BorderThickness=new Thickness(0,0,0,1),BorderBrush=line};
    }
    Button Check(Item x,Item parent){
        var b=Glyph("",x.Done?"恢复":"标记完成",()=>{
            x.Done=!x.Done;
            if(x.Done)StopTimingFor(x);
            if(parent==null)x.Fold=x.Done;
            else if(!x.Done){parent.Done=false;parent.Fold=false;}
            else if(parent.Subs.All(a=>a.Done))parent.Fold=true;
            Refresh();
        });
        double diameter=parent==null?f+3:f+1;
        var circle=Box(null,x.Done?red:Brushes.Transparent,0,diameter);
        circle.Height=circle.Width=diameter;
        circle.BorderBrush=x.Done?red:muted;
        circle.BorderThickness=new Thickness(1.2);
        if(x.Done){
            var tick=Txt("\uE73E",diameter*.65,contrast,true);
            tick.HorizontalAlignment=HorizontalAlignment.Center;
            circle.Child=tick;
        }
        b.Content=circle;
        return b;
    }
    bool ValidateTime(string day,string value){
        TimeSpan t;
        return value==""||(day!=""&&TimeSpan.TryParseExact(value,@"hh\:mm",null,out t));
    }
}
