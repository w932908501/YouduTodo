using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using System.Diagnostics;

partial class PanelWindow : Window {
    [STAThread] static int Main(string[] args){
        bool smoke=false,test=false;
#if SELFTEST
        smoke=args.Contains("--smoke");
        test=true;
#endif
        bool first;
        using(var single=new Mutex(true,test?"YouduTodoTest":"YouduTodoDesktopV1",out first)){
            if(!first){PostMessage(new IntPtr(0xffff),Wake,IntPtr.Zero,IntPtr.Zero);return 0;}
            try{
                // Avoid initializing the GPU rendering stack for this small desktop panel.
                RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
                var app=new Application();
                var w=new PanelWindow(test,smoke);
#if SELFTEST
                if(args.Contains("--countdown")){w.CountdownTests();return 0;}
                if(args.Contains("--weeks")){w.WeekTests();return 0;}
                if(args.Contains("--entry")){w.EntryTests();return 0;}
                if(args.Contains("--health")){w.TestHealth();return 0;}
                if(args.Contains("--timing")){w.WorkTimingTests();return 0;}
                if(args.Contains("--profile")){w.ProfileTests();return 0;}
                if(smoke){app.ShutdownMode=ShutdownMode.OnExplicitShutdown;w.Loaded+=delegate{w.Smoke();};return app.Run(w);}
                if(test){w.Test();return 0;}
#endif
                app.Run(w);return 0;
            }catch(Exception ex){
                if(test)File.WriteAllText("test-failure.txt",ex.ToString());
                else MessageBox.Show(ex.Message+"\n数据目录："+Store.Dir,Brand.Name);
                return 1;
            }
        }
    }
    [StructLayout(LayoutKind.Sequential)]struct RECT {public int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)]struct AppBar {
        public int size; public IntPtr hwnd;public uint msg,edge;public RECT rc;public IntPtr param;
    }
    [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint msg,ref AppBar data);
    [DllImport("user32.dll")]static extern bool SystemParametersInfo(uint action,uint param,out RECT rect,uint flags);
    static System.Drawing.Rectangle WorkArea(){
        RECT r;
        return SystemParametersInfo(48,0,out r,0)?System.Drawing.Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom):Forms.Screen.PrimaryScreen.WorkingArea;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
    static readonly uint Wake=RegisterWindowMessage("YouduTodo.ShowPanel.V1"),ShellRestart=RegisterWindowMessage("TaskbarCreated");
    const uint Callback=0x8001;
    bool registered,placing,hidden,testing,sliding,panelGesture;
    IntPtr handle;
    DateTime outside=DateTime.Now,refreshAt=DateTime.Now;
    Forms.NotifyIcon tray;
    DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
    ImageSource IconSource;
    AppBar Info(){return new AppBar{size=Marshal.SizeOf(typeof(AppBar)),hwnd=handle,msg=Callback,edge=state.Left?0u:2u};}
    PanelWindow(bool test,bool smoke){
        testing=test;
        if(!test)Store.InitializeDirectory();
        state=test||!File.Exists(Store.Data)?new State():Store.Load(Store.Data);
        int originalCount=state.Items.Count;
        bool recoveredCountdown=state.Timing.Active!=null&&state.Timing.Active.PlannedEndUtc>0&&
            state.Timing.Stop(DateTime.UtcNow.Ticks);
        state.Advance();
        Title=Brand.FullName;FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei");
        Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
        WindowStartupLocation=WindowStartupLocation.Manual;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        var ico=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
        IconSource=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        Icon=IconSource;
        Width=state.Width;Height=SystemParameters.WorkArea.Height;
        Left=SystemParameters.WorkArea.Right-Width;Top=SystemParameters.WorkArea.Top;
        if(test&&!smoke)return;
        Draw();
        if(!File.Exists(Store.Data)||originalCount!=state.Items.Count||recoveredCountdown)Save();
        SourceInitialized+=delegate{
            handle=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle).AddHook(Hook);
        };
        Loaded+=delegate{
            Place();outside=DateTime.Now.AddSeconds(1);timer.Start();
        };
        timer.Tick+=Tick;
        SizeChanged+=(s,e)=>{
            if(e.HeightChanged&&state.Chart&&chartViewport!=null&&!adjustingChart)
                chartViewport.Height=LimitChart(state.ChartHeight);
            if(hidden&&!sliding&&surface!=null)SetSlide();
        };
        LocationChanged+=delegate{
            if(!placing&&registered&&IsVisible)Dispatcher.BeginInvoke(new Action(AlignDock));
        };
        tray=new Forms.NotifyIcon{Icon=ico,Text=Brand.FullName,Visible=true};
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Restore();};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("显示清单",null,(s,e)=>Restore());
        menu.Items.Add("设置",null,(s,e)=>{Restore();if(countdownWindow==null)Settings();});
        menu.Items.Add("退出",null,(s,e)=>Close());tray.ContextMenuStrip=menu;
        Closing+=delegate{
            timer.Stop();
            if(state.Timing.Stop(DateTime.UtcNow.Ticks))Save();
            CloseCountdownOnExit();DismissHealth();Unregister();
        };
        Closed+=delegate{tray.Dispose();};
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape&&OwnedWindows.Count==0){Keyboard.ClearFocus();if(!state.Fixed&&!state.Floating)Slide(true);}
            if(e.Key==Key.N&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Edit(null,null);}
        };
    }
    void Unregister(){
        if(!registered)return;
        var d=Info();registered=false;reserved=System.Drawing.Rectangle.Empty;SHAppBarMessage(1,ref d);
    }
    IntPtr Hook(IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled){
        if(m==Wake)Dispatcher.BeginInvoke(new Action(Restore));
        if(m==ShellRestart)registered=false;
        if(!placing&&(m==ShellRestart||m==0x7e||(m==Callback&&registered&&w.ToInt32()==1)||(m==26&&!state.Fixed))){
            Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible&&!panelGesture)Place();}));
        }
        return IntPtr.Zero;
    }
    System.Drawing.Rectangle reserved;
    void AlignDock(){
        if(!registered||!IsVisible||reserved.IsEmpty)return;
        var area=ToWindowRect(reserved);
        var position=PlacePanel(area,new Size(Width,Height),Edge,state.DockOffset,new Point());
        if(Math.Abs(Left-position.Left)>1)Left=position.Left;
        if(Math.Abs(Top-position.Top)>1)Top=position.Top;
    }
    Rect ToWindowRect(System.Drawing.Rectangle area){
        var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        return new Rect(area.Left*scale.M11,area.Top*scale.M22,area.Width*scale.M11,area.Height*scale.M22);
    }
    void Place(){
        if(placing||handle==IntPtr.Zero)return;
        placing=true;
        try{
            var screen=PanelScreen();
            var r=screen.Bounds;
            var transform=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            double scale=transform.M11;
            int wide=(int)Math.Round(PanelWidth(state.Width,r.Width*scale)/scale);
            var d=Info();
            if(state.Fixed&&(Edge==DockEdge.Left||Edge==DockEdge.Right)){
                if(!registered){reserved=System.Drawing.Rectangle.Empty;registered=SHAppBarMessage(0,ref d)!=UIntPtr.Zero;}
            }else Unregister();
            if(registered){
                d.rc=new RECT{top=r.Top,bottom=r.Bottom,left=state.Left?r.Left:r.Right-wide,right=state.Left?r.Left+wide:r.Right};
                SHAppBarMessage(2,ref d);
                if(state.Left)d.rc.right=d.rc.left+wide;else d.rc.left=d.rc.right-wide;
                var requested=System.Drawing.Rectangle.FromLTRB(d.rc.left,d.rc.top,d.rc.right,d.rc.bottom);
                if(requested!=reserved)SHAppBarMessage(3,ref d);
                r=System.Drawing.Rectangle.FromLTRB(d.rc.left,d.rc.top,d.rc.right,d.rc.bottom);
                reserved=r;
            }else r=screen.Primary?WorkArea():screen.WorkingArea;
            var area=ToWindowRect(r);
            var size=new Size(Math.Min(wide*scale,area.Width),PanelHeight(state.PanelHeight,area.Height));
            var position=PlacePanel(area,size,Edge,state.DockOffset,new Point(state.FloatingX,state.FloatingY));
            Left=position.Left;Top=position.Top;Width=position.Width;Height=position.Height;
        }finally{placing=false;}
    }
    void HideToTray(){Unregister();Hide();}
    void Restore(){
        if(countdownWindow!=null){countdownWindow.Activate();return;}
        hidden=false;outside=DateTime.Now.AddSeconds(1);
        Show();Place();SetSlide();Activate();Dispatcher.BeginInvoke(new Action(AlignDock));
    }
    void ToggleDock(){
        hidden=false;
        if(state.Floating)state.DockOffset=state.TopDock?state.FloatingX:state.FloatingY;
        state.Fixed=state.Floating||!state.Fixed;
        state.Floating=false;
        Place();Refresh();
    }
    void Flip(){
        hidden=false;Unregister();
        if(state.Floating)state.DockOffset=state.FloatingY;
        else if(state.TopDock)state.DockOffset=0;
        state.Floating=false;state.TopDock=false;state.Left=!state.Left;
        Place();Refresh();
    }
    Vector HiddenOffset(){
        if(Edge==DockEdge.Top)return new Vector(0,4-Height);
        return new Vector(Edge==DockEdge.Left?4-Width:Width-4,0);
    }
    void SetSlide(){
        sliding=false;
        var position=hidden?HiddenOffset():new Vector();
        surface.RenderTransform=new TranslateTransform(position.X,position.Y);
        edgeTab.Visibility=hidden?Visibility.Visible:Visibility.Collapsed;
        resizeLayer.Visibility=hidden?Visibility.Collapsed:Visibility.Visible;
    }
    void Slide(bool away){
        if(state.Floating||hidden==away||sliding||panelGesture)return;
        hidden=away;sliding=true;
        resizeLayer.Visibility=Visibility.Collapsed;
        var trans=(TranslateTransform)surface.RenderTransform;
        var property=Edge==DockEdge.Top?TranslateTransform.YProperty:TranslateTransform.XProperty;
        var position=hidden?HiddenOffset():new Vector();
        var ease=new DoubleAnimation(Edge==DockEdge.Top?trans.Y:trans.X,Edge==DockEdge.Top?position.Y:position.X,
            TimeSpan.FromMilliseconds(165)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
        ease.Completed+=delegate{SetSlide();};
        trans.BeginAnimation(property,ease);
    }
    static bool InPanel(Point pointer,Size size,DockEdge edge,bool collapsed){
        if(pointer.X<0||pointer.X>=size.Width||pointer.Y<0||pointer.Y>=size.Height)return false;
        if(!collapsed)return true;
        if(edge==DockEdge.Top)return pointer.Y<6;
        return edge==DockEdge.Left?pointer.X<6:pointer.X>=size.Width-6;
    }
    static bool DeadlineChanged(Item task,DateTime before,DateTime now){
        if(task.Done||task.Time=="")return false;
        var end=task.End();
        return (before>end)!=(now>end);
    }
    bool NeedsClockRefresh(DateTime before,DateTime now){
        // Day changes also affect the chart, relative dates, visibility and repeats.
        if(before.Date!=now.Date)return true;
        foreach(var task in state.Items){
            if(DeadlineChanged(task,before,now))return true;
            foreach(var child in task.Subs)
                if(DeadlineChanged(child,before,now))return true;
        }
        return false;
    }
    void RefreshClock(DateTime now){
        if(now.Date==refreshAt.Date&&now.Hour==refreshAt.Hour&&now.Minute==refreshAt.Minute)return;
        if(panelGesture||OwnedWindows.Count!=0||menuOpen())return;
        bool changed=NeedsClockRefresh(refreshAt,now);
        bool newDay=now.Date!=refreshAt.Date;
        refreshAt=now;
        if(!changed)return;
        int previousCount=state.Items.Count;
        if(newDay)state.Advance();
        Draw();
        if(previousCount!=state.Items.Count)Save();
    }
    void Tick(object sender,EventArgs e){
        HealthTick();
        UpdateWorkTimer();
        var now=DateTime.Now;
        RefreshClock(now);
        if(state.Fixed||state.Floating||panelGesture||!IsVisible||sliding)return;
        var p=PointFromScreen(new Point(Forms.Cursor.Position.X,Forms.Cursor.Position.Y));
        bool inside=InPanel(p,new Size(Width,Height),Edge,hidden);
        if(inside||OwnedWindows.Count>0||menuOpen()){
            outside=now;if(inside)Slide(false);
        }else if(!hidden&&(now-outside).TotalMilliseconds>550)Slide(true);
    }
    bool menuOpen(){return Mouse.Captured!=null||Keyboard.FocusedElement is System.Windows.Controls.MenuItem;}
}
