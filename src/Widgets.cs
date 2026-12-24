using System;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class PanelWindow : Window {
    State state;
    static readonly string[][] themes={
        new[]{"朱印信笺","F6F4EF","FFFFFF","2F2D2A","807A72","B44439","F9ECE8","E9E5DE"},
        null, // Reserved theme ID.
        null,
        new[]{"晴空渡口","F0F7FB","FFFFFF","213541","657F8D","28769C","DFEFF9","DAE8F0"},
        new[]{"琥珀旧卷","F0E3CD","FFF7E8","4A3624","866C51","96522F","F5DFC2","E6D3B8"},
        null,
        new[]{"紫藤月影","201D2B","2C293D","F5F1FF","B4ADC9","C6A3FA","433454","413951"},
        new[]{"雾港微光","181A1D","232629","F6F7FB","A3AFBB","82B9F4","283D52","363C41"},
        new[]{"林间来信","FDFCF8","FFFFFF","19251F","58665D","0C5139","DBEFDF","DAE2DA"},
        new[]{"极光航线","171B2A","1E2335","F5F6FF","B4BCD5","D1F695","303950","383F58"}
    };
    static readonly int[] lightThemes={State.Pine,0,3,4};
    static readonly int[] darkThemes={State.Starry,6,7};
    static readonly int[] themeOrder=lightThemes.Concat(darkThemes).ToArray();
    bool DarkTheme {get{return darkThemes.Contains(state.Theme);}}
    static SolidColorBrush B(string color){
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+color)); b.Freeze();return b;
    }
    Brush bg,card,ink,muted,red,tint,line,good,warn,contrast;
    Brush sidebar,sidebarSelection,timeline,barColor,deadline;
    double f;
    void Palette(){
        var p=themes[state.Theme];
        bg=B(p[1]); card=B(p[2]); ink=B(p[3]); muted=B(p[4]); red=B(p[5]); tint=B(p[6]);line=B(p[7]);
        bool dark=DarkTheme;
        good=B(dark?"81CCB1":"398570"); warn=B(dark?"F1C56D":"AF730D"); contrast=dark?bg:Brushes.White;
        bool pine=state.Theme==State.Pine,starry=state.Theme==State.Starry;
        sidebar=pine?B("103E2D"):starry?B("101323"):dark?bg:red;
        sidebarSelection=pine?B("B6EDC6"):dark?red:card;
        timeline=pine?B("F0F7F0"):starry?B("1C2134"):card;
        barColor=B(TimelineColor(state.Theme));
        deadline=B(dark?"FFB58E":"B94C20");
        if(starry)good=red;
        f=new double[]{12,14,16,18}[state.Size];
    }
    Brush CategoryColor(string category){
        if(state.Theme==State.Pine){
            if(category=="学习")return B("F4C36E");
            if(category=="生活")return B("A5D4AB");
        }
        if(state.Theme==State.Starry){
            if(category=="学习")return B("9FDDD3");
            if(category=="生活")return red;
        }
        return barColor;
    }
    static string TimelineColor(int id){
        if(id==State.Pine)return "338364";
        if(id==State.Starry)return "BAAEFF";
        return themes[id][5];
    }
    static string[] SwatchColors(int id){
        var p=themes[id];
        return new[]{p[1],p[6],TimelineColor(id),p[5],p[3]}.Distinct().ToArray();
    }
    FrameworkElement Swatches(int id){
        var strip=Even();
        foreach(string hex in SwatchColors(id))
            strip.Children.Add(new Border{Background=B(hex)});
        var frame=Box(strip,null,0,2);
        frame.BorderThickness=new Thickness(1);
        frame.BorderBrush=B(themes[id][7]);
        frame.Width=60;frame.Height=16;
        return frame;
    }
    ToolTip ThemeHint(int id){
        var p=themes[id];
        var colors=Row();
        foreach(string hex in SwatchColors(id)){
            var chip=Box(null,B(hex),0,3,true);
            chip.Height=26;
            colors.Children.Add(MarginOf(Col(chip,MarginOf(Txt("#"+hex,11,ink),0,4)),3,0,3));
        }
        return new ToolTip{Background=card,BorderBrush=line,Padding=new Thickness(10),
            Content=Col(MarginOf(Txt(p[0],13,ink,true),3,0,0,7),colors)};
    }
    void ChooseTheme(Button target){
        var menu=new ContextMenu{PlacementTarget=target,Placement=PlacementMode.Right,FontSize=f};
        foreach(int id in themeOrder){
            var label=new TextBlock{Text=themes[id][0],VerticalAlignment=VerticalAlignment.Center};
            var option=new MenuItem{Header=Row(Swatches(id),MarginOf(label,10)),ToolTip=ThemeHint(id),
                IsChecked=state.Theme==id,Padding=new Thickness(5,5,8,5)};
            System.Windows.Automation.AutomationProperties.SetName(option,themes[id][0]);
            option.Click+=delegate{state.Theme=id;Refresh();};
            menu.Items.Add(option);
        }
        menu.IsOpen=true;
    }
    static readonly ControlTemplate buttonTemplate=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
        <Border Name='box' CornerRadius='6' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Opacity' Value='0.72'/><Setter TargetName='box' Property='BorderBrush' Value='{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    Button Btn(string text,Action action,Brush fore=null,Brush back=null,string hint=null,double size=0){
        var b=new Button{Template=buttonTemplate,Content=text,FontSize=size==0?f-1:size,Cursor=Cursors.Hand,
            Background=back??Brushes.Transparent,Foreground=fore??ink,BorderBrush=Brushes.Transparent,
            BorderThickness=new Thickness(1),Padding=new Thickness(6,3,6,3),ToolTip=hint,MinHeight=24,VerticalAlignment=VerticalAlignment.Center};
        b.Click+=(s,e)=>{e.Handled=true; action();};return b;
    }
    Button Glyph(string glyph,string tip,Action action,bool active=false){
        var b=Btn(glyph,action,active?red:muted,active?tint:null,tip,13);
        b.FontFamily=new FontFamily("Segoe MDL2 Assets");b.Width=26;b.Height=26;b.Padding=new Thickness(0);return b;
    }
    TextBlock Txt(string s,double size=0,Brush color=null,bool bold=false){
        return new TextBlock{Text=s,FontSize=size==0?f:size,Foreground=color??ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    }
    TextBlock Link(string s,Action click,double size,Brush color,bool bold=false){
        var t=Txt(s,size,color,bold); t.Cursor=Cursors.Hand; t.ToolTip=s;
        t.MouseLeftButtonUp+=(o,e)=>{e.Handled=true;click();};return t;
    }
    static T MarginOf<T>(T v,double l=0,double top=0,double r=0,double b=0) where T:FrameworkElement{
        v.Margin=new Thickness(l,top,r,b);return v;
    }
    static StackPanel Row(params UIElement[] a){var p=new StackPanel{Orientation=Orientation.Horizontal};foreach(var t in a)p.Children.Add(t);return p;}
    static StackPanel Col(params UIElement[] a){var p=new StackPanel();foreach(var t in a)p.Children.Add(t);return p;}
    static DockPanel Bar(UIElement left,UIElement middle,UIElement right){
        var d=new DockPanel();if(left!=null)d.Children.Add(left);
        if(right!=null){DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);}
        d.Children.Add(middle??new Border());return d;
    }
    static UniformGrid Even(params UIElement[] a){var g=new UniformGrid{Rows=1};foreach(var t in a)g.Children.Add(t);return g;}
    Border Box(UIElement content,Brush fill,double pad=0,double radius=9,bool border=false){
        return new Border{Child=content,Background=fill,Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(border?1:0),BorderBrush=line};
    }
    static readonly ControlTemplate rail=(ControlTemplate)XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
        <Grid Width='7' Background='Transparent'><Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
        <Track.Thumb><Thumb Background='{TemplateBinding Foreground}' Opacity='.32'>
        <Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='{TemplateBinding Background}' Margin='2,0,0,0' CornerRadius='3'/></ControlTemplate></Thumb.Template>
        </Thumb></Track.Thumb>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track></Grid></ControlTemplate>");
    ScrollViewer Scroll(UIElement c){
        var sc=new ScrollViewer{Content=c,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var style=new Style(typeof(ScrollBar));
        style.Setters.Add(new Setter(ScrollBar.TemplateProperty,rail));
        style.Setters.Add(new Setter(ScrollBar.ForegroundProperty,muted));
        sc.Resources[typeof(ScrollBar)]=style;
        sc.Resources[SystemParameters.VerticalScrollBarWidthKey]=7.0;return sc;
    }
    TextBox Input(string content="",bool multi=false){
        return new TextBox{Text=content,FontSize=f,Foreground=ink,Background=card,CaretBrush=red,
            BorderThickness=new Thickness(0),Padding=new Thickness(2,3,2,3),VerticalContentAlignment=VerticalAlignment.Center,
            AcceptsReturn=multi,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,
            VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
    }
    Border Field(TextBox t,string hint){
        var g=new Grid();g.Children.Add(t);
        var h=MarginOf(Txt(hint,f-1,muted),5);h.IsHitTestVisible=false;
        h.Visibility=t.Text==""?Visibility.Visible:Visibility.Collapsed;g.Children.Add(h);
        t.TextChanged+=delegate{h.Visibility=t.Text==""?Visibility.Visible:Visibility.Collapsed;};
        return Box(g,card,2,6,true);
    }
    void Choose(Button target,string[] choices,Action<int> act){
        var m=new ContextMenu{PlacementTarget=target,Placement=PlacementMode.Bottom,FontSize=f};
        for(int i=0;i<choices.Length;i++){
            int k=i;var option=new MenuItem{Header=choices[i]};option.Click+=delegate{act(k);};m.Items.Add(option);
        }
        m.IsOpen=true;
    }
    Button Picker(string[] choices,int index,Action<int> change){
        Button b=null;
        b=Btn(choices[index]+"  ﹀",()=>Choose(b,choices,k=>{b.Content=choices[k]+"  ﹀";change(k);}),ink,card);
        b.BorderBrush=line;b.Height=32;return b;
    }
    Button DateButton(string value,Action<string> change,bool required=false,bool allowFuture=true){
        Button b=null;
        b=Btn(value==""?"选择日期":value,delegate{
            if(required)value=(string)b.Content;
            var date=value==""?(DateTime?)null:Item.Parse(value);
            var cal=new Calendar{
                FirstDayOfWeek=DayOfWeek.Monday,DisplayDate=date??DateTime.Today,SelectedDate=date,
                DisplayDateEnd=allowFuture?(DateTime?)null:DateTime.Today
            };
            var pop=new Popup{PlacementTarget=b,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
            Action<string> set=s=>{value=s;b.Content=s==""?"选择日期":s;pop.IsOpen=false;change(s);};
            cal.SelectedDatesChanged+=delegate{if(cal.SelectedDate!=null)set(Item.Day(cal.SelectedDate.Value));};
            var row=Row(Btn("今天",()=>set(Item.Day(DateTime.Today)),red));
            if(allowFuture)row.Children.Add(Btn("明天",()=>set(Item.Day(DateTime.Today.AddDays(1))),red));
            if(!required)row.Children.Add(Btn("清空",()=>set(""),muted));
            pop.Child=Box(Col(cal,row),card,6,8,true);pop.IsOpen=true;
        },ink,card,"选择日期，留空为无限期",f-1);
        b.BorderBrush=line;b.Height=32;return b;
    }
}
