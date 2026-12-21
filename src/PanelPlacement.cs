using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

partial class PanelWindow {
    enum DockEdge { None, Left, Right, Top }
    DockEdge Edge {
        get {
            if(state.Floating)return DockEdge.None;
            return state.TopDock?DockEdge.Top:state.Left?DockEdge.Left:DockEdge.Right;
        }
    }
    Forms.Screen PanelScreen(){
        return Forms.Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==state.MonitorName)
            ??Forms.Screen.PrimaryScreen;
    }
    static double Within(double value,double min,double max){
        return Math.Max(min,Math.Min(max,value));
    }
    double PanelWidth(double requested,double available){
        double minimum=state.Size==3?420:state.Size==2?382:350;
        return Math.Min(available,Within(requested,minimum,650));
    }
    static double PanelHeight(double requested,double available){
        return requested==0?available:Math.Min(available,Math.Max(550,requested));
    }
    static DockEdge NearestEdge(double left,double right,double top,double threshold){
        if(Math.Min(left,Math.Min(right,top))>threshold)return DockEdge.None;
        if(top<Math.Min(left,right))return DockEdge.Top;
        return left<=right?DockEdge.Left:DockEdge.Right;
    }
    static DockEdge SnapEdge(Drawing.Rectangle screen,Drawing.Rectangle window,Drawing.Point pointer,double toDip,Vector? drag=null){
        const double pointerDistance=24, windowDistance=72;
        var pointerEdge=NearestEdge(Math.Abs(pointer.X-screen.Left),Math.Abs(pointer.X-(screen.Right-1)),
            Math.Abs(pointer.Y-screen.Top),pointerDistance/toDip);
        if(pointerEdge!=DockEdge.None)return pointerEdge;

        // Ignore edges parallel to the drag so a full-height panel can be pulled into the center.
        double left=Math.Max(0,window.Left-screen.Left);
        double right=Math.Max(0,screen.Right-window.Right);
        double top=Math.Max(0,window.Top-screen.Top);
        if(drag.HasValue){
            var move=drag.Value;
            double horizontal=Math.Max(4,Math.Abs(move.Y)/4);
            double vertical=Math.Max(4,Math.Abs(move.X)/4);
            if(move.X>-horizontal)left=double.PositiveInfinity;
            if(move.X<horizontal)right=double.PositiveInfinity;
            if(move.Y>-vertical)top=double.PositiveInfinity;
        }
        return NearestEdge(left,right,top,windowDistance/toDip);
    }
    static Rect PlacePanel(Rect area,Size size,DockEdge edge,double offset,Point floating){
        double x=area.Left,y=area.Top;
        if(edge==DockEdge.Right)x=area.Right-size.Width;
        if(edge==DockEdge.Top)x=Within(area.Left+offset,area.Left,area.Right-size.Width);
        if(edge==DockEdge.Left||edge==DockEdge.Right)
            y=Within(area.Top+offset,area.Top,area.Bottom-size.Height);
        if(edge==DockEdge.None){
            x=Within(area.Left+floating.X,area.Left,area.Right-size.Width);
            y=Within(area.Top+floating.Y,area.Top,area.Bottom-size.Height);
        }
        return new Rect(new Point(x,y),size);
    }
    static readonly ControlTemplate transparentThumb=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'>
            <Grid Background='Transparent'/>
          </ControlTemplate>");
    Thumb PanelDragHandle(){
        var grip=new Thumb{Template=transparentThumb,Cursor=Cursors.SizeAll,
            ToolTip="拖动窗口，靠近屏幕左侧、右侧或顶部时松开即可贴边"};
        Drawing.Point pointerStart=Drawing.Point.Empty;
        Point windowStart=new Point();
        bool moved=false;
        grip.DragStarted+=(s,e)=>{
            if(handle==IntPtr.Zero)return;
            panelGesture=true;
            moved=false;
            pointerStart=Forms.Cursor.Position;
            windowStart=new Point(Left,Top);
        };
        grip.DragDelta+=(s,e)=>{
            if(!panelGesture)return;
            var pointer=Forms.Cursor.Position;
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            double dx=(pointer.X-pointerStart.X)*scale.M11,dy=(pointer.Y-pointerStart.Y)*scale.M22;
            if(!moved){
                if(Math.Max(Math.Abs(dx),Math.Abs(dy))<4)return;
                Unregister();
                moved=true;
            }
            Left=windowStart.X+dx;
            Top=windowStart.Y+dy;
        };
        grip.DragCompleted+=(s,e)=>{
            if(!panelGesture)return;
            panelGesture=false;
            if(!moved)return;
            if(e.Canceled){Place();return;}
            var pointer=Forms.Cursor.Position;
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            var drag=new Vector((pointer.X-pointerStart.X)*scale.M11,(pointer.Y-pointerStart.Y)*scale.M22);
            FinishPanelMove(pointer,drag);
        };
        return grip;
    }
    void FinishPanelMove(Drawing.Point pointer,Vector? drag=null){
        var screen=Forms.Screen.FromPoint(pointer);
        var transform=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        var window=Drawing.Rectangle.FromLTRB(
            (int)Math.Round(Left/transform.M11),(int)Math.Round(Top/transform.M22),
            (int)Math.Round((Left+Width)/transform.M11),(int)Math.Round((Top+Height)/transform.M22));
        var area=screen.Primary?WorkArea():screen.WorkingArea;
        var edge=SnapEdge(area,window,pointer,transform.M11,drag);
        state.MonitorName=screen.DeviceName;
        state.Floating=edge==DockEdge.None;
        state.Fixed=false;
        if(state.Floating){
            state.FloatingX=(int)Math.Round(Left-area.Left*transform.M11);
            state.FloatingY=(int)Math.Round(Top-area.Top*transform.M22);
        }else{
            state.TopDock=edge==DockEdge.Top;
            if(!state.TopDock)state.Left=edge==DockEdge.Left;
            state.DockOffset=state.TopDock
                ?(int)Math.Round(Left-area.Left*transform.M11)
                :(int)Math.Round(Top-area.Top*transform.M22);
            outside=DateTime.Now;
        }
        hidden=false;
        Place();
        Draw();Save();
    }
    Thumb ResizeGrip(bool width,bool height,bool fromLeft){
        Cursor cursor=width&&height?(fromLeft?Cursors.SizeNESW:Cursors.SizeNWSE):width?Cursors.SizeWE:Cursors.SizeNS;
        string hint=width&&height?"拖动此角调整窗口宽度和高度":width?"拖动侧边调整窗口宽度":"拖动底边调整窗口高度";
        var grip=new Thumb{Template=transparentThumb,Cursor=cursor,ToolTip=hint};
        double initialWidth=0,initialHeight=0;
        int savedWidth=0,savedHeight=0,savedX=0,savedOffset=0;
        Point originalPosition=new Point();
        Rect work=new Rect();
        Drawing.Point pointerStart=Drawing.Point.Empty;
        grip.DragStarted+=(s,e)=>{
            if(handle==IntPtr.Zero)return;
            panelGesture=true;
            pointerStart=Forms.Cursor.Position;
            initialWidth=Width;initialHeight=Height;
            savedWidth=state.Width;savedHeight=state.PanelHeight;
            savedX=state.FloatingX;savedOffset=state.DockOffset;
            originalPosition=new Point(Left,Top);
            var screen=PanelScreen();
            work=ToWindowRect(registered?reserved:screen.Primary?WorkArea():screen.WorkingArea);
        };
        grip.DragDelta+=(s,e)=>{
            if(!panelGesture)return;
            var pointer=Forms.Cursor.Position;
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            double dx=(pointer.X-pointerStart.X)*scale.M11*(fromLeft?-1:1);
            double dy=(pointer.Y-pointerStart.Y)*scale.M22;
            if(width){
                bool freeX=Edge==DockEdge.None||Edge==DockEdge.Top;
                double right=originalPosition.X+initialWidth;
                double available=PanelScreen().Bounds.Width*scale.M11;
                if(freeX)available=fromLeft?right-work.Left:work.Right-originalPosition.X;
                double target=PanelWidth(initialWidth+dx,available);
                state.Width=(int)Within(Math.Round(target),350,650);
                if(freeX){
                    double x=fromLeft?right-target:originalPosition.X;
                    int offsetX=(int)Math.Round(x-work.Left);
                    if(Edge==DockEdge.Top)state.DockOffset=offsetX;
                    else state.FloatingX=offsetX;
                }
            }
            if(height)state.PanelHeight=(int)PanelHeight(initialHeight+dy,work.Bottom-originalPosition.Y);
            Place();
        };
        grip.DragCompleted+=(s,e)=>{
            if(!panelGesture)return;
            panelGesture=false;
            if(!e.Canceled){Save();return;}
            state.Width=savedWidth;state.PanelHeight=savedHeight;
            state.FloatingX=savedX;state.DockOffset=savedOffset;Place();
        };
        return grip;
    }
    FrameworkElement PanelResizeHandle(){
        bool leftCorner=Edge==DockEdge.Right;
        var mark=Txt(leftCorner?"◣":"◢",11,leftCorner?sidebarSelection:muted);
        mark.HorizontalAlignment=HorizontalAlignment.Center;
        var corner=new Grid{Width=24,Height=24,HorizontalAlignment=leftCorner?HorizontalAlignment.Left:HorizontalAlignment.Right};
        corner.Children.Add(mark);
        corner.Children.Add(ResizeGrip(true,true,leftCorner));
        return corner;
    }
    Grid PanelResizeEdges(){
        var edges=new Grid();
        var left=ResizeGrip(true,false,true);
        left.HorizontalAlignment=HorizontalAlignment.Left;left.Width=7;
        var right=ResizeGrip(true,false,false);
        right.HorizontalAlignment=HorizontalAlignment.Right;right.Width=7;
        var bottom=ResizeGrip(false,true,false);
        bottom.VerticalAlignment=VerticalAlignment.Bottom;bottom.Height=7;
        bottom.Margin=new Thickness(24,0,24,0);
        edges.Children.Add(left);edges.Children.Add(right);edges.Children.Add(bottom);
        return edges;
    }
}
