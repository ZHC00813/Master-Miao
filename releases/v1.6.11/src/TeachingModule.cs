using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SWBodyOrganizer;

internal sealed class TeachingModule : IWorkspaceModule {
    readonly UserControl view=new UserControl{Dock=DockStyle.Fill};
    readonly WebView2 browser=new WebView2{Dock=DockStyle.Fill};
    readonly Label status=new Label{Dock=DockStyle.Fill,TextAlign=System.Drawing.ContentAlignment.MiddleCenter,Text="正在加载示教工作台…"};
    readonly Desktop host;
    bool initializing,focusStart;
    public TeachingModule(Desktop desktop){
        host=desktop;
        view.Controls.Add(browser);view.Controls.Add(status);
        view.VisibleChanged+=(s,e)=>{if(view.Visible&&view.FindForm()!=null)Initialize();};
        view.HandleCreated+=(s,e)=>view.BeginInvoke((Action)Initialize);
        status.Click+=(s,e)=>Initialize();
        host.WorkbenchRequested+=OnRequest;
    }
    void OnRequest(bool start){
        if(!start)return;
        focusStart=true;
        if(view.IsHandleCreated&&!view.IsDisposed)view.BeginInvoke((Action)FocusStart);
    }
    async void FocusStart(){
        if(!focusStart||view.IsDisposed||browser.CoreWebView2==null||browser.Source==null)return;
        try{
            browser.Focus();
            if(await browser.ExecuteScriptAsync("typeof startFromShortcut==='function'")!="true"||!focusStart)return;
            focusStart=false;
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Runtime.evaluate","{\"expression\":\"startFromShortcut()\",\"userGesture\":true}");
        }catch(InvalidOperationException){}
    }
    async void Initialize(){
        if(initializing||view.IsDisposed||browser.CoreWebView2!=null)return;
        initializing=true;
        try{
            var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MasterMiao","TeachingPreview","WebView");
            var env=await CoreWebView2Environment.CreateAsync(null,folder);
            if(view.IsDisposed)return;
            await browser.EnsureCoreWebView2Async(env);
            var core=browser.CoreWebView2;
            core.ProcessFailed+=(sender,args)=>host.CancelTracking();
            foreach(string path in new[]{"/v1/tools/asr","/v1/chat/completions"})
                core.AddWebResourceRequestedFilter("https://api.deepseek.com"+path,CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(sender,args)=>{
                var request=args.Request;
                if(core.Source!=host.WorkbenchUrl || request.Method!="POST")return;
                if(request.Uri!="https://api.deepseek.com/v1/tools/asr" && request.Uri!="https://api.deepseek.com/v1/chat/completions")return;
                try{
                    var provider=typeof(SWBodyOrganizer.ModuleRegistry).Assembly.GetType("SWBodyOrganizer.AssistantKeys",true);
                    string key=(string)provider.GetMethod("Current").Invoke(null,null);
                    if(string.IsNullOrWhiteSpace(key))throw new InvalidOperationException();
                    request.Headers.SetHeader("Authorization","Bearer "+key.Trim());
                }catch(Exception){
                    args.Response=env.CreateWebResourceResponse(new MemoryStream(),428,"Assistant key unavailable","Access-Control-Allow-Origin: "+new Uri(host.WorkbenchUrl).GetLeftPart(UriPartial.Authority));
                }
            };
            core.WebMessageReceived+=async (sender,args)=>{
                if(args.Source!=host.WorkbenchUrl||args.TryGetWebMessageAsString()!="print-handoff")return;
                try{using(var stream=await core.PrintToPdfStreamAsync(null))using(var data=new MemoryStream()){
                    await stream.CopyToAsync(data);
                    core.PostWebMessageAsString("pdf:"+Convert.ToBase64String(data.ToArray()));
                }}catch(Exception){core.PostWebMessageAsString("pdf-error");}
            };
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.NavigationStarting+=(s,e)=>{if(e.Uri!=host.WorkbenchUrl)e.Cancel=true;};
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            core.DownloadStarting+=(s,e)=>{
                using(var dlg=new SaveFileDialog{FileName=Path.GetFileName(e.ResultFilePath),OverwritePrompt=true}){
                    e.Handled=true;
                    if(dlg.ShowDialog(view)!=DialogResult.OK){e.Cancel=true;return;}
                    string file=dlg.FileName;bool replaced=File.Exists(file);e.ResultFilePath=file;
                    var op=e.DownloadOperation;
                    EventHandler<object> completed=null;
                    completed=async (source,eventArgs)=>{
                        if(op.State==CoreWebView2DownloadState.InProgress)return;
                        op.StateChanged-=completed;
                        if(op.State!=CoreWebView2DownloadState.Completed)return;
                        try{await DesktopExport.Notify(file,replaced);}catch(System.Runtime.InteropServices.COMException){}catch(System.Reflection.TargetInvocationException){}
                    };
                    op.StateChanged+=completed;
                }
            };
            core.NavigationCompleted+=(s,e)=>{status.Visible=!e.IsSuccess;if(!e.IsSuccess){status.Text="示教工作台加载失败，点击重试";}else FocusStart();};
            core.Navigate(host.WorkbenchUrl);
        }catch(Exception ex){if(!view.IsDisposed){status.Visible=true;status.Text="示教工作台加载失败，点击重试\n"+ex.GetBaseException().Message;}}
        finally{initializing=false;}
    }
    public string Id{get{return "teaching";}}public string Title{get{return "人在回路";}}
    public Control View{get{return view;}}public bool IsBusy{get{return host.TeachingActive;}}
    public bool CanClose(){return !host.TeachingActive||MessageBox.Show(view,"示教仍在进行。关闭程序将丢失未导出的录制，确定关闭？","人在回路",MessageBoxButtons.YesNo)==DialogResult.Yes;}
    public void Dispose(){host.CancelTracking();host.WorkbenchRequested-=OnRequest;view.Dispose();}
}
