using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

partial class Editor {
    static Task<T> Complete<T>(Windows.Foundation.IAsyncOperation<T> operation){
        var pending=new TaskCompletionSource<T>();
        operation.Completed+=(op,status)=>{
            try{pending.TrySetResult(op.GetResults());}
            catch(Exception ex){pending.TrySetException(ex);}
            finally{op.Close();}
        };
        return pending.Task;
    }
    static async Task<InMemoryRandomAccessStream> PngStream(Bitmap bitmap){
        byte[] bytes;using(var ms=new MemoryStream()){bitmap.Save(ms,ImageFormat.Png);bytes=ms.ToArray();}
        var stream=new InMemoryRandomAccessStream();
        using(var writer=new DataWriter(stream)){writer.WriteBytes(bytes);await Complete<uint>(writer.StoreAsync());writer.DetachStream();}
        stream.Seek(0);return stream;
    }
    internal static async Task<string> ExtractText(Bitmap image){
        var engine=OcrEngine.TryCreateFromUserProfileLanguages();if(engine==null)throw new InvalidOperationException("请在 Windows 语言设置中安装文字识别语言包。");
        using(var stream=await PngStream(image)){
            var decoder=await Complete<BitmapDecoder>(BitmapDecoder.CreateAsync(stream));
            using(var software=await Complete<SoftwareBitmap>(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore))){
                var result=await Complete<OcrResult>(engine.RecognizeAsync(software));
                var text=new System.Text.StringBuilder();foreach(var line in result.Lines)text.AppendLine(line.Text);
                return text.ToString().Trim();
            }
        }
    }
    async Task ReadText(){
        if(processing)return;processing=true;bar.Enabled=false;
        try{using(var image=RenderSelection()){string text=await ExtractText(image);if(!IsDisposed)ShowText("提取文字",text.Length==0?"未识别到文字":text);}}
        catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.GetBaseException().Message);}
        finally{processing=false;if(!IsDisposed)bar.Enabled=true;}
    }
    void ShowText(string title,string text){
        using(var dialog=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,Size=new Size(480,360),TopMost=true}){
            var output=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=text.Replace("\r\n","\n").Replace("\n",Environment.NewLine)};
            var copy=new Button{Text="复制文字",Dock=DockStyle.Bottom};copy.Click+=(s,e)=>System.Windows.Forms.Clipboard.SetText(text);
            dialog.Controls.Add(output);dialog.Controls.Add(copy);dialog.ShowDialog(this);
        }
    }
    [ComImport,Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShareInterop{IntPtr GetForWindow(IntPtr hwnd,ref Guid iid);void ShowShareUIForWindow(IntPtr hwnd);}
    DataTransferManager shareManager;InMemoryRandomAccessStream shareStream;
    async Task Share(){
        try{
            if(shareManager==null){var factory=(IShareInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(DataTransferManager));
                var iid=new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");var ptr=factory.GetForWindow(Handle,ref iid);
                try{shareManager=(DataTransferManager)Marshal.GetObjectForIUnknown(ptr);}finally{Marshal.Release(ptr);}
                shareManager.DataRequested+=ProvideShare;
                FormClosed+=(s,e)=>{shareManager.DataRequested-=ProvideShare;if(shareStream!=null)shareStream.Dispose();};
            }
            using(var bitmap=RenderSelection()){var stream=await PngStream(bitmap);if(IsDisposed){stream.Dispose();return;}if(shareStream!=null)shareStream.Dispose();shareStream=stream;}
            ((IShareInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(DataTransferManager))).ShowShareUIForWindow(Handle);
        }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,"打开系统分享失败："+ex.GetBaseException().Message);}
    }
    void ProvideShare(DataTransferManager sender,DataRequestedEventArgs args){
        args.Request.Data.Properties.Title="喵师傅 · 示教截图";
        args.Request.Data.SetBitmap(RandomAccessStreamReference.CreateFromStream(shareStream));
    }
}
