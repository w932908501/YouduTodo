using System;
using System.Collections.Generic;
using System.Linq;

public class WorkSession {
    public string ItemId="", Title="", ParentTitle="";
    public long StartedUtc, EndedUtc, PlannedEndUtc;
    public bool IsValid(bool active){
        return !String.IsNullOrWhiteSpace(ItemId)&&!String.IsNullOrWhiteSpace(Title)&&ParentTitle!=null&&
            StartedUtc>0&&StartedUtc<=DateTime.MaxValue.Ticks&&
            (PlannedEndUtc==0||PlannedEndUtc>StartedUtc&&PlannedEndUtc<=DateTime.MaxValue.Ticks)&&
            (active?EndedUtc==0:EndedUtc>StartedUtc&&EndedUtc<=DateTime.MaxValue.Ticks);
    }
}

public class WorkLog {
    const long MinimumDuration=TimeSpan.TicksPerMinute;
    public List<WorkSession> History=new List<WorkSession>();
    public WorkSession Active;

    public bool IsValid(){
        return History!=null&&History.All(s=>s!=null&&s.IsValid(false))&&(Active==null||Active.IsValid(true));
    }
    public bool IsRunning(Item item){
        return Active!=null&&Active.ItemId==item.TimerId;
    }
    public void Start(Item item,Item parent,long now,long plannedEnd=0){
        Stop(now);
        if(String.IsNullOrEmpty(item.TimerId))item.TimerId=Guid.NewGuid().ToString("N");
        Active=new WorkSession{ItemId=item.TimerId,Title=item.Title,ParentTitle=parent==null?"":parent.Title,
            StartedUtc=now,PlannedEndUtc=plannedEnd};
    }
    public bool Stop(long now){
        if(Active==null)return false;
        if(Active.PlannedEndUtc>0)now=Math.Min(now,Active.PlannedEndUtc);
        if(now-Active.StartedUtc>=MinimumDuration){
            Active.EndedUtc=now;
            History.Add(Active);
        }
        Active=null;
        return true;
    }
    internal IEnumerable<WorkSlice> OnDay(DateTime date,long now){
        long start=date.Date.ToUniversalTime().Ticks;
        long end=date.Date.AddDays(1).ToUniversalTime().Ticks;
        var sessions=Active==null?History:History.Concat(new[]{Active});
        foreach(var session in sessions.OrderBy(entry=>entry.StartedUtc)){
            long sessionEnd=session.EndedUtc==0?now:session.EndedUtc;
            // Apply the minimum before clipping the session to a date or time of day.
            if(sessionEnd-session.StartedUtc<MinimumDuration)continue;
            long from=Math.Max(start,session.StartedUtc);
            long to=Math.Min(end,sessionEnd);
            bool running=session.EndedUtc==0&&session.StartedUtc<end&&sessionEnd>=start&&sessionEnd<end;
            if(to<=from&&!running)continue;
            yield return new WorkSlice{
                Session=session,FromUtc=from,ToUtc=Math.Max(from,to),Running=running,EndsAtMidnight=to==end
            };
        }
    }
}

internal class WorkSlice {
    public WorkSession Session;
    public long FromUtc, ToUtc;
    public bool Running, EndsAtMidnight;
    public long Duration {get{return ToUtc-FromUtc;}}

    public IEnumerable<WorkSlice> SplitAt(long boundary){
        if(FromUtc<boundary&&(ToUtc>boundary||Running&&ToUtc==boundary)){
            yield return new WorkSlice{Session=Session,FromUtc=FromUtc,ToUtc=boundary};
            yield return new WorkSlice{Session=Session,FromUtc=boundary,ToUtc=ToUtc,
                Running=Running,EndsAtMidnight=EndsAtMidnight};
        }else yield return this;
    }
}
