using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Drawing=System.Drawing;

partial class PanelWindow {
    [DllImport("dwmapi.dll")]static extern int DwmFlush();
    bool selecting;
    static Drawing.Rectangle Region(Point a,Point b){
        var r=new Rect(a,b);
        return Drawing.Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),
            (int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
    }
    Drawing.Rectangle SelectRegion(Window owner){
        var screen=System.Windows.Forms.SystemInformation.VirtualScreen;
        var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        var layer=new Window{Owner=owner,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=screen.Left*scale.M11,Top=screen.Top*scale.M22,
            Width=screen.Width*scale.M11,Height=screen.Height*scale.M22,Cursor=Cursors.Cross,FontFamily=FontFamily};
        var field=new Canvas{Background=new SolidColorBrush(Color.FromArgb(1,0,0,0))};
        var hole=new RectangleGeometry();
        var mask=new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0,0,layer.Width,layer.Height)),hole);
        field.Children.Add(new System.Windows.Shapes.Path{Data=mask,Fill=new SolidColorBrush(Color.FromArgb(88,0,0,0))});
        field.Children.Add(new System.Windows.Shapes.Path{Data=hole,Stroke=Brushes.White,StrokeThickness=1.5});
        var help=Box(Txt("拖动框选文字   ·   松开识别   ·   Esc 取消",14,Brushes.White,true),B("282931"),12,8);
        field.Children.Add(help);
        var p=System.Windows.Forms.Cursor.Position;
        Canvas.SetLeft(help,Math.Max(6,Math.Min(layer.Width-315,(p.X-screen.Left)*scale.M11-150)));
        Canvas.SetTop(help,Math.Max(6,Math.Min(layer.Height-60,(p.Y-screen.Top)*scale.M22-66)));
        layer.Content=field;
        Point? anchor=null;
        var region=Drawing.Rectangle.Empty;
        layer.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;layer.DialogResult=false;}};
        layer.MouseRightButtonDown+=delegate{layer.DialogResult=false;};
        layer.MouseLeftButtonDown+=(s,e)=>{
            anchor=e.GetPosition(field);help.Visibility=Visibility.Hidden;field.CaptureMouse();
        };
        layer.MouseMove+=(s,e)=>{
            if(anchor.HasValue)hole.Rect=new Rect(anchor.Value,e.GetPosition(field));
        };
        layer.MouseLeftButtonUp+=(s,e)=>{
            if(!anchor.HasValue)return;
            region=Drawing.Rectangle.Intersect(screen,Region(field.PointToScreen(anchor.Value),field.PointToScreen(e.GetPosition(field))));
            field.ReleaseMouseCapture();layer.DialogResult=region.Width>=4&&region.Height>=4;
        };
        return layer.ShowDialog()==true?region:Drawing.Rectangle.Empty;
    }
    bool CanRead(Window owner){
        if(state.Ocr)return true;
        if(MessageBox.Show(owner,"开启 Windows 本地文字识别？\n识别结果会填入剪刀按钮对应的输入框。","本地文字识别",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return false;
        state.Ocr=true;Save();return true;
    }
    static void AppendText(TextBox target,string text){
        target.AppendText((target.Text.Length==0||target.Text.EndsWith("\n")?"":Environment.NewLine)+text.Trim());
        target.Focus();target.CaretIndex=target.Text.Length;target.ScrollToEnd();
    }
    async Task RecognizeFile(TextBox target,string path){
        var owner=Window.GetWindow(target);
        var text=await Task.Run(()=>Reader.Extract(path));
        if(!owner.IsVisible)return;
        if(String.IsNullOrWhiteSpace(text))MessageBox.Show(owner,"图片里没有识别到文字。");
        else AppendText(target,text);
    }
    async Task CaptureText(TextBox target){
        var owner=Window.GetWindow(target);
        if(!CanRead(owner))return;
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".png");
        try{
            selecting=true;
            try{
                DismissHealth();
                owner.Opacity=0;
                var area=SelectRegion(owner);
                if(area.IsEmpty)return;
                DwmFlush();
                using(var bmp=new Drawing.Bitmap(area.Width,area.Height,Drawing.Imaging.PixelFormat.Format24bppRgb)){
                    using(var g=Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(area.Location,Drawing.Point.Empty,area.Size);
                    bmp.Save(path,Drawing.Imaging.ImageFormat.Png);
                }
            }finally{owner.Opacity=1;selecting=false;}
            await RecognizeFile(target,path);
        }finally{if(File.Exists(path))File.Delete(path);}
    }
    Button CaptureButton(TextBox target){
        Button button=null;
        button=Glyph("\uE8C6","截图识别文字",async ()=>{
            var owner=Window.GetWindow(target);
            try{
                target.IsReadOnly=true;
                button.IsEnabled=false;
                await CaptureText(target);
            }catch(Exception ex){if(owner.IsVisible)MessageBox.Show(owner,ex.Message,"无法读取内容");}
            finally{
                target.IsReadOnly=false;
                button.IsEnabled=true;
            }
        },true);
        System.Windows.Automation.AutomationProperties.SetName(button,"截图识别文字");
        return button;
    }
}
