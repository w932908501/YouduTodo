using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public class Item {
    public string Title="", Start=Day(DateTime.Today), Due="", Time="", Place="", Note="", Category="工作";
    public bool Done, Pin, Fold;
    public int Repeat, Lead, Anchor, Weekdays;
    public List<string> Files=new List<string>();
    public List<Item> Subs=new List<Item>();
    public Item NewSub(string title=""){
        return new Item{Title=title,Category=Category,Start=Start,Due=Due,Time=Time};
    }
    public void SyncSubtaskDates(Item previous){
        bool startChanged=Start!=previous.Start;
        bool deadlineChanged=Due!=previous.Due||Time!=previous.Time;
        if(!startChanged&&!deadlineChanged)return;

        foreach(var sub in Subs){
            if(startChanged)sub.Start=Start;
            if(deadlineChanged){
                sub.Due=Due;
                sub.Time=Time;
            }
            if(sub.Due!=""&&String.CompareOrdinal(sub.Start,sub.Due)>0){
                if(deadlineChanged)sub.Start=sub.Due;
                else sub.Due=sub.Start;
            }
        }
    }
    public static IEnumerable<string> Lines(string text){
        return text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Select(s=>s.Trim()).Where(s=>s.Length>0);
    }
    public IEnumerable<Item> SplitSubs(){
        foreach(var title in Lines(Title)){
            var child=(Item)MemberwiseClone();
            child.Title=title;
            child.Files=new List<string>(Files);
            child.Subs=new List<Item>();
            yield return child;
        }
    }
    public static string Day(DateTime d){return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    public static DateTime Parse(string s){return DateTime.ParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture);}
    public DateTime End(){return Due=="" ? DateTime.MaxValue : Parse(Due).Add(Time=="" ? new TimeSpan(23,59,59):TimeSpan.ParseExact(Time,@"hh\:mm",CultureInfo.InvariantCulture));}
    public bool Visible(){return Done || Repeat==0 || Parse(Due).AddDays(-Lead)<=DateTime.Today;}
    public bool Late(){return !Done && DateTime.Now>End();}
    public DateTime NextDate(){
        DateTime d=Parse(Due);
        if(Repeat==1) {
            int mask=Weekdays==0 ? 1<<(int)d.DayOfWeek : Weekdays;
            do {d=d.AddDays(1);} while((mask & (1<<(int)d.DayOfWeek))==0);
            return d;
        }
        var m=d.AddMonths(Repeat==2 ? 1:12);
        return new DateTime(m.Year,m.Month,Math.Min(Anchor>0 ? Anchor:d.Day,DateTime.DaysInMonth(m.Year,m.Month)));
    }
    public Item Next(){
        Item n=Store.Clone(this);
        DateTime next=NextDate();
        var shift=next-Parse(Due);
        n.Done=n.Fold=false;
        n.Due=Day(next);
        n.Start=Day(next.AddDays(-Lead));
        foreach(var s in n.Subs){
            s.Done=false;
            s.Start=Day(Parse(s.Start)+shift);
            if(s.Due!="")s.Due=Day(Parse(s.Due)+shift);
        }
        return n;
    }
    public void Validate(bool child){
        if(String.IsNullOrWhiteSpace(Title)||Note==null||Place==null||Category==null||Files==null||Subs==null||
           Repeat<0||Repeat>3||Lead<0||Lead>365||Anchor<0||Anchor>31||Weekdays<0||Weekdays>127||
           (child&&(Subs.Count>0||Repeat!=0))||(Due==""&&(Time!=""||Repeat!=0)))throw new InvalidDataException("事项内容或循环规则无效");
        if(Parse(Start).Year<1800||Parse(Start).Year>9900|| (Due!=""&&(End().Year<1800||End().Year>9900)))throw new InvalidDataException("日期超出范围");
        foreach(var f in Files) if(String.IsNullOrWhiteSpace(f)||Path.GetFileName(f)!=f||f.IndexOfAny(Path.GetInvalidFileNameChars())>=0||f.Length<34||f[32]!='_')throw new InvalidDataException("附件名无效");
        foreach(var s in Subs)s.Validate(true);
    }
}
public class State {
    public const int Pine=8, Starry=9;
    public int Version=1, Theme=Pine, Size=1, Width=396;
    public int ChartHeight, PanelHeight;
    public int FloatingX, FloatingY;
    public int DockOffset;
    public bool TopDock;
    public string MonitorName="";
    public bool Floating, HideChartSubtasks;
    public bool Left, Fixed=true, Month, SingleWeek=true, Chart=true, Ocr;
    public int WalkMinutes=30, WaterMinutes=90;
    public bool HealthEnabled=true;
    public List<Item> Items=new List<Item>();
    public void Advance(){
        foreach(var t in Items.Where(x=>x.Repeat!=0).ToArray()){
            var cur=t;
            // Keep one next occurrence. An overdue item never blocks a new one.
            while(cur.Done || cur.NextDate().AddDays(-cur.Lead)<=DateTime.Today){
                var n=cur.Next();
                cur.Repeat=0;
                Items.Insert(0,n);
                cur=n;
                if(cur.NextDate().AddDays(-cur.Lead)<DateTime.Today.AddDays(-31)){
                    // Skip stale intermediate periods after long absences.
                    while(cur.NextDate().AddDays(-cur.Lead)<DateTime.Today) {
                        var later=cur.Next();
                        Items[0]=cur=later;
                    }
                }
            }
        }
    }
}
public class Store {
#if SELFTEST
    static readonly string DefaultDir=Path.GetFullPath("test-data");
    static readonly string LocationFile=Path.GetFullPath("data-folder.txt");
#else
    static readonly string LocalData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string DefaultDir=Path.Combine(LocalData,"YouduTodo");
    static readonly string LocationFile=Path.Combine(LocalData,"YouduTodo.data-folder.txt");
#endif
    static string directory=DefaultDir;
    public static string Dir { get { return directory; } }
    public static string Data { get { return Path.Combine(Dir,"tasks.json"); } }
    public static string Folder { get { return Path.Combine(Dir,"files"); } }

