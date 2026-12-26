using System;
using System.Drawing;

namespace Yiban
{
    internal static class SessionAge {
        internal static bool Usable(DateTime launched,DateTime latestFile){
            return latestFile.Year>=2010 && launched>=latestFile;
        }
    }
    internal sealed class WindowStamp {
        internal readonly IntPtr Handle;
        internal readonly uint Owner,Dpi;
        internal readonly Rectangle Area;
        internal WindowStamp(IntPtr h,uint pid,Rectangle area,uint dpi){Handle=h;Owner=pid;Area=area;Dpi=dpi;}
        internal bool Same(WindowStamp next){
            return next!=null && Handle!=IntPtr.Zero && Handle==next.Handle && Owner>0 && Owner==next.Owner &&
                Dpi>=72 && Dpi<=480 && Dpi==next.Dpi && Area==next.Area;
        }
    }
    // A late, stale or out-of-order scan can never repaint the previous window.
    internal sealed class FrameGuard {
        long epoch;
        WindowStamp current;
        long observed;
        internal const int Deadline=1150;
        internal void Drop(){epoch++;current=null;observed=0;}
        internal long Next(){return epoch;}
        internal bool Commit(long generation,WindowStamp before,WindowStamp after,long started,long now){
            if(generation!=epoch || before==null || !before.Same(after) || now<started || now-started>Deadline)return false;
            current=after;observed=started;
            return true;
        }
        internal bool Fresh(WindowStamp active,long now){
            return current!=null && current.Same(active) && now>=observed && now-observed<=Deadline;
        }
    }
}
