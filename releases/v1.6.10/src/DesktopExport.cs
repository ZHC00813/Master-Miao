using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal static class DesktopExport {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern void SHChangeNotify(int change,uint flags,string path,IntPtr unused);
    [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider { [PreserveSig]int QueryService(ref Guid service,ref Guid iid,out IntPtr result); }
    delegate int GetView(IntPtr self,out IntPtr view);
    delegate int Refresh(IntPtr self);
    delegate int Count(IntPtr self,uint flags,out int count);
    delegate int Item(IntPtr self,int index,out IntPtr id);
    [DllImport("shell32.dll")]static extern int SHGetNameFromIDList(IntPtr id,uint mode,out IntPtr name);
    static T Method<T>(IntPtr self,int slot){return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),slot*IntPtr.Size),typeof(T));}
    static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    static bool CheckView(string path,bool refresh){
        object shell=null,windows=null,desktop=null;IntPtr browser=IntPtr.Zero,view=IntPtr.Zero,folder=IntPtr.Zero;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            windows=shell.GetType().InvokeMember("Windows",BindingFlags.InvokeMethod,null,shell,null);
            var args=new object[]{0,null,8,0,1};var mods=new ParameterModifier(5);mods[3]=true;
            desktop=windows.GetType().InvokeMember("FindWindowSW",BindingFlags.InvokeMethod,null,windows,args,new[]{mods},null,null);
            Guid service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=new Guid("000214E2-0000-0000-C000-000000000046"),fid=new Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE");
            if(desktop==null||((IServiceProvider)desktop).QueryService(ref service,ref iid,out browser)!=0)return false;
            if(Method<GetView>(browser,15)(browser,out view)!=0)return false;
            if(refresh)Method<Refresh>(view,8)(view);
            if(Marshal.QueryInterface(view,ref fid,out folder)!=0)return false;
            int count;if(Method<Count>(folder,7)(folder,2,out count)!=0)return false;
            for(int i=0;i<count;i++){
                IntPtr id;if(Method<Item>(folder,6)(folder,i,out id)!=0)continue;
                try{IntPtr name;if(SHGetNameFromIDList(id,0x80018001,out name)==0){
                    try{if(string.Equals(Path.GetFileName(Marshal.PtrToStringUni(name)),Path.GetFileName(path),StringComparison.OrdinalIgnoreCase))return true;}finally{Marshal.FreeCoTaskMem(name);}
                }}finally{Marshal.FreeCoTaskMem(id);}
            }
            return false;
        }finally{if(folder!=IntPtr.Zero)Marshal.Release(folder);if(view!=IntPtr.Zero)Marshal.Release(view);if(browser!=IntPtr.Zero)Marshal.Release(browser);Release(desktop);Release(windows);Release(shell);}
    }
    public static async Task<bool> Notify(string path,bool replaced){
        string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(!File.Exists(path)||!string.Equals(Path.GetDirectoryName(path),desktop,StringComparison.OrdinalIgnoreCase))return false;
        SHChangeNotify(replaced?0x2000:2,0x2005,path,IntPtr.Zero);
        SHChangeNotify(0x1000,0x2005,desktop,IntPtr.Zero);
        for(int i=0;i<4;i++){
            await Task.Delay(i==0?80:200);
            if(CheckView(path,i==1))return true;
        }
        return false;
    }
}
