using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class PanelWindow {
    Window Dialog(string title,StackPanel body,FrameworkElement bottom,double height,FrameworkElement top=null){
        var w=new Window{Title=title,Width=Math.Max(380,Width-8),Height=Math.Min(height,Height-12),Background=bg,
            FontFamily=FontFamily,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Owner=this,
            Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterOwner,UseLayoutRounding=true};
        var header=Bar(null,Txt(title,f+2,ink,true),Glyph("\uE8BB","关闭",w.Close));
        header.MouseLeftButtonDown+=delegate{w.DragMove();};
        var root=new DockPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(MarginOf(header,4,0,0,10));
        if(top!=null){DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);}
        if(bottom!=null){DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(MarginOf(bottom,0,12));}
        root.Children.Add(Scroll(MarginOf(body,1,0,5,0)));w.Content=Box(root,bg,14,0,true);
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};
        return w;
    }
    FrameworkElement Labelled(string title,UIElement field){
        return Col(MarginOf(Txt(title,f-2,muted,true),1,11,0,5),field);
    }
    void Edit(Item original,Item parent){
        var t=original!=null ? Store.Clone(original) : parent==null ? new Item() : parent.NewSub();
        Window w=null;
        bool multiSub=original==null&&parent!=null;
        bool create=original==null&&parent==null;
        var name=Input(t.Title,true);name.MinHeight=multiSub?112:44;name.MaxHeight=multiSub?190:90;
        var time=Input(t.Time);time.MaxLength=5;
        var place=Input(t.Place);var note=Input(t.Note,true);note.Height=72;
        var body=Col();
        if(multiSub){
            var count=Txt("0 项",f-2,red,true);
            name.TextChanged+=delegate{count.Text=Item.Lines(name.Text).Count()+" 项";};
            name.VerticalContentAlignment=VerticalAlignment.Top;
            body.Children.Add(MarginOf(Bar(null,Txt("每行一项，支持粘贴多行",f-1,ink,true),Row(count,CaptureButton(name))),1,0,1,6));
            body.Children.Add(Field(name,"输入子事项，按回车换行"));
            body.Children.Add(MarginOf(Txt("下方设置应用于本次新增的所有子事项",f-2,muted),1,6));
        }else if(create){
            body.Children.Add(MarginOf(Bar(null,Txt("待办事项",f-2,muted,true),CaptureButton(name)),1,0,0,4));
            body.Children.Add(Field(name,"输入待办事项…  回车添加，Shift + 回车换行"));
        }else body.Children.Add(Field(name,"写下要做的事"));
        bool startChosen=false;
        var start=DateButton(t.Start,s=>{t.Start=s;startChosen=true;},true);
        var due=DateButton(t.Due,s=>{
            t.Due=s;
            if(s=="")time.Clear();
            else if(create&&!startChosen){
                t.Start=String.CompareOrdinal(s,Item.Day(DateTime.Today))<0?s:Item.Day(DateTime.Today);
                start.Content=t.Start;
            }
            if(create&&!startChosen&&s==""){t.Start=Item.Day(DateTime.Today);start.Content=t.Start;}
        });
        var cat=Picker(categories,Math.Max(0,Array.IndexOf(categories,t.Category)),k=>t.Category=categories[k]);
        if(create){
            var row=Bar(MarginOf(Labelled("截止日期",due),0,0,6),Even(MarginOf(Labelled("时间",Field(time,"时:分")),0,0,6),Labelled("分类",cat)),null);
            due.Width=9*f;
            body.Children.Add(row);
        }else{
            body.Children.Add(Even(MarginOf(Labelled("开始日期",start),0,0,6),Labelled("分类",cat)));
            body.Children.Add(Even(MarginOf(Labelled("截止日期 · 可留空",due),0,0,6),Labelled("时间",Field(time,"例如 23:59"))));
        }
        var lead=Input(t.Lead.ToString());
        var schedule=Col();
        int days=t.Weekdays;
        Action rules=delegate{
            schedule.Children.Clear();
            if(t.Repeat==0)return;
            if(t.Repeat==1){
                var week=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
                foreach(int x in new[]{1,2,3,4,5,6,0}){
                    int bit=1<<x;Button b=null;
                    Action paint=()=>{bool on=(days&bit)!=0;b.Background=on?red:card;b.Foreground=on?contrast:muted;};
                    b=Btn("日一二三四五六"[x].ToString(),()=>{days^=bit;paint();});paint();week.Children.Add(MarginOf(b,1));
                }
                schedule.Children.Add(MarginOf(week,0,8));
            }
            schedule.Children.Add(MarginOf(Txt(t.Repeat==1?"可多选，留空按截止日的星期重复":"按截止日期循环，小月自动取月末",f-2,muted),1,6));
        };
        if(parent==null){
            var rep=Picker(new[]{"不循环","每周","每月","每年"},t.Repeat,k=>{t.Repeat=k;rules();lead.IsEnabled=k!=0;});
            lead.IsEnabled=t.Repeat!=0;
            var cycle=Even(MarginOf(Labelled("循环",rep),0,0,6),Labelled(create?"提前天数":"提前显示（天）",Field(lead,"0 – 365")));
            if(create){
                start.Width=due.Width;
                body.Children.Add(Bar(MarginOf(Labelled("开始日期",start),0,0,6),cycle,null));
            }else body.Children.Add(cycle);
            body.Children.Add(schedule);rules();
        }
        TextBox batch=null;
        StackPanel batchSection=null;
        if(parent==null){
            batch=Input("",true);batch.MinHeight=48;batch.MaxHeight=120;
            System.Windows.Automation.AutomationProperties.SetName(batch,"批量添加子事项");
            batchSection=Col(MarginOf(Bar(null,Txt("批量添加子事项",f-2,muted,true),CaptureButton(batch)),1,8,0,4),
                Field(batch,"每行一项，可直接粘贴清单"));
            if(create)body.Children.Add(batchSection);
        }
        body.Children.Add(Labelled("地点",Field(place,"添加地点")));
        body.Children.Add(Labelled("备注",Field(note,"补充说明")));
        var files=Col();Action showFiles=null;
        showFiles=delegate{
            files.Children.Clear();
            foreach(var key in t.Files){
                string path=Path.Combine(Store.Folder,key);
                var link=Link(key.Substring(33),delegate{
                    try{
                        if(!File.Exists(path))throw new FileNotFoundException("未找到附件副本");
                        if(MessageBox.Show(w,"用系统默认程序打开此附件？请只打开可信文件。\n"+key.Substring(33),"打开附件",MessageBoxButton.OKCancel)==MessageBoxResult.OK)Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
                    }catch(Exception ex){MessageBox.Show(w,ex.Message);}
                },f-1,red);
                files.Children.Add(Bar(null,link,Glyph("\uE8BB","移除附件",()=>{t.Files.Remove(key);showFiles();})));
            }
        };showFiles();
        var add=Btn("＋ 添加附件副本",delegate{
            var dlg=new OpenFileDialog{Multiselect=true};
            if(dlg.ShowDialog(w)==true)try{foreach(string p in dlg.FileNames)t.Files.Add(Store.Attach(p));}
            catch(Exception ex){MessageBox.Show(w,ex.Message);}
            showFiles();
        },red,tint);
        body.Children.Add(Labelled("附件",Col(files,add)));
        if(!create&&batchSection!=null)body.Children.Add(batchSection);
        var group=parent==null?state.Items:parent.Subs;
        Action save=delegate{
            if(name.IsReadOnly||(batch!=null&&batch.IsReadOnly))return;
            t.Title=name.Text.Trim();t.Time=time.Text.Trim();t.Note=note.Text.Trim();t.Place=place.Text.Trim();
            if(t.Title==""){name.Focus();return;}
            if(!ValidateTime(t.Due,t.Time)){MessageBox.Show(w,"请填写截止日期，时间用 24 小时制，如 09:30。");return;}
            if(t.Repeat!=0){
                if(t.Due==""||!int.TryParse(lead.Text,out t.Lead)||t.Lead<0||t.Lead>365){MessageBox.Show(w,"请为循环任务选择截止日期，并填写提前天数（0 到 365）。");return;}
                var d=Item.Parse(t.Due);
                if(t.Repeat==1){
                    if(days==0)days=1<<(int)d.DayOfWeek;
                    while((days&(1<<(int)d.DayOfWeek))==0)d=d.AddDays(1);
                    t.Due=Item.Day(d);t.Weekdays=days;
                }
                if(original==null||original.Due!=t.Due||original.Repeat!=t.Repeat||t.Anchor==0)t.Anchor=d.Day;
                t.Start=Item.Day(d.AddDays(-t.Lead));
            }
            if(t.Due!=""&&Item.Parse(t.Due)<Item.Parse(t.Start)){MessageBox.Show(w,"开始日期不能晚于截止日期。");return;}
            if(parent==null&&original!=null)t.SyncSubtaskDates(original);
            try{t.Validate(parent!=null);}catch(Exception ex){MessageBox.Show(w,ex.Message);return;}
            if(batch!=null)foreach(string title in Item.Lines(batch.Text)){
                t.Subs.Add(t.NewSub(title));t.Fold=false;
            }
            if(original!=null)group[group.IndexOf(original)]=t;
            else if(parent==null)group.Insert(0,t);else {group.AddRange(t.SplitSubs());parent.Fold=false;}
            if(!t.Visible())filter=3;else if(original==null&&parent==null)filter=0;
            w.Close();Refresh(original==null&&parent==null);
        };
        var del=Btn("删除",delegate{
            if(MessageBox.Show(w,"删除这项任务及其子事项？","确认删除",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                StopTimingFor(original);
                group.Remove(original);w.Close();Refresh();
            }
        },Brushes.White,B(DarkTheme?"A4434E":"CE2828"));
        del.Height=34;del.MinWidth=64;del.FontWeight=FontWeights.SemiBold;
        if(original==null)del.Visibility=Visibility.Hidden;
        var commit=Btn(create?"  添加  ":"  保存  ",save,contrast,red);commit.Height=34;
        w=Dialog((original==null?"新建":"编辑")+(parent==null?"待办":"子事项"),body,Bar(del,null,Row(Btn("取消",()=>w.Close(),muted),commit)),735);
        w.Loaded+=delegate{name.Focus();name.CaretIndex=name.Text.Length;};
        if(create)name.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;save();}};
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;save();}};
        w.ShowDialog();
    }
    void Settings(){
        DismissHealth();
        bool again;
        do{
            again=false;
            Window w=null;
            Action apply=()=>{again=true;w.Close();Refresh();};
            var sizes=Even();int j=0;
            foreach(string size in new[]{"小","标准","大","特大"}){
                int k=j++;sizes.Children.Add(Btn(size,()=>{state.Size=k;Place();apply();},k==state.Size?contrast:ink,k==state.Size?red:card));
            }
            var ocr=Btn(state.Ocr?"已开启":"已关闭",()=>{state.Ocr=!state.Ocr;apply();},red,tint);
            var dataPath=Input(Store.Dir,true);
            dataPath.IsReadOnly=true;
            dataPath.MaxHeight=72;
            dataPath.TextWrapping=TextWrapping.Wrap;
            System.Windows.Automation.AutomationProperties.SetName(dataPath,"当前数据目录");
            var folderActions=Even(Btn("打开数据目录",()=>Process.Start("explorer.exe","\""+Store.Dir+"\""),muted,card),
                Btn("更改目录",()=>{ChangeDataDirectory(w);dataPath.Text=Store.Dir;},red,tint));
            var body=Col(Labelled("字号",sizes),
                Labelled("本地文字识别",Bar(null,Txt("Windows OCR · 图片转文字",f-1),ocr)),
                Labelled("本地数据",Col(Box(dataPath,card,6,6,true),MarginOf(folderActions,0,6),
                    MarginOf(Even(Btn("导出 JSON",()=>Export(w,false),red,card),Btn("含附件备份",()=>Export(w,true),red,card),Btn("导入 JSON",delegate{
                    var dlg=new OpenFileDialog{Filter=Brand.Name+"|*.json"};
                    if(dlg.ShowDialog(w)!=true)return;
                    try{
                        var data=Store.Load(dlg.FileName);
                        foreach(var item in data.Items)item.ClearTimerIds();
                        if(MessageBox.Show(w,"将 "+data.Items.Count+" 项任务添加到现有清单？\n如有附件，请将备份中的 files 文件夹合并至数据目录。","导入",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                        state.Items.AddRange(data.Items);apply();
                    }catch(Exception ex){MessageBox.Show(w,ex.Message,"导入失败");}
                },red,card)),0,6))),
                MarginOf(Txt("仅保存在本机  ·  无账号、无云同步",f-2,muted),0,14));
            w=Dialog("设置",body,Btn("完成",()=>w.Close(),contrast,red),398+(f-14)*10);
            w.ShowDialog();
        }while(again);
    }
    void ChangeDataDirectory(Window window){
        using(var picker=new Forms.FolderBrowserDialog()){
            picker.Description="选择保存待办数据的文件夹。";
            picker.SelectedPath=Store.Dir;
            picker.ShowNewFolderButton=true;
            var owner=new Forms.NativeWindow();
            owner.AssignHandle(new WindowInteropHelper(window).Handle);
            try{
                if(picker.ShowDialog(owner)!=Forms.DialogResult.OK)return;
                Store.ChangeDirectory(picker.SelectedPath,state);
            }catch(Exception ex){MessageBox.Show(window,ex.Message,"无法更改数据目录");}
            finally{owner.ReleaseHandle();}
        }
    }
    void Export(Window w,bool archive){
        var dlg=new SaveFileDialog{FileName=Brand.Name+"-"+DateTime.Today.ToString("yyyyMMdd"),Filter=archive?"备份包|*.zip":"任务数据|*.json"};
        if(dlg.ShowDialog(w)!=true)return;
        try{
            if(!archive)Store.Save(state,dlg.FileName);
            else{
                using(var zip=new System.IO.Compression.ZipArchive(File.Create(dlg.FileName),System.IO.Compression.ZipArchiveMode.Create)){
                    System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(zip,Store.Data,"tasks.json");
                    foreach(var k in state.Items.SelectMany(t=>t.Subs.Concat(new[]{t})).SelectMany(t=>t.Files).Distinct()){
                        System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(zip,Path.Combine(Store.Folder,k),"files/"+k);
                    }
                }
            }
        }catch(Exception e){MessageBox.Show(w,e.Message,"导出失败");}
    }
}