    internal static void InitializeDirectory(){
        if(!File.Exists(LocationFile)){
            directory=DefaultDir;
            PrepareDirectory(DefaultDir);
            return;
        }
        directory=Path.GetFullPath(File.ReadAllText(LocationFile));
        if(!File.Exists(Data))throw new IOException("无法打开已选的数据目录，请确认该目录可访问，且其中有 tasks.json。");
    }

    internal static void ChangeDirectory(string destination,State state){
        destination=Path.GetFullPath(destination);
        if(String.Equals(destination.TrimEnd('\\'),Dir.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return;
        string[] names={"tasks.json","tasks.json.bak","files"};
        if(names.Select(name=>Path.Combine(destination,name)).Any(path=>File.Exists(path)||Directory.Exists(path)))
            throw new IOException("所选文件夹已有同名数据或附件目录。请另选一个文件夹，或在其中新建文件夹。");

        string staging=Path.Combine(destination,"."+Path.GetRandomFileName().Substring(0,8));
        Directory.CreateDirectory(staging);
        var published=new List<string>();
        try{
            CopyProfile(Dir,staging,false);
            File.WriteAllText(Path.Combine(staging,"tasks.json"),Json().Serialize(state));
            foreach(string name in names){
                string source=Path.Combine(staging,name),target=Path.Combine(destination,name);
                if(Directory.Exists(source))Directory.Move(source,target);
                else if(File.Exists(source))File.Move(source,target);
                else continue;
                published.Add(name);
            }
            WriteAtomically(LocationFile,destination,null);
            directory=destination;
        }catch{
            foreach(string name in published){
                string target=Path.Combine(destination,name),source=Path.Combine(staging,name);
                if(Directory.Exists(target))Directory.Move(target,source);
                else if(File.Exists(target))File.Move(target,source);
            }
            throw;
        }finally{
            if(Directory.Exists(staging))Directory.Delete(staging,true);
        }
    }

    internal static void PrepareDirectory(string destination){
        destination=Path.GetFullPath(destination);
        if(Directory.Exists(destination))return;

        string parent=Path.GetDirectoryName(destination);
        // Read this folder only to migrate profiles saved before the app was renamed.
        string legacy=Path.Combine(parent,"LycheeEdge");
        if(!Directory.Exists(legacy)){
            Directory.CreateDirectory(destination);
            return;
        }

        // Keep the sibling directory short so attachments do not exceed the Windows path limit.
        string staging=Path.Combine(parent,"."+Path.GetRandomFileName().Substring(0,8));
        Directory.CreateDirectory(staging);
        try{
            CopyProfile(legacy,staging,true);
            // Publish the directory only after all files have been copied.
            Directory.Move(staging,destination);
        }finally{
            if(Directory.Exists(staging))Directory.Delete(staging,true);
        }
    }
    static void CopyProfile(string origin,string destination,bool includeCurrent){
        foreach(string source in Directory.EnumerateFiles(origin)){
            string name=Path.GetFileName(source);
            if(String.Equals(name,"tasks.json.bak",StringComparison.OrdinalIgnoreCase)||
                (includeCurrent&&String.Equals(name,"tasks.json",StringComparison.OrdinalIgnoreCase)))
                File.Copy(source,Path.Combine(destination,name));
        }
        string attachments=Path.Combine(origin,"files");
        if(!Directory.Exists(attachments))return;
        string copiedFiles=Directory.CreateDirectory(Path.Combine(destination,"files")).FullName;
        foreach(string source in Directory.EnumerateFiles(attachments))
            File.Copy(source,Path.Combine(copiedFiles,Path.GetFileName(source)));
    }
    static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue};}
    public static Item Clone(Item t){return Json().Deserialize<Item>(Json().Serialize(t));}
    public static State Load(string file){
        var raw=File.ReadAllText(file);
        if(!raw.Contains("\"Items\"")||!raw.Contains("\"Version\""))throw new InvalidDataException("请选择本工具导出的 JSON 数据。");
        var s=Json().Deserialize<State>(raw);
        if(s==null||s.Items==null||s.Version!=1||s.Theme<0||s.Theme>State.Starry||s.Size<0||s.Size>3||s.Width<350||s.Width>650)throw new InvalidDataException("数据版本或设置无效");
        if(s.Theme==1)s.Theme=0;
        if(s.Theme==2)s.Theme=State.Pine;
        if(s.Theme==5)s.Theme=7;
        foreach(var t in s.Items)t.Validate(false);
        return s;
    }
    public static void Save(State s,string file){
        WriteAtomically(file,Json().Serialize(s),file+".bak");
    }
    static void WriteAtomically(string file,string content,string backup){
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,content);
            if(File.Exists(file))File.Replace(tmp,file,backup);
            else File.Move(tmp,file);
        }finally{
            if(File.Exists(tmp))File.Delete(tmp);
        }
    }
    public static string Attach(string path){
        Directory.CreateDirectory(Folder);
        var key=Guid.NewGuid().ToString("N")+"_"+Path.GetFileName(path);
        File.Copy(path,Path.Combine(Folder,key));
        return key;
    }
}
