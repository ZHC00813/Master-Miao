using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Editor {
    [StructLayout(LayoutKind.Sequential)]struct WinRect{public int L,T,R,B;}
    delegate bool VisitWindow(IntPtr h,IntPtr unused);
    [DllImport("user32")]static extern bool EnumWindows(VisitWindow callback,IntPtr unused);
    [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")]static extern bool IsIconic(IntPtr h);
    [DllImport("dwmapi")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out WinRect r,int len);
    [DllImport("dwmapi",EntryPoint="DwmGetWindowAttribute")]static extern int GetCloaked(IntPtr h,int attr,out int flags,int len);
    // Window positions belong to the frozen desktop. Cache them in z-order.
    System.Collections.Generic.List<Rectangle> windows;
    Rectangle HoverBox(Point client){
        var screenPoint=PointToScreen(client);Rectangle found=ClientRectangle;
        if(windows==null){
        windows=new System.Collections.Generic.List<Rectangle>();
        EnumWindows((h,unused)=>{
            if(h==Handle||!IsWindowVisible(h)||IsIconic(h))return true;
            int flags;if(GetCloaked(h,14,out flags,4)==0&&flags!=0)return true;
            WinRect r;if(DwmGetWindowAttribute(h,9,out r,16)!=0)return true;
            var box=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
            if(box.IntersectsWith(Bounds))windows.Add(box);
            return true;
        },IntPtr.Zero);
        }
        foreach(var box in windows)if(box.Contains(screenPoint)){
            found=Rectangle.Intersect(ClientRectangle,RectangleToClient(box));break;
        }
        return Box(Pixel(found.Location),Pixel(new Point(found.Right-1,found.Bottom-1)));
    }
    Rectangle LoupeBounds(Point p){
        int x=p.X*ClientSize.Width/frame.Width+18,y=p.Y*ClientSize.Height/frame.Height+18;
        if(x+108>ClientSize.Width)x-=136;
        if(y+98>ClientSize.Height)y-=122;
        return new Rectangle(Math.Max(0,x)-2,Math.Max(0,y)-2,112,102);
    }
    void SelectionDelta(Rectangle old,Rectangle next){
        if(old==next)return;
        if(frame.Size!=ClientSize||old.IsEmpty||next.IsEmpty){Invalidate();return;}
        // Only the moving edges, changed shading and size label need repainting.
        if(old.Left!=next.Left)DirtyVertical(old.Left,next.Left,old,next);
        if(old.Right!=next.Right)DirtyVertical(old.Right,next.Right,old,next);
        if(old.Top!=next.Top)DirtyHorizontal(old.Top,next.Top,old,next);
        if(old.Bottom!=next.Bottom)DirtyHorizontal(old.Bottom,next.Bottom,old,next);
        Invalidate(new Rectangle(old.Left-2,Math.Max(0,old.Top-25),200,32));
        Invalidate(new Rectangle(next.Left-2,Math.Max(0,next.Top-25),200,32));
    }
    void DirtyVertical(int x,int y,Rectangle a,Rectangle b){
        Invalidate(Rectangle.FromLTRB(Math.Min(x,y)-4,Math.Min(a.Top,b.Top)-4,Math.Max(x,y)+5,Math.Max(a.Bottom,b.Bottom)+5));
    }
    void DirtyHorizontal(int x,int y,Rectangle a,Rectangle b){
        Invalidate(Rectangle.FromLTRB(Math.Min(a.Left,b.Left)-4,Math.Min(x,y)-4,Math.Max(a.Right,b.Right)+5,Math.Max(x,y)+5));
    }
    void DrawDimensions(Graphics g){
        var state=g.Save();g.ResetTransform();
        var label=selection.Width+" × "+selection.Height+" px";
        var loc=new Point(Math.Max(0,selection.Left*ClientSize.Width/frame.Width),Math.Max(0,selection.Top*ClientSize.Height/frame.Height-22));
        TextRenderer.DrawText(g,label,SystemFonts.MessageBoxFont,loc,Color.White,Color.FromArgb(45,51,60));g.Restore(state);
    }
    void DrawLoupe(Graphics g,Point pt){
        if(frame.Width<24||frame.Height<24)return;
        var state=g.Save();g.ResetTransform();int x=pt.X*ClientSize.Width/frame.Width+18,y=pt.Y*ClientSize.Height/frame.Height+18;
        if(x+108>ClientSize.Width)x-=136;if(y+98>ClientSize.Height)y-=122;x=Math.Max(0,x);y=Math.Max(0,y);
        var src=new Rectangle(Math.Min(frame.Width-21,Math.Max(0,pt.X-10)),Math.Min(frame.Height-15,Math.Max(0,pt.Y-7)),21,15);
        g.FillRectangle(Brushes.White,x-1,y-1,107,96);g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(frame,new Rectangle(x,y,105,75),src,GraphicsUnit.Pixel);
        g.FillRectangle(Brushes.Black,x,y+75,105,19);g.DrawString(ColorTranslator.ToHtml(frame.GetPixel(pt.X,pt.Y)),SystemFonts.MessageBoxFont,Brushes.White,x+3,y+76);
        g.Restore(state);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(!drag||Capture)return;
        drag=false;adjusting=false;current=null;textGesture=Gesture.None;
        if(selecting)selection=Rectangle.Empty;Invalidate();
    }
}
