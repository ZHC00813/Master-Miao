using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Desktop {
    delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public Point point; public int data, flags, time; public UIntPtr extra; }
    [DllImport("user32",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int kind,MouseProc callback,IntPtr module,uint thread);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string module);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder title,int capacity);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    readonly Dictionary<string,string> teachingFiles=new Dictionary<string,string>();
    readonly List<object> actions=new List<object>();
    readonly Stopwatch teachingClock=new Stopwatch();
    MouseProc mouseProc;
    IntPtr mouseHook;
    Timer documentTimer;
    long lastMove;
    string lastTitle,lastDocument;

    Rectangle SharedArea(){
        if(sharedScreen!=null){
            foreach(var screen in Screen.AllScreens)if(screen.DeviceName==sharedScreen)return screen.Bounds;
        }else if(IsWindowVisible(sharedWindow)&&!IsIconic(sharedWindow)){
            RECT r;
            if(DwmGetWindowAttribute(sharedWindow,9,out r,16)==0||GetWindowRect(sharedWindow,out r))return Rect(r);
        }
        return Rectangle.Empty;
    }
    string StartTracking(){
        CancelTracking();paused=false;actions.Clear();teachingFiles.Clear();lastTitle=lastDocument=null;lastMove=-100;
        if(SharedArea().IsEmpty)return "共享区域不可用";
        mouseProc=OnTeachingMouse;
        mouseHook=SetWindowsHookEx(14,mouseProc,GetModuleHandle(null),0);
        if(mouseHook==IntPtr.Zero)return "鼠标记录启动失败";
        teachingClock.Restart();
        documentTimer=new Timer{Interval=450};
        documentTimer.Tick+=(s,e)=>ObserveDocument();
        documentTimer.Start();
        return "ok";
    }
    internal void CancelTracking(){
        if(mouseHook!=IntPtr.Zero){UnhookWindowsHookEx(mouseHook);mouseHook=IntPtr.Zero;}
        if(documentTimer!=null){documentTimer.Dispose();documentTimer=null;}
        teachingClock.Stop();
    }
    string StopTracking(){
        CancelTracking();
        return new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(actions);
    }
    IntPtr OnTeachingMouse(int code,IntPtr message,IntPtr data){
        if(code>=0 && !paused && teachingClock.IsRunning){
            int m=message.ToInt32();long ms=teachingClock.ElapsedMilliseconds;
            if(m!=0x200||ms-lastMove>=120){
                var input=(MouseInput)Marshal.PtrToStructure(data,typeof(MouseInput));
                var area=SharedArea();
                if(area.Contains(input.point)&&(sharedScreen!=null||GetAncestor(WindowFromPoint(input.point),2)==sharedWindow)){
                    string kind=null;
                    switch(m){
                        case 0x200:kind="move";lastMove=ms;break;
                        case 0x201:kind="left-down";break;case 0x202:kind="left-up";break;
                        case 0x204:kind="right-down";break;case 0x205:kind="right-up";break;
                        case 0x207:kind="middle-down";break;case 0x208:kind="middle-up";break;
                        case 0x20a:kind="wheel";break;case 0x20e:kind="horizontal-wheel";break;
                        case 0x20b:kind="extra-down";break;case 0x20c:kind="extra-up";break;
                    }
                    if(kind!=null)actions.Add(new {ms,kind,x=input.point.X-area.Left,y=input.point.Y-area.Top,width=area.Width,height=area.Height,detail=input.data>>16});
                }
            }
        }
        return CallNextHookEx(mouseHook,code,message,data);
    }
    void ObserveDocument(){
        if(paused||!teachingClock.IsRunning)return;
        var window=GetForegroundWindow();RECT r;
        if(sharedWindow!=IntPtr.Zero?window!=sharedWindow:!GetWindowRect(window,out r)||!SharedArea().IntersectsWith(Rect(r)))return;
        var text=new StringBuilder(1024);GetWindowText(window,text,text.Capacity);
        string title=text.ToString();long ms=teachingClock.ElapsedMilliseconds;
        if(title.Length==0)return;
        if(title!=lastTitle){actions.Add(new {ms,kind="window",title});lastTitle=title;}
        int pid;GetWindowThreadProcessId(window,out pid);
        try{
            string name;
            using(var process=Process.GetProcessById(pid))name=process.ProcessName.ToUpperInvariant();
            string progId=name=="SLDWORKS"?"SldWorks.Application":name=="WINWORD"?"Word.Application":name=="EXCEL"?"Excel.Application":name=="POWERPNT"?"PowerPoint.Application":null;
            if(progId==null){lastDocument=null;return;}
            object app=null,doc=null;
            try{
                app=Marshal.GetActiveObject(progId);
                dynamic active=app;
                if(name=="SLDWORKS"){
                    if((int)active.GetProcessID()!=pid)return;
                    doc=active.ActiveDoc;
                }else{
                    int owner;
                    int handle=name=="WINWORD"?(int)active.ActiveWindow.Hwnd:(int)active.HWND;
                    GetWindowThreadProcessId(new IntPtr(handle),out owner);
                    if(owner!=pid)return;
                    if(name=="EXCEL")doc=active.ActiveWorkbook;
                    else if(name=="POWERPNT")doc=active.ActivePresentation;
                    else doc=active.ActiveDocument;
                }
                if(doc==null){lastDocument=null;return;}
                string path=name=="SLDWORKS"?(string)((dynamic)doc).GetPathName():(string)((dynamic)doc).FullName;
                if(paused||!teachingClock.IsRunning||string.IsNullOrEmpty(path)||!File.Exists(path)||string.Equals(lastDocument,path,StringComparison.OrdinalIgnoreCase))return;
                lastDocument=path;
                string id=null;
                foreach(var pair in teachingFiles)if(string.Equals(pair.Value,path,StringComparison.OrdinalIgnoreCase)){id=pair.Key;break;}
                if(id==null){id=Guid.NewGuid().ToString("N");teachingFiles.Add(id,path);}
                actions.Add(new {ms,kind="file",title=Path.GetFileName(path),id});
            }finally{
                if(doc!=null&&Marshal.IsComObject(doc))Marshal.ReleaseComObject(doc);
                if(app!=null&&Marshal.IsComObject(app))Marshal.ReleaseComObject(app);
            }
        }catch(COMException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){}
    }
}

