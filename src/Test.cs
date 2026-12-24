#if SELFTEST
using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Collections.Generic;
partial class PanelWindow {
    static IEnumerable<T> Parts<T>(DependencyObject root) where T:DependencyObject {
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var item in Parts<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
    static void Tap(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    void WorkTimingTests(){
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        File.WriteAllText("test.log","");
        var day=DateTime.Today;
        var nine=day.AddHours(9).ToUniversalTime();
        var task=new Item{Title="写项目报告",Due=Item.Day(day),Repeat=1};
        var child=task.NewSub("列提纲");
        task.Subs.Add(child);
        var boundaryLog=new WorkLog();
        boundaryLog.Start(task,null,nine.Ticks);
        Assert(!boundaryLog.OnDay(day,nine.AddSeconds(59).Ticks).Any(),"running segment under a minute is hidden");
        Assert(boundaryLog.Stop(nine.AddMinutes(1).Ticks-1)&&boundaryLog.History.Count==0&&boundaryLog.Active==null,
            "stopping just below one minute clears the timer without recording time");
        var midnight=day.ToUniversalTime();
        boundaryLog.Start(task,null,midnight.AddSeconds(-30).Ticks);
        var exactlyOneMinute=midnight.AddSeconds(30);
        boundaryLog.Stop(exactlyOneMinute.Ticks);
        Assert(boundaryLog.History.Count==1,"exactly one minute is recorded");
        boundaryLog.History.Add(new WorkSession{ItemId=task.TimerId,Title=task.Title,StartedUtc=nine.Ticks,
            EndedUtc=nine.AddSeconds(59).Ticks});
        Assert(boundaryLog.OnDay(day,nine.AddHours(1).Ticks).Single().Duration==TimeSpan.FromSeconds(30).Ticks&&
            boundaryLog.OnDay(day.AddDays(-1),nine.Ticks).Single().Duration==TimeSpan.FromSeconds(30).Ticks,
            "one-minute session keeps both dates while older short entries stay out of statistics");
        var log=state.Timing;
        log.Start(task,null,nine.Ticks);
        Assert(log.IsRunning(task)&&log.History.Count==0,"parent timer starts");
        log.Start(child,task,nine.AddMinutes(10).Ticks);
        Assert(log.History.Single().EndedUtc==nine.AddMinutes(10).Ticks&&log.IsRunning(child),"switching closes previous timer");
        Assert(log.IsRunning(Store.Clone(task).Subs[0]),"editor clone keeps running item identity");
        var repeat=task.Next();
        Assert(repeat.TimerId==""&&repeat.Subs[0].TimerId=="","recurring tasks start without old timing identity");
        log.Stop(nine.AddMinutes(30).Ticks);
        Assert(log.Active==null&&log.History.Count==2&&log.History[1].ParentTitle==task.Title,"stop stores parent name");
        var late=day.AddDays(-1).AddHours(23).AddMinutes(50).ToUniversalTime();
        log.Start(task,null,late.Ticks);
        var afterMidnight=day.AddMinutes(12).ToUniversalTime();
        log.Stop(afterMidnight.Ticks);
        var yesterday=log.OnDay(day.AddDays(-1),nine.Ticks).Single();
        var today=log.OnDay(day,nine.Ticks).First();
        Assert(yesterday.EndsAtMidnight&&yesterday.ToUtc-yesterday.FromUtc==TimeSpan.FromMinutes(10).Ticks,
            "cross-midnight session appears until midnight on previous date");
        Assert(today.ToUtc-today.FromUtc==TimeSpan.FromMinutes(12).Ticks,"remaining time appears on second date");
        var totals=DayWorkTotals(log.OnDay(day,nine.Ticks));
        Assert(totals.Count==2&&totals.All(t=>t.Ticks==TimeSpan.FromMinutes(20+(t.Title==task.Title?2:0)).Ticks),
            "daily total groups repeated segments and counts only time on the selected date");
        long noon=day.AddHours(12).ToUniversalTime().Ticks;
        var lunch=new WorkSlice{Session=log.History[0],FromUtc=noon-TimeSpan.FromMinutes(30).Ticks,
            ToUtc=noon+TimeSpan.FromMinutes(15).Ticks};
        var split=lunch.SplitAt(noon).ToArray();
        Assert(split.Length==2&&split[0].ToUtc==noon&&split[1].FromUtc==noon&&
            split.Sum(part=>part.Duration)==lunch.Duration,"splitting at noon preserves total duration");
        lunch.ToUtc=noon;
        Assert(lunch.SplitAt(noon).Count()==1,"a session ending at noon appears only in the morning");
        lunch.Running=true;
        split=lunch.SplitAt(noon).ToArray();
        Assert(!split[0].Running&&split[1].Running&&split[1].FromUtc==noon&&split[1].Duration==0,
            "a running session becomes active in the afternoon at noon");
        state.Items.Add(task);
        log.Start(child,task,Math.Max(day.ToUniversalTime().Ticks,DateTime.UtcNow.AddSeconds(-5).Ticks));
        Store.Save(state,"timing.json");
        var restored=Store.Load("timing.json");
        Assert(restored.Timing.History.Count==3&&restored.Timing.IsRunning(restored.Items[0].Subs[0]),"timing round trip");
        File.WriteAllText("legacy.json","{\"Version\":1,\"Items\":[]}");
        Assert(Store.Load("legacy.json").Timing.History.Count==0,"old task data loads without a time log");
        task.Repeat=0;
        state.Fixed=false;Width=396;Height=740;
        Draw();Left=-30000;Top=-30000;ShowActivated=false;Show();UpdateLayout();
        Width=350;filter=4;Draw();UpdateLayout();
        var narrowHistory=Parts<Button>(surface).Single(b=>Equals(b.Content,"专注记录"));
        var narrowFilter=Parts<Button>(surface).Single(b=>Equals(b.Content,"7 天内到期  ﹀"));
        Assert(narrowHistory.TranslatePoint(new Point(narrowHistory.ActualWidth,0),surface).X<=
            narrowFilter.TranslatePoint(new Point(),surface).X,"history label fits beside the filter at minimum width");
        Width=396;filter=0;Draw();UpdateLayout();
        var timeline=Parts<Button>(surface).Single(b=>Equals(b.Content,"专注记录"));
        Picture(surface,"work-history-entry.png");
        Assert(Parts<Button>(surface).Any(b=>Equals(b.ToolTip,"结束专注")),"running child shows a stop button");
        VisitDialog(()=>Tap(timeline),dialog=>{
            Assert(dialog.Title=="专注记录"&&Parts<TextBlock>(dialog).Any(t=>t.Text=="写项目报告"),"timeline displays today's sessions");
            Assert(Parts<TextBlock>(dialog).Any(t=>t.Text=="当日总用时")&&Parts<System.Windows.Shapes.Path>(dialog).Count(p=>p.Tag is WorkTotal)==2,
                "daily chart displays one slice per timed task");
            Picture(dialog,"timeline.png");
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.ToolTip,"前一天")));
            Assert(Parts<TextBlock>(dialog).Any(t=>t.Text.EndsWith("24:00")),"previous day shows session up to midnight");
            Assert(Parts<System.Windows.Shapes.Ellipse>(dialog).Count(e=>e.Tag is WorkTotal)==1,"one-task date displays a full ring");
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,"今天")));
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,"结束当前专注")));
            Assert(log.Active==null,"stop from timeline");
        });
        UpdateLayout();
        var taskTimer=Parts<Button>(surface).First(b=>Equals(b.ToolTip,"事项专注时间"));
        VisitDialog(()=>Tap(taskTimer),dialog=>{
            Assert(dialog.Title=="专注时间"&&Parts<TextBlock>(dialog).Any(t=>t.Text==task.Title),"task button opens its focus settings");
        });
        Assert(log.Active==null&&countdownWindow==null,"cancelling settings creates no session");
        VisitDialog(()=>Tap(taskTimer),dialog=>{
            Picture(dialog,"task-countdown-settings.png");
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,"开始专注")));
        });
        Assert(!IsVisible&&countdownWindow.IsVisible&&log.IsRunning(task),"confirm starts a countdown linked to the task");
        var popup=countdownWindow;
        Picture(popup,"task-countdown.png");
        Tap(Parts<Button>(popup).Single(b=>Equals(b.ToolTip,"暂停")));
        Assert(log.Active==null,"pause closes the current active segment");
        Tap(Parts<Button>(popup).Single(b=>Equals(b.ToolTip,"继续")));
        Assert(log.IsRunning(task),"resume starts a new active segment");
        popup.Close();
        Assert(IsVisible&&log.Active==null,"closing countdown restores list and stops the work timer");
        UpdateLayout();
        log.Start(task,null,DateTime.UtcNow.AddSeconds(-4).Ticks);
        Tap(Parts<Button>(surface).First(b=>Equals(b.ToolTip,"标记完成")));
        Assert(task.Done&&log.Active==null,"marking a timed task complete ends its timer");
        log.Start(child,task,DateTime.UtcNow.AddMinutes(-1).Ticks);
        int count=log.History.Count;
        StopTimingFor(task);
        state.Items.Remove(task);
        Assert(log.Active==null&&log.History.Count==count+1&&log.History.Last().Title==child.Title,
            "removing a parent closes child timer and keeps the history");
        var began=DateTime.UtcNow.AddMinutes(-2);
        var deadline=began.AddMinutes(1);
        log.Start(task,null,began.Ticks,deadline.Ticks);
        log.Stop(DateTime.UtcNow.Ticks);
        Assert(log.History.Last().EndedUtc==deadline.Ticks,"stopping a countdown after deadline caps logged time");
        var sample=new WorkLog();
        var morning=day.AddHours(10).ToUniversalTime();
        var afternoon=day.AddHours(14).ToUniversalTime();
        sample.Start(child,task,morning.Ticks);
        sample.Stop(morning.AddMinutes(25).Ticks);
        var review=new Item{Title="写报告初稿"};
        sample.Start(review,null,afternoon.Ticks);
        sample.Stop(afternoon.AddMinutes(75).Ticks);
        state.Timing=sample;
        Draw();UpdateLayout();
        VisitDialog(ShowWorkTimeline,dialog=>{
            dialog.UpdateLayout();
            Assert(Parts<TextBlock>(dialog).Any(t=>t.Text=="上午")&&Parts<TextBlock>(dialog).Any(t=>t.Text=="下午"),
                "the timeline shows morning and afternoon headings");
            var bars=Parts<Grid>(dialog).Where(g=>g.Tag is WorkSlice).ToArray();
            Assert(bars.Length==2&&bars[0].ActualWidth>0&&bars[1].ActualWidth>0&&
                Math.Abs(bars[0].ColumnDefinitions[0].ActualWidth*3-bars[1].ColumnDefinitions[0].ActualWidth)<3,
                "a 75-minute segment uses three times the bar length of a 25-minute segment across periods");
            Assert(Parts<TextBlock>(dialog).Any(t=>t.Text=="01:40:00"),"the daily chart includes both periods");
            Picture(dialog,"timeline-am-pm.png");
        });
        Close();
    }
    static void Picture(FrameworkElement view,string file){
        view.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth*1.5),(int)Math.Ceiling(view.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
        bmp.Render(view);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var output=File.Create(file))encoder.Save(output);
    }
    void VisitDialog(Action show,Action<Window> check){
        Exception failure=null;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
            var dialog=OwnedWindows[0];
            try{check(dialog);}catch(Exception ex){failure=ex;}
            finally{if(dialog.IsVisible)dialog.Close();}
        }));
        show();if(failure!=null)throw failure;
    }
    void EntryTests(){
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        File.WriteAllText("test.log","");
        state.Theme=7;state.Fixed=false;
        var item=new Item{Title="整理资料",Time="18:30",Due=Day(1),Fold=true};
        state.Items.Add(item);Draw();Show();UpdateLayout();
        VisitDialog(()=>Edit(null,item),dialog=>{
            var fields=Parts<TextBox>(dialog).ToList();
            Assert(Parts<Button>(dialog).Count(b=>(""+b.ToolTip)=="截图识别文字")==1,"subtask screenshot");
            fields[0].Text=" 整理文献 \r\n\r\n初稿\n校对 ";
            dialog.UpdateLayout();Picture(dialog,"batch.png");
            Assert(Parts<TextBlock>(dialog).Any(v=>v.Text=="3 项"),"live count ignores blanks");
            Tap(Parts<Button>(dialog).First(b=>(""+b.Content).Trim()=="保存"));
        });
        Assert(item.Subs.Select(t=>t.Title).SequenceEqual(new[]{"整理文献","初稿","校对"})&&!item.Fold,"batch create and expand");
        Assert(item.Subs.All(t=>t.Due==item.Due&&t.Time=="18:30")&&item.Subs[0].Files!=item.Subs[1].Files,"deadlines and independent lists");
        VisitDialog(()=>Edit(item.Subs[0],item),dialog=>{
            Parts<TextBox>(dialog).First().Text="一项\r\n续行";
            Tap(Parts<Button>(dialog).First(b=>(""+b.Content).Trim()=="保存"));
        });
        Assert(item.Subs.Count==3&&item.Subs[0].Title.Contains("续行"),"editing one remains one");
        var healthButton=Parts<Button>(surface).Single(b=>Equals(b.ToolTip,"健康提醒"));
        VisitDialog(()=>Tap(healthButton),dialog=>{
            Assert(dialog.Title=="健康提醒"&&Parts<TextBlock>(dialog).Any(t=>t.Text=="起身活动")&&
                Parts<TextBlock>(dialog).Any(t=>t.Text=="喝水"),"rail opens both reminder settings");
            Picture(dialog,"rail-health.png");
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,"预览提醒")));
            Assert(previewNotice&&notice.IsVisible,"rail settings preview");
            var toggle=Parts<Button>(dialog).First(b=>(""+b.ToolTip).Contains("全部健康提醒"));
            var preview=Parts<Button>(dialog).First(b=>(""+b.Content)=="预览提醒");
            Tap(toggle);
            Assert(!state.HealthEnabled&&state.WaterMinutes==90&&state.WalkMinutes==30,"master off preserves intervals");
            Tap(preview);
            Assert(previewNotice&&notice.IsVisible&&!notice.IsActive&&notice.Topmost,"preview shows nonactivating popup while off");
            Picture(notice,"notice.png");
            Tap(Parts<Button>(notice).First(b=>(""+b.Content)=="5 分钟后"));
            Assert(notice==null&&!state.HealthEnabled,"preview snooze dismissed");
            Tap(toggle);Tap(preview);
            Assert(state.HealthEnabled&&notice.IsVisible,"enabled and previewed");
            Tap(toggle);Assert(notice==null&&!state.HealthEnabled,"disable closes notice");
            Tap(preview);
        });
        Assert(notice==null,"closing the shortcut dismisses its preview");
        var settingsButton=Parts<Button>(surface).Single(b=>Equals(b.ToolTip,"设置"));
        VisitDialog(()=>Tap(settingsButton),dialog=>{
            var sections=Parts<TextBlock>(dialog).Select(t=>t.Text).ToList();
            Assert(!sections.Intersect(new[]{"面板宽度","健康提醒","界面主题","停靠"}).Any(),
                "settings omit sections available in the rail");
            Assert(new[]{"字号","本地文字识别","本地数据"}.All(sections.Contains),"settings retain font size, OCR, and local data");
            var labels=Parts<Button>(dialog).Select(b=>b.Content as string).ToList();
            Assert(labels.Contains("更改目录")&&Parts<TextBox>(dialog).Any(t=>t.IsReadOnly&&t.Text==Store.Dir),
                "settings display the data path and the change action");
            Picture(dialog,"settings.png");
        });
        Directory.CreateDirectory(Store.Dir);Store.Save(state,Store.Data);
        Assert(!Store.Load(Store.Data).HealthEnabled,"switch persists");
        Assert(Region(new Point(300,100),new Point(-20,0)).Width==320,"reverse region across monitors");
        Tap(Parts<Button>(surface).Single(b=>Equals(b.ToolTip,"切换主题")));
        var picker=PresentationSource.CurrentSources.Cast<PresentationSource>()
            .Where(s=>s.RootVisual!=null).SelectMany(s=>Parts<ContextMenu>(s.RootVisual)).Single(m=>m.IsOpen);
        var options=picker.Items.Cast<MenuItem>().ToList();
        Picture(picker,"theme-menu.png");
        Assert(options.Count==7&&options.All(o=>o.ToolTip is ToolTip&&Parts<UniformGrid>(o).Any(g=>g.Children.Count>=4))
            &&options.Single(o=>o.IsChecked)==options[Array.IndexOf(themeOrder,state.Theme)],"rail swatches and current selection");
        picker.IsOpen=false;
        options[Array.IndexOf(themeOrder,4)].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UpdateLayout();
        Assert(state.Theme==4,"rail applies the selected palette");
        Assert(!Parts<TextBox>(surface).Any(),"main screen has no composer");
        Picture(surface,"main.png");
        var create=Parts<Button>(surface).Single(b=>(""+b.Content)=="＋ 新建待办");
        VisitDialog(()=>Tap(create),dialog=>{
        Assert(dialog.Title=="新建待办"&&Parts<Button>(dialog).Count(b=>(""+b.ToolTip)=="截图识别文字")==2&&
            !Parts<Button>(dialog).Any(b=>(""+b.ToolTip)=="打开图片"||(""+b.ToolTip)=="粘贴文字或截图"),"screenshot buttons only");
        var due=Parts<Button>(dialog).Single(b=>Equals(b.Content,"选择日期"));
        Tap(due);
        var calendar=PresentationSource.CurrentSources.Cast<PresentationSource>()
            .Where(source=>source.RootVisual!=null).SelectMany(source=>Parts<Calendar>(source.RootVisual)).Single();
        Assert(calendar.DisplayDate.Date==DateTime.Today&&calendar.SelectedDate==null,
            "empty deadline opens on today without preselecting it");
        calendar.SelectedDate=DateTime.Today;
        Assert(Equals(due.Content,Day(0)),"selecting today immediately fills the deadline");
        Assert(Parts<TextBlock>(dialog).Where(t=>t.Text=="批量添加子事项"||t.Text=="地点")
            .Select(t=>t.Text).SequenceEqual(new[]{"批量添加子事项","地点"}),"batch section before location");
        Picture(dialog,"new.png");
        var quick=Parts<TextBox>(dialog).First();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>dialog.OwnedWindows[0].DialogResult=false));
        state.Ocr=true;
        Tap(Parts<Button>(dialog).First(b=>(""+b.ToolTip)=="截图识别文字"));
        Assert(dialog.IsVisible&&dialog.Opacity==1&&!quick.IsReadOnly,"cancel restores editor");
        quick.Text="已有草稿";
        using(var image=new System.Drawing.Bitmap(600,135,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
            using(var g=System.Drawing.Graphics.FromImage(image))
            using(var font=new System.Drawing.Font("Microsoft YaHei",30,System.Drawing.GraphicsUnit.Pixel)){
                g.Clear(System.Drawing.Color.White);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString("明天提交报告 2026",font,System.Drawing.Brushes.Black,15,12);
                g.DrawString("会议时间 10:30",font,System.Drawing.Brushes.Black,15,65);
            }
            image.Save("sample.png",System.Drawing.Imaging.ImageFormat.Png);
            var job=RecognizeFile(quick,Path.GetFullPath("sample.png"));
            var frame=new DispatcherFrame();
            job.GetAwaiter().OnCompleted(()=>frame.Continue=false);
            if(!job.IsCompleted)Dispatcher.PushFrame(frame);
            job.GetAwaiter().GetResult();
        }
        File.AppendAllText("test.log",quick.Text+"\n");
        Assert(quick.Text.StartsWith("已有草稿")&&quick.Text.Contains("报告")&&state.Items.Count==1,"OCR appended to draft, no auto submit");
        Assert(quick.Text.Contains("10:30"),"OCR time spacing");
        var batch=Parts<TextBox>(dialog).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="批量添加子事项");
        var batchJob=RecognizeFile(batch,Path.GetFullPath("sample.png"));
        var batchFrame=new DispatcherFrame();
        batchJob.GetAwaiter().OnCompleted(()=>batchFrame.Continue=false);
        if(!batchJob.IsCompleted)Dispatcher.PushFrame(batchFrame);
        batchJob.GetAwaiter().GetResult();
        Assert(Item.Lines(batch.Text).Count()==2,"OCR text in subtask batch field");
        Tap(Parts<Button>(dialog).Single(b=>(""+b.Content).Trim()=="添加"));
        });
        Assert(state.Items.Count==2&&state.Items[0].Title.Contains("已有草稿"),"add from new task");
        Assert(state.Items[0].Due==Day(0),"today is saved as the deadline");
        Assert(state.Items[0].Subs.Count==2,"OCR lines become independent subtasks");
        SubtaskDateSyncTests();
        Close();
    }
    void SubtaskDateSyncTests(){
        var task=new Item{Title="计划",Start=Day(0),Due=Day(6),Time="18:00"};
        task.Subs.Add(new Item{Title="先读资料",Start=Day(0),Due=Day(1),Time="09:00",Done=true});
        task.Subs.Add(new Item{Title="整理笔记",Start=Day(4)});
        state.Items.Insert(0,task);
        Draw();

        Action<Window,string,int> selectDate=(dialog,current,day)=>{
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,current)));
            var calendar=PresentationSource.CurrentSources.Cast<PresentationSource>()
                .Where(source=>source.RootVisual!=null).SelectMany(source=>Parts<Calendar>(source.RootVisual)).Single();
            calendar.SelectedDate=DateTime.Today.AddDays(day);
        };
        Action<Window> save=dialog=>Tap(Parts<Button>(dialog).Single(b=>(""+b.Content).Trim()=="保存"));

        VisitDialog(()=>Edit(state.Items[0],null),dialog=>{
            Parts<TextBox>(dialog).First().Text="新计划";
            save(dialog);
        });
        Assert(state.Items[0].Subs[0].Due==Day(1)&&state.Items[0].Subs[1].Due=="",
            "title edits preserve custom subtask dates");
        VisitDialog(()=>Edit(state.Items[0],null),dialog=>selectDate(dialog,Day(0),2));
        Assert(state.Items[0].Start==Day(0)&&state.Items[0].Subs[0].Start==Day(0),
            "cancel discards parent and child date changes");
        VisitDialog(()=>Edit(state.Items[0],null),dialog=>{
            selectDate(dialog,Day(0),2);
            save(dialog);
        });
        var updated=state.Items[0];
        Assert(updated.Subs.All(sub=>sub.Start==Day(2))&&updated.Subs[0].Due==Day(2)&&updated.Subs[1].Due=="",
            "start edits align existing children and keep their date ranges valid");
        VisitDialog(()=>Edit(state.Items[0],null),dialog=>{
            selectDate(dialog,Day(6),7);
            Parts<TextBox>(dialog).Single(t=>t.MaxLength==5).Text="16:30";
            Parts<TextBox>(dialog).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="批量添加子事项")
                .Text="校对笔记\n提交笔记";
            save(dialog);
        });
        Store.Save(state,Store.Data);
        var saved=Store.Load(Store.Data).Items[0];
        Assert(saved.Subs.Count==4&&saved.Subs.All(sub=>sub.Start==Day(2)&&sub.Due==Day(7)&&sub.Time=="16:30")&&saved.Subs[0].Done,
            "existing and new children share the saved schedule and retain completion");
        VisitDialog(()=>Edit(state.Items[0],null),dialog=>{
            Parts<TextBox>(dialog).Single(t=>t.MaxLength==5).Text="17:15";
            save(dialog);
        });
        Assert(state.Items[0].Subs.All(sub=>sub.Time=="17:15"),"time-only edits sync to all children");
        VisitDialog(()=>Edit(state.Items[0],null),dialog=>{
            Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,Day(7))));
            var clear=PresentationSource.CurrentSources.Cast<PresentationSource>().Where(source=>source.RootVisual!=null)
                .SelectMany(source=>Parts<Button>(source.RootVisual)).Single(b=>Equals(b.Content,"清空"));
            Tap(clear);
            save(dialog);
        });
        Assert(state.Items[0].Subs.All(sub=>sub.Due==""&&sub.Time==""),"clearing the parent deadline clears child deadlines");
    }
    void ProfileTests(){
        File.WriteAllText("test.log","");
        string root=Path.GetFullPath(Path.GetRandomFileName());
        string legacy=Path.Combine(root,"LycheeEdge"),target=Path.Combine(root,"YouduTodo");
        string oldData=Path.Combine(legacy,"tasks.json"),newData=Path.Combine(target,"tasks.json");
        string attachment=Guid.NewGuid().ToString("N")+"_资料.txt";
        string oldFiles=Directory.CreateDirectory(Path.Combine(legacy,"files")).FullName;
        File.WriteAllText(Path.Combine(oldFiles,attachment),"附件内容");
        var previous=new State{WalkMinutes=40};
        Store.Save(previous,oldData);
        File.Copy(oldData,oldData+".bak");
        previous.Items.Add(new Item{Title="旧版待办",Files={attachment}});
        Store.Save(previous,oldData);

        using(File.Open(oldData,FileMode.Open,FileAccess.Read,FileShare.None)){
            bool blocked=false;
            try{Store.PrepareDirectory(target);}catch(IOException){blocked=true;}
            Assert(blocked&&!Directory.Exists(target)&&Directory.GetDirectories(root).Length==1,
                "a failed migration leaves no partial profile and can be retried");
        }
        Store.PrepareDirectory(target);
        var migrated=Store.Load(newData);
        Assert(migrated.Items.Single().Title=="旧版待办"&&migrated.WalkMinutes==40&&
            File.ReadAllBytes(newData).SequenceEqual(File.ReadAllBytes(oldData)),"copies existing tasks and settings");
        Assert(!File.Exists(newData+".bak")&&File.Exists(oldData+".bak")&&
            File.ReadAllText(Path.Combine(target,"files",migrated.Items.Single().Files.Single()))=="附件内容",
            "copies attachments without migrating the old backup");
        migrated.Items[0].Title="新版待办";
        Store.Save(migrated,newData);
        Store.PrepareDirectory(target);
        Assert(Store.Load(newData).Items.Single().Title=="新版待办"&&Store.Load(oldData).Items.Single().Title=="旧版待办"&&
            !File.Exists(newData+".bak"),"saving twice keeps the current data without creating a backup");
        string fresh=Path.Combine(root,"new-user","YouduTodo");
        Store.PrepareDirectory(fresh);
        Assert(Directory.Exists(fresh)&&!File.Exists(Path.Combine(fresh,"tasks.json")),"a new user starts with an empty data directory");

        Store.InitializeDirectory();
        string initial=Store.Dir;
        Directory.CreateDirectory(Store.Folder);
        string initialAttachment=Path.Combine(Store.Folder,attachment);
        File.WriteAllText(initialAttachment,"附件内容");
        Store.Save(previous,Store.Data);
        File.Copy(Store.Data,Store.Data+".bak");
        Store.Save(migrated,Store.Data);
        string custom=Directory.CreateDirectory(Path.Combine(root,"自定义")).FullName;
        File.WriteAllText(Path.Combine(custom,"其他文件.txt"),"保留");
        using(File.Open(initialAttachment,FileMode.Open,FileAccess.Read,FileShare.None)){
            bool blocked=false;
            try{Store.ChangeDirectory(custom,migrated);}catch(IOException){blocked=true;}
            Assert(blocked&&Store.Dir==initial&&Directory.GetFileSystemEntries(custom).Length==1,
                "a failed directory switch keeps the active data and can be retried");
        }
        Store.ChangeDirectory(custom,migrated);
        Store.InitializeDirectory();
        Assert(Store.Dir==custom&&Store.Load(Store.Data).Items.Single().Title=="新版待办"&&
            !File.Exists(Store.Data+".bak")&&
            File.ReadAllText(Path.Combine(Store.Folder,attachment))=="附件内容"&&
            File.ReadAllText(Path.Combine(custom,"其他文件.txt"))=="保留","switches and remembers the custom directory");
        bool refused=false;
        try{Store.ChangeDirectory(initial,migrated);}catch(IOException){refused=true;}
        Assert(refused&&Store.Dir==custom&&File.Exists(initialAttachment),"a switch does not overwrite another data folder");
        string other=Directory.CreateDirectory(Path.Combine(root,"下一处")).FullName;
        Store.ChangeDirectory(other,migrated);
        Store.InitializeDirectory();
        Assert(Store.Dir==other&&File.Exists(Path.Combine(custom,"tasks.json")),"a later switch updates the persisted path");
    }
    void TestHealth(){
        File.WriteAllText("test.log","");
        var c=new BreakClock();
        for(int t=0;t<=5400;t+=60){
            var due=c.Poll(t,30,90,false,false);
            var expected=t==5400?BreakKind.Both:(t==1800||t==3600)?BreakKind.Walk:BreakKind.None;
            if(due!=expected)throw new Exception("unexpected break at "+t);
        }
        Assert(true,"30 minute walk, merged 90 minute notification");
        c.Snooze(BreakKind.Both,5400);
        for(int i=1;i<=4;i++)if(c.Poll(5400+i*60,30,90,false,false)!=BreakKind.None)throw new Exception("early snooze");
        Assert(c.Poll(5700,30,90,false,false)==BreakKind.Both,"5 minute snooze");
        Assert(c.Poll(12000,30,90,false,false)==BreakKind.None,"no catch-up after sleep");
        for(int i=1;i<=35;i++)if(c.Poll(12000+i*60,30,90,i>=26&&i<=31,false)!=BreakKind.None)throw new Exception("idle");
        Assert(true,"idle resets walk");
        c=new BreakClock();
        for(int t=0;t<=3600;t+=60)if(c.Poll(t,0,60,false,true)!=BreakKind.None)throw new Exception("busy");
        Assert(c.Poll(3601,0,60,false,false)==BreakKind.Water,"defer while editing, walk disabled");
        Assert(c.Poll(3660,0,0,false,false)==BreakKind.None,"both disabled");
        Directory.CreateDirectory(Store.Dir);
        File.WriteAllText(Store.Data,"{\"Items\":[],\"Version\":1}");
        var saved=Store.Load(Store.Data);
        Assert(saved.WalkMinutes==30&&saved.WaterMinutes==90,"existing user defaults");
        saved.WalkMinutes=0;saved.WaterMinutes=120;Store.Save(saved,Store.Data);
        saved=Store.Load(Store.Data);
        Assert(saved.WalkMinutes==0&&saved.WaterMinutes==120,"preferences saved");
        Palette();
        var view=Col(HealthSettings(),MarginOf(HealthCard(BreakKind.Both,()=>{},()=>{}),0,14));
        var frame=Box(view,bg,14,10);
        frame.Measure(new Size(378,600));
        frame.Arrange(new Rect(0,0,378,frame.DesiredSize.Height));frame.UpdateLayout();
        var bmp=new RenderTargetBitmap(756,(int)Math.Ceiling(frame.ActualHeight*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(frame);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create("health.png"))png.Save(stream);
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        ShowHealth(BreakKind.Both);
        notice.UpdateLayout();
        Assert(notice.IsVisible&&!notice.IsActive&&notice.ActualHeight>80,"non-activating window");
        hideAt=-1;HealthTick();
        Assert(notice==null,"timeout dismisses window");
    }
    async Task WaitForArea(Func<System.Drawing.Rectangle,bool> match,string operation){
        for(int i=0;i<25;i++){
            await Task.Delay(100);
            var area=WorkArea();
            if(i==0||match(area)||i==24)File.AppendAllText("smoke.log",operation+" "+area+" registered="+registered+" x="+Left+" elapsed="+(i+1)*100+"\n");
            if(match(area)){Assert(true,operation);return;}
        }
        throw new Exception(operation);
    }
    async void Smoke(){
        timer.Stop();
        try{
            File.WriteAllText("smoke.log","start\n");
            await Task.Delay(450);
            var area=WorkArea();
            File.AppendAllText("smoke.log","pinned "+area+" on "+System.Windows.Forms.Screen.PrimaryScreen.Bounds+" width="+ActualWidth+" x="+Left+"\n");
            Assert(registered,"desktop registered");
            state.Items.Insert(0,new Item{Title="临时测试"});Refresh();
            await Task.Delay(100);
            foreach(Action open in new Action[]{()=>Edit(state.Items[0],null),Settings,()=>Edit(null,state.Items[0])}){
                var entered=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                    var child=OwnedWindows[0];
                    child.UpdateLayout();
                    var bmp=new RenderTargetBitmap((int)child.ActualWidth,(int)child.ActualHeight,96,96,PixelFormats.Pbgra32);
                    bmp.Render(child);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using(var stream=File.Create(child.Title+".png"))png.Save(stream);
                    child.Close();
                }));
                open();await entered;
            }
            ToggleDock();
            await Task.Delay(350);
            var full=WorkArea();
            File.AppendAllText("smoke.log","released "+full+"\n");
            Assert(area.Width<full.Width,"reserved desktop space");
            Slide(true);
            for(int i=0;i<15&&sliding;i++)await Task.Delay(100);
            var slideX=((TranslateTransform)surface.RenderTransform).X;
            File.AppendAllText("smoke.log","collapsed x="+slideX+" width="+Width+" hidden="+hidden+" sliding="+sliding+"\n");
            Assert(hidden&&!sliding&&Math.Abs(slideX-(Width-4))<.01,"4px edge");
            Slide(false);
            for(int i=0;i<15&&sliding;i++)await Task.Delay(100);
            Assert(!hidden&&!sliding&&Math.Abs(((TranslateTransform)surface.RenderTransform).X)<.01,"revealed");
            state.Width=430;state.PanelHeight=570;Place();await Task.Delay(100);
            Assert(Math.Abs(Width-430)<2&&Math.Abs(Height-570)<2,"panel width and height applied");
            var screen=System.Windows.Forms.Screen.PrimaryScreen;
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.M11;
            var center=new System.Drawing.Point(full.Left+full.Width/2,full.Top+full.Height/2);
            Left=center.X*scale-Width/2;
            Top=center.Y*scale-Height/2;
            FinishPanelMove(center);
            double droppedY=Top;
            Slide(true);
            Assert(state.Floating&&!hidden&&!registered&&state.MonitorName==screen.DeviceName,"floating position and no edge hide");
            FinishPanelMove(new System.Drawing.Point(full.Left+2,center.Y));
            Assert(Edge==DockEdge.Left&&!state.Fixed&&!registered&&Math.Abs(Left-full.Left*scale)<2&&
                Math.Abs(Top-droppedY)<2,"left edge preserves vertical position");
            FinishPanelMove(new System.Drawing.Point(full.Right-2,center.Y));
            Assert(Edge==DockEdge.Right&&!state.Fixed&&!registered&&Math.Abs(Left+Width-full.Right*scale)<2&&
                Math.Abs(Top-droppedY)<2,"right edge preserves vertical position");
            Left=center.X*scale-Width/2;
            double droppedX=Left;
            FinishPanelMove(new System.Drawing.Point(center.X,full.Top+1));
            Assert(Edge==DockEdge.Top&&!state.Fixed&&!registered&&Math.Abs(Top-full.Top*scale)<2&&
                Math.Abs(Left-droppedX)<2,"top edge preserves horizontal position");
            Slide(true);
            for(int i=0;i<15&&sliding;i++)await Task.Delay(100);
            var topTranslation=(TranslateTransform)surface.RenderTransform;
            Assert(hidden&&topTranslation.X==0&&Math.Abs(topTranslation.Y-(4-Height))<.01&&
                edgeTab.Height==4&&resizeLayer.Visibility==Visibility.Collapsed,"top hides vertically");
            Assert(InPanel(new Point(Width/2,2),new Size(Width,Height),Edge,true)&&
                !InPanel(new Point(Width/2,Height/2),new Size(Width,Height),Edge,true),"top hover strip only");
            Slide(false);
            for(int i=0;i<15&&sliding;i++)await Task.Delay(100);
            Assert(!hidden&&!sliding&&((TranslateTransform)surface.RenderTransform).Y==0,"top reveals vertically");
            state.TopDock=false;state.PanelHeight=0;state.Width=396;Place();
            Flip();ToggleDock();
            await WaitForArea(a=>a.Left>full.Left,"left dock");
            for(int pass=0;pass<2;pass++){
                Flip();await WaitForArea(a=>a.Left==full.Left&&a.Right<full.Right,"right dock");
                Flip();await WaitForArea(a=>a.Left>full.Left&&a.Right==full.Right,"left dock");
            }
            HideToTray();await WaitForArea(a=>a==full,"tray frees space");
            Restore();await Task.Delay(300);
            Assert(registered&&IsVisible,"restored from tray");
            var location=PointToScreen(new Point(0,0));
            File.AppendAllText("smoke.log","window="+location+" reserved="+reserved+" area="+WorkArea()+"\n");
            Assert(Math.Abs(location.X-full.Left)<2&&reserved.Right==WorkArea().Left,"window aligned");
            Close();await WaitForArea(a=>a==full,"restored desktop");
            File.AppendAllText("smoke.log","PASS\n");Application.Current.Shutdown(0);
        }catch(Exception e){File.AppendAllText("smoke.log",e.ToString());Unregister();Application.Current.Shutdown(1);}
    }
    void Assert(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText("test.log","PASS "+name+"\n");}
    string Day(int offset){return Item.Day(DateTime.Today.AddDays(offset));}
    void CountdownTests(){
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        File.WriteAllText("test.log","");
        Assert(CountdownText(TimeSpan.FromMinutes(60))=="60:00"&&CountdownText(TimeSpan.FromSeconds(.1))=="00:01"&&
            CountdownText(TimeSpan.FromSeconds(-1))=="00:00","remaining-time formatting");
        state.Theme=7;Draw();Show();UpdateLayout();
        var button=Parts<Button>(surface).Single(b=>Equals(b.ToolTip,"专注时间"));
        VisitDialog(()=>Tap(button),dialog=>{
            Assert(dialog.Title=="专注时间","focus settings opened from list");
            var input=Parts<TextBox>(dialog).Single();
            foreach(var minutes in new[]{"25","45","60"}){
                Tap(Parts<Button>(dialog).Single(b=>Equals(b.Content,minutes+" 分钟")));
                Assert(input.Text==minutes,"preset "+minutes);
            }
            var start=Parts<Button>(dialog).Single(b=>Equals(b.Content,"开始专注"));
            input.Text="0";Assert(!start.IsEnabled,"invalid custom duration blocked");
            input.Text="2";Assert(start.IsEnabled,"custom duration enabled");
            Picture(dialog,"countdown-settings.png");
            Tap(start);
        });
        Assert(!IsVisible&&countdownWindow.IsVisible,"only mini countdown visible");
        Restore();Assert(!IsVisible&&countdownWindow.IsVisible,"tray opens active countdown");
        var popup=countdownWindow;
        Assert(Parts<TextBlock>(popup).Any(t=>t.Text=="02:00"),"custom two-minute countdown");
        Picture(popup,"countdown.png");
        var pause=Parts<Button>(popup).Single(b=>Equals(b.ToolTip,"暂停"));
        Tap(pause);Assert(Parts<TextBlock>(popup).Any(t=>t.Text=="已暂停"),"pause");
        Tap(pause);Assert(Equals(pause.ToolTip,"暂停"),"resume");
        popup.Close();Assert(IsVisible&&countdownWindow==null,"close restores panel");
        var shortDuration=TimeSpan.FromMilliseconds(1200);
        var recorded=new Item{Title="专注校对"};
        StartCountdown(shortDuration,recorded);
        popup=countdownWindow;
        var repeat=Parts<Button>(popup).Single(b=>Equals(b.Content,"再来一次"));
        var back=Parts<Button>(popup).Single(b=>Equals(b.Content,"返回清单"));
        for(int round=0;round<2;round++){
            var frame=new DispatcherFrame();
            var check=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1550)};
            check.Tick+=delegate{check.Stop();frame.Continue=false;};
            check.Start();Dispatcher.PushFrame(frame);
            Assert(!IsVisible&&repeat.IsVisible&&back.IsVisible&&
                Parts<TextBlock>(popup).Any(t=>t.Text=="00:00"),"countdown completion actions");
            Assert(state.Timing.Active==null&&state.Timing.History.Count==0,
                "finished countdown shorter than one minute leaves no entry");
            if(round==0){
                Picture(popup,"countdown-finished.png");
                Tap(repeat);
                Assert(countdownWindow==popup&&!IsVisible&&!repeat.IsVisible&&
                    Parts<TextBlock>(popup).Any(t=>t.Text==CountdownText(shortDuration)),"repeat uses the previous duration in the same window");
            }
        }
        Tap(back);Assert(IsVisible&&countdownWindow==null,"return button restores panel");
        Close();
    }
    void WeekTests(){
        File.WriteAllText("test.log","");
        var mon=new DateTime(2026,12,14);
        Assert(Enumerable.Range(0,7).All(d=>WeekStart(mon.AddDays(d),0)==mon),"Monday to Sunday stable");
        Assert(WeekStart(mon.AddDays(7),0)==mon.AddDays(7),"rollover next Monday");
        Assert(WeekStart(new DateTime(2027,1,3),0)==new DateTime(2026,12,28),"Sunday across year boundary");
        Assert(WeekStart(new DateTime(2028,2,29),0)==new DateTime(2028,2,28),"leap day");
        var start=WeekStart(DateTime.Today,0);
        state.Theme=4;state.SingleWeek=false;Palette();Height=918;
        foreach(int d in new[]{-1,0,6,7,13,14}){
            string day=Item.Day(start.AddDays(d));
            state.Items.Add(new Item{Title="边界 "+d,Start=day,Due=day});
        }
        foreach(int step in new[]{-1,1,0}){
            offset=step;
            var view=Chart();
            view.Measure(new Size(376,600));view.Arrange(new Rect(0,0,376,view.DesiredSize.Height));view.UpdateLayout();
            var cells=Parts<Border>(view).Where(b=>b.ToolTip is string&&b.Child is TextBlock).ToList();
            var first=start.AddDays(7*step);
            Assert(!Parts<Border>(view).Any(b=>b.Name=="TodayGuide")&&
                cells.All(b=>(b.Background==red)==Equals(b.ToolTip,DateTime.Today.ToLongDateString())),
                "only today's date cell is highlighted at week offset "+step);
            Assert(cells.Count==14&&(string)cells.First().ToolTip==first.ToLongDateString()&&
                (string)cells.Last().ToolTip==first.AddDays(13).ToLongDateString(),"14 days at week offset "+step);
            if(step==0)Assert(Parts<TextBlock>(view).Where(t=>t.Text.StartsWith("边界 ")).Select(t=>t.Text)
                .SequenceEqual(new[]{"边界 0","边界 6","边界 7","边界 13"}),"inclusive first Monday and last Sunday");
        }
        state.Items.Clear();
        state.Items.Add(new Item{Title="整理季度汇报",Start=Item.Day(start),Due=Item.Day(start.AddDays(4))});
        state.Items.Add(new Item{Title="核对会议资料",Start=Item.Day(start.AddDays(2)),Due=Item.Day(start.AddDays(7))});
        state.Items.Add(new Item{Title="提交项目总结",Start=Item.Day(start.AddDays(7)),Due=Item.Day(start.AddDays(13))});
        var chart=Chart();
        chart.Measure(new Size(376,600));chart.Arrange(new Rect(0,0,376,chart.DesiredSize.Height));
        Picture(chart,"weeks.png");
        state.Items[0].Subs.Add(new Item{Title="甘特子事项",Start=Item.Day(start),Due=Item.Day(start.AddDays(2))});
        chart=Chart();
        chart.Measure(new Size(376,600));chart.Arrange(new Rect(0,0,376,chart.DesiredSize.Height));
        Assert(Parts<TextBlock>(chart).Any(x=>x.Text=="甘特子事项"),"subtask visible by default");
        var hideButton=Parts<Button>(chart).Single(b=>Equals(b.ToolTip,"切换周期视图中的子事项"));
        Assert(Equals(hideButton.Content,"隐藏子事项")&&hideButton.BorderBrush==red&&hideButton.Background==tint,
            "visible state offers a highlighted hide action");
        Tap(hideButton);
        chart=Chart();
        chart.Measure(new Size(376,600));chart.Arrange(new Rect(0,0,376,chart.DesiredSize.Height));
        Assert(!Parts<TextBlock>(chart).Any(x=>x.Text=="甘特子事项")&&state.Items[0].Subs.Count==1,"hide subtask in chart only");
        var showButton=Parts<Button>(chart).Single(b=>Equals(b.ToolTip,"切换周期视图中的子事项"));
        Assert(Equals(showButton.Content,"显示子事项")&&showButton.BorderBrush==muted&&showButton.Background==bg,
            "hidden state offers an outlined show action");
        Picture(chart,"weeks-no-subtasks.png");
        Tap(showButton);
        Assert(!state.HideChartSubtasks,"outlined button can restore subtasks");
        Tap(hideButton);
        Tap(Parts<Button>(chart).Single(b=>(""+b.Content)=="1 周"));
        Assert(state.SingleWeek&&!state.Month,"one week button");
        var single=Chart();
        single.Measure(new Size(376,600));single.Arrange(new Rect(0,0,376,single.DesiredSize.Height));
        Picture(single,"single.png");
        var dates=Parts<Border>(single).Where(b=>b.ToolTip is string&&b.Child is TextBlock).ToList();
        Assert(dates.Count==7&&(string)dates.First().ToolTip==start.ToLongDateString()&&
            (string)dates.Last().ToolTip==start.AddDays(6).ToLongDateString(),"single week Monday to Sunday");
        Assert(!Parts<TextBlock>(single).Any(t=>t.Text=="提交项目总结"),"next week hidden in single view");
        Directory.CreateDirectory(Store.Dir);Store.Save(state,Store.Data);
        Assert(Store.Load(Store.Data).SingleWeek,"one week persisted");
        Tap(Parts<Button>(single).Single(b=>(""+b.Content)=="月"));
        Assert(state.Month&&!state.SingleWeek,"month button");
        var month=Chart();
        month.Measure(new Size(376,600));month.Arrange(new Rect(0,0,376,month.DesiredSize.Height));month.UpdateLayout();
        Picture(month,"month.png");
        Assert(Parts<Border>(month).Count(b=>b.ToolTip is string&&b.Child is TextBlock)==DateTime.DaysInMonth(DateTime.Today.Year,DateTime.Today.Month),"month unchanged");
        Tap(Parts<Button>(month).Single(b=>(""+b.Content)=="2 周"));
        Assert(!state.Month&&!state.SingleWeek,"two week button");
        foreach(int height in new[]{550,792,1080}){
            Height=height;state.Size=3;Width=420;state.ChartHeight=0;Draw();
            var size=new Size(Width,Height);
            surface.Measure(size);surface.Arrange(new Rect(size));surface.UpdateLayout();
            var grip=Parts<Thumb>(surface).Single(x=>x.ToolTip is string&&x.ToolTip.ToString().Contains("上下拖动"));
            double oldHeight=chartViewport.Height,oldList=list.ActualHeight;
            grip.RaiseEvent(new DragDeltaEventArgs(0,9999){RoutedEvent=Thumb.DragDeltaEvent});
            surface.Measure(size);surface.Arrange(new Rect(size));surface.UpdateLayout();
            Assert(chartViewport.Height>oldHeight&&list.ActualHeight>=80&&list.ActualHeight<oldList,"expand chart "+height);
            grip.RaiseEvent(new DragDeltaEventArgs(0,-9999){RoutedEvent=Thumb.DragDeltaEvent});
            grip.RaiseEvent(new DragCompletedEventArgs(0,-9999,false){RoutedEvent=Thumb.DragCompletedEvent});
            surface.Measure(size);surface.Arrange(new Rect(size));surface.UpdateLayout();
            Assert(state.ChartHeight==60&&list.ActualHeight>oldList,"expand list "+height);
        }
        Store.Save(state,Store.Data);Assert(Store.Load(Store.Data).ChartHeight==60,"chart height saved");
        Assert(Store.Load(Store.Data).HideChartSubtasks,"subtask visibility saved");
        var area=new System.Drawing.Rectangle(1000,0,1280,800);
        var leftWindow=new System.Drawing.Rectangle(1016,70,396,700);
        var rightWindow=new System.Drawing.Rectangle(1868,70,396,700);
        var middleWindow=new System.Drawing.Rectangle(1430,40,396,700);
        Assert(SnapEdge(area,leftWindow,new System.Drawing.Point(1100,100),1)==DockEdge.Left,"left edge magnet");
        Assert(SnapEdge(area,rightWindow,new System.Drawing.Point(2000,100),1)==DockEdge.Right,"right edge magnet");
        Assert(SnapEdge(area,middleWindow,new System.Drawing.Point(1600,2),1)==DockEdge.Top,"top edge magnet");
        Assert(SnapEdge(area,middleWindow,new System.Drawing.Point(1600,96),1,new Vector(100,5))==DockEdge.None,
            "moving across the desktop does not snap to the nearby top edge");
        Assert(SnapEdge(area,middleWindow,new System.Drawing.Point(1600,96),1,new Vector(0,-45))==DockEdge.Top,
            "top snaps before touching the edge");
        var nearLeft=new System.Drawing.Rectangle(1064,0,396,700);
        var nearRight=new System.Drawing.Rectangle(1820,0,396,700);
        Assert(SnapEdge(area,nearLeft,new System.Drawing.Point(1180,48),1,new Vector(-300,0))==DockEdge.Left,
            "left snaps at a 64 DIP gap even with the window top aligned");
        Assert(SnapEdge(area,nearRight,new System.Drawing.Point(1910,48),1,new Vector(300,0))==DockEdge.Right,
            "right snaps at a 64 DIP gap even with the window top aligned");
        nearLeft.X=1100;
        Assert(SnapEdge(area,nearLeft,new System.Drawing.Point(1220,90),.625,new Vector(-200,0))==DockEdge.Left,
            "snap distance scales with monitor DPI");
        Assert(SnapEdge(area,nearLeft,new System.Drawing.Point(1220,90),1,new Vector(-200,0))==DockEdge.None,
            "release beyond snapping distance stays floating");
        var panelSize=new Size(396,550);
        Assert(PlacePanel(new Rect(1000,0,1280,800),panelSize,DockEdge.Right,125,new Point()).Top==125,
            "right panel can be vertically centered");
        Assert(PlacePanel(new Rect(1000,0,1280,800),panelSize,DockEdge.Top,442,new Point()).Left==1442,
            "top panel can be horizontally centered");
        Assert(PlacePanel(new Rect(1000,0,1280,800),panelSize,DockEdge.Left,500,new Point()).Top==250,
            "side panel stays inside the screen after resize");
        Assert(resizeLayer.Children.OfType<Thumb>().Count(t=>t.Cursor==System.Windows.Input.Cursors.SizeWE)==2&&
            resizeLayer.Children.OfType<Thumb>().Count(t=>t.Cursor==System.Windows.Input.Cursors.SizeNS)==1,
            "left right and bottom resize handles");
        state.TopDock=true;state.DockOffset=442;Store.Save(state,Store.Data);
        var placement=Store.Load(Store.Data);
        Assert(placement.TopDock&&placement.DockOffset==442,"edge and offset persisted");
        state.Items.Clear();state.SingleWeek=false;state.Month=false;offset=-1;
        state.Theme=7;Palette();
        state.Items.Add(new Item{Title="跨过今天",Start=Day(-3),Due=Day(2)});
        state.Items.Add(new Item{Title="日期已过",Start=Day(-5),Due=Day(-2)});
        state.Items.Add(new Item{Title="今天开始",Start=Day(0),Due=Day(2)});
        var elapsed=Chart();
        elapsed.Measure(new Size(400,600));elapsed.Arrange(new Rect(0,0,400,elapsed.DesiredSize.Height));
        elapsed.UpdateLayout();
        var pastBars=Parts<Border>(elapsed).Where(x=>x.Name=="ElapsedSegment").ToList();
        Assert(pastBars.Count==2&&pastBars.All(x=>x.ActualWidth>10&&x.Opacity>0&&x.Opacity<1&&
            x.BorderThickness==new Thickness(0)),"only elapsed items have translucent fills");
        var mixed=pastBars.Single(r=>r.ToolTip.ToString().StartsWith("跨过今天"));
        var row=(Grid)mixed.Parent;
        var ongoing=row.Children.OfType<Border>().Single(x=>x!=mixed);
        Assert(Math.Abs(mixed.Margin.Left+mixed.Width-ongoing.Margin.Left)<.01,"solid span starts where past span ends");
        Assert(mixed.CornerRadius.TopRight==0&&mixed.CornerRadius.BottomRight==0&&
            ongoing.CornerRadius.TopLeft==0&&ongoing.CornerRadius.BottomLeft==0,"square edges at transition");
        var title=row.Children.OfType<TextBlock>().Single(t=>t.Text=="跨过今天");
        Assert(title.Margin.Left>=ongoing.Margin.Left&&title.Background==null,"mixed task name stays inside its solid span");
        var currentTitle=Parts<TextBlock>(elapsed).Single(t=>t.Text=="今天开始");
        var currentBar=((Grid)currentTitle.Parent).Children.OfType<Border>().Single();
        Assert(currentTitle.Margin.Left>=currentBar.Margin.Left&&
            currentTitle.Margin.Left+currentTitle.Width<=currentBar.Margin.Left+currentBar.Width,"current task is inside its bar");
        Assert(((Grid)currentTitle.Parent).Children.OfType<TextBlock>().Count()==1&&
            Math.Abs(currentTitle.Width+2*(currentTitle.Margin.Left-currentBar.Margin.Left)-currentBar.Width)<.01,
            "the chart bar uses all available label space for the title without a date");
        Assert(currentBar.ToolTip.ToString().Contains(Day(2)),"the chart tooltip still shows the due date");
        Picture(elapsed,"elapsed.png");
        state.Theme=4;Palette();
        var light=Chart();
        light.Measure(new Size(400,600));light.Arrange(new Rect(0,0,400,light.DesiredSize.Height));
        Picture(light,"elapsed-light.png");
        state.Theme=7;state.SingleWeek=true;offset=0;Palette();
        state.Items.Add(new Item{Title="今日事项",Start=Day(0),Due=Day(0)});
        var narrow=Chart();
        narrow.Measure(new Size(350,600));narrow.Arrange(new Rect(0,0,350,narrow.DesiredSize.Height));
        narrow.UpdateLayout();
        var todayTitle=Parts<TextBlock>(narrow).Single(t=>t.Text=="今日事项");
        var todayBar=((Grid)todayTitle.Parent).Children.OfType<Border>().Single();
        Assert(todayTitle.Margin.Left>=todayBar.Margin.Left&&todayTitle.Margin.Left+todayTitle.Width<=todayBar.Margin.Left+todayBar.Width&&
            todayTitle.FontSize==f-2&&todayTitle.TextTrimming==TextTrimming.CharacterEllipsis,"narrow task title trims inside the bar at regular text size");
        Picture(narrow,"narrow-title.png");
    }
    void Test(){
        File.WriteAllText("test.log","");
        Assert(RenderOptions.ProcessRenderMode==System.Windows.Interop.RenderMode.SoftwareOnly,"low memory rendering mode");
        var morning=DateTime.Today.AddHours(9);
        var later=morning.AddMinutes(1).AddSeconds(1);
        var scheduled=new Item{Title="定时测试",Due=Day(0),Time="09:01"};
        state.Items.Add(scheduled);
        Assert(!NeedsClockRefresh(morning.AddMinutes(-1),morning),"idle minute keeps the current view");
        Assert(NeedsClockRefresh(morning,later)&&NeedsClockRefresh(later,morning),"due time and clock rollback");
        scheduled.Subs.Add(scheduled.NewSub("子项"));scheduled.Time="";
        Assert(NeedsClockRefresh(morning,later),"timed child becomes overdue");
        scheduled.Subs[0].Done=true;
        Assert(!NeedsClockRefresh(morning,later),"completed child needs no refresh");
        state.Items.Remove(scheduled);
        Assert(NeedsClockRefresh(morning,morning.AddDays(1)),"next day always updates calendar and repeats");
        var monthly=new Item{Title="月度总结",Due="2027-01-31",Repeat=2,Anchor=31,Lead=3};
        monthly.Time="23:59";
        var child=monthly.NewSub();
        Assert(child.Due==monthly.Due&&child.Time=="23:59"&&child.Repeat==0,"single child inherits deadline only");
        child.Due="2027-01-30";child.Time="";
        Assert(monthly.Due=="2027-01-31"&&monthly.Time=="23:59","independent child deadline");
        monthly.Subs.Add(monthly.NewSub("初稿"));
        monthly.Subs.Add(monthly.NewSub("提交"));
        Assert(monthly.Subs.All(x=>x.End()==monthly.End()),"batch children inherit deadline");
        Assert(new Item{Due=Day(1)}.NewSub().Time==""&&new Item{Due=Day(1)}.NewSub().Due==Day(1),"date only");
        Assert(new Item().NewSub().End()==DateTime.MaxValue,"undated child");
        var feb=monthly.Next();
        Assert(feb.Subs.All(x=>x.End()==feb.End()),"recurring child deadline");
        Assert(feb.Due=="2027-02-28"&&feb.Start=="2027-02-25"&&feb.Next().Due=="2027-03-31","month end and lead");
        var leap=new Item{Due="2028-02-29",Repeat=3,Anchor=29};
        Assert(leap.Next().Next().Next().Next().Due=="2032-02-29","leap year");
        var weekly=new Item{Due="2026-12-14",Repeat=1,Weekdays=10};
        Assert(weekly.Next().Due=="2026-12-16"&&weekly.Next().Next().Due=="2026-12-21","multiple weekdays");
        Assert(new Item().End()==DateTime.MaxValue&&ValidateTime("2027-01-01","23:59")&&!ValidateTime("","23:59")&&!ValidateTime("x","25:10"),"minute and no deadline");
        var s=new State();s.Items.Add(new Item{Title="A",Repeat=1,Due=Day(0),Done=true,Subs={new Item{Title="B",Done=true}}});s.Advance();s.Advance();
        Assert(s.Items.Count==2&&!s.Items[0].Visible()&&!s.Items[0].Subs[0].Done&&s.Items[1].Done,"repeating group");
        Height=918;
        var pin=new Item{Title="整理季度工作汇报",Pin=true,Start=Day(-4),Due=Day(2),Time="18:00",Place="会议室",Subs={
            new Item{Title="整理成 PPT 初稿",Start=Day(-4),Due=Day(1),Done=true},
            new Item{Title="发给主管预审",Start=Day(-3),Due=Day(2),Time="18:00"}}};
        state.Items.Add(pin);
        state.Items.Add(new Item{Title="背单词 · 每日一练",Start=Day(-6),Due=Day(1),Category="学习"});
        state.Items.Add(new Item{Title="交房租",Start=Day(-2),Due=Day(4),Place="银行",Category="生活"});
        state.Items.Add(new Item{Title="收快递",Category="生活"});
        state.Items.Add(new Item{Title="复习错题本",Start=Day(-3),Due=Day(3),Category="学习"});
        state.Items.Add(new Item{Title="开题报告",Start=Day(-6),Due=Day(-1),Category="学习"});
        state.Items.Add(new Item{Title="整理书桌",Done=true});
        Store.Save(state,"roundtrip.json");var copy=Store.Load("roundtrip.json");
        Assert(copy.Items.Count==7&&copy.Items[0].Subs[1].Time=="18:00","JSON round trip");
        Directory.CreateDirectory(Store.Dir);
        var source=Path.Combine(Store.Dir,Guid.NewGuid().ToString("N")+".txt");
        File.WriteAllText(source,"本地附件");
        var key=Store.Attach(source);
        File.Delete(source);
        Assert(File.ReadAllText(Path.Combine(Store.Folder,key))=="本地附件","independent file copy");
        Store.Save(copy,Store.Data);
        copy.Items.Clear();
        Store.Save(copy,Store.Data);
        Assert(!File.Exists(Store.Data+".bak")&&Store.Load(Store.Data).Items.Count==0,"replace data without creating a backup");
        Assert(themeOrder.Length==7&&themes.Count(p=>p!=null)==7,"seven themes are available");
        for(int k=0;k<themes.Length;k++){
            copy.Theme=k;
            Store.Save(copy,Store.Data);
            int expectedTheme=k==1?0:k==2?State.Pine:k==5?7:k;
            Assert(Store.Load(Store.Data).Theme==expectedTheme,"theme ID "+k+" loads with the expected palette");
            if(themes[k]==null)continue;
            state.Theme=k;state.Size=k==3?3:1;state.Month=k==3;state.SingleWeek=k>=State.Pine;
            Width=k==3?420:396;Height=k==3?670:918;
            Draw();
            var view=surface;
            var size=new Size(Width,Height);
            view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
            if(k==State.Pine||k==State.Starry){
                Assert(chartViewport.TranslatePoint(new Point(0,chartViewport.ActualHeight),view).Y<=list.TranslatePoint(new Point(),view).Y,
                    "timeline appears above the planner list");
                Assert(Parts<Button>(view).Any(b=>Equals(b.ToolTip,"切换主题")),"theme picker is in the rail");
            }
            if(k==0||k==3||k==7||k==State.Pine||k==State.Starry){
                var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
                bmp.Render(view);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var stream=File.Create("preview"+k+".png"))png.Save(stream);
            }
            Assert(list.ActualHeight>45,"theme "+k+" list height "+list.ActualHeight);
        }
        state.Theme=State.Pine;state.Size=1;Width=350;Height=550;
        Draw();
        var smallSize=new Size(Width,Height);
        surface.Measure(smallSize);surface.Arrange(new Rect(smallSize));surface.UpdateLayout();
        Picture(surface,"planner-small.png");
        double expandedListHeight=list.ActualHeight;
        Tap(Parts<Button>(surface).Single(b=>Equals(b.ToolTip,"收起周期视图")));
        surface.Measure(smallSize);surface.Arrange(new Rect(smallSize));surface.UpdateLayout();
        Assert(chartViewport==null&&list.ActualHeight>expandedListHeight,"collapsing the timeline frees space for tasks");
        Tap(Parts<Button>(surface).First(b=>Equals(b.ToolTip,"展开周期视图")));
        Assert(state.Chart&&chartViewport!=null,"calendar shortcut restores the timeline");
        try{
            string path=Path.GetFullPath("preview0.png");
            string text=Task.Run(()=>Reader.Extract(path)).GetAwaiter().GetResult();
            File.AppendAllText("test.log","OCR: "+text.Substring(0,Math.Min(100,text.Length))+"\n");
        }catch(Exception e){File.AppendAllText("test.log","OCR ERROR "+e+"\n");}
    }
}
#endif
