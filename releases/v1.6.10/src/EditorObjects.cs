using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

partial class Editor {
    enum Gesture { None, Translate, Scale, Rotate }
    Mark activeText,editingText,originalText;
    Gesture textGesture;
    bool gestureChanged;
    readonly Stack<Mark[]> undo=new Stack<Mark[]>(),redo=new Stack<Mark[]>();
    void Snapshot(){undo.Push(history.ToArray());redo.Clear();}
    void UndoEdit(bool forward){
        if(words.Visible)CommitText();
        var from=forward?redo:undo;var to=forward?undo:redo;
        if(from.Count==0)return;
        to.Push(history.ToArray());history.Clear();history.AddRange(from.Pop());activeText=null;
        Rebuild();Invalidate();
    }
    SizeF TextSize(Mark m){
        using(var g=Graphics.FromImage(frame))using(var f=new Font(m.Font,m.Size,GraphicsUnit.Pixel))
            return g.MeasureString(m.Text,f);
    }
    PointF Relative(Mark m,Point p){
        double angle=-m.Angle*Math.PI/180;var a=m.P[0];float x=p.X-a.X,y=p.Y-a.Y;
        return new PointF((float)(x*Math.Cos(angle)-y*Math.Sin(angle)),(float)(x*Math.Sin(angle)+y*Math.Cos(angle)));
    }
    float HandleRadius(){return Math.Max(5,6f*frame.Width/ClientSize.Width);}
    Gesture HitText(Mark m,Point p,bool handles){
        if(m==null)return Gesture.None;
        var q=Relative(m,p);var sz=TextSize(m);float r=HandleRadius();
        if(handles){
            if(Math.Abs(q.X-sz.Width/2)<=r*1.5 && Math.Abs(q.Y+3*r)<=r*1.5)return Gesture.Rotate;
            if(Math.Abs(q.X-sz.Width)<=r*1.5 && Math.Abs(q.Y-sz.Height)<=r*1.5)return Gesture.Scale;
        }
        return q.X>=0&&q.Y>=0&&q.X<=sz.Width&&q.Y<=sz.Height&&selection.Contains(p)?Gesture.Translate:Gesture.None;
    }
    bool BeginTextGesture(Point p,int clicks){
        if(tool.SelectedIndex>=0&&tool.Text!="文字"){activeText=null;return false;}
        Gesture kind=HitText(activeText,p,true);
        if(kind==Gesture.None){
            activeText=null;
            for(int i=history.Count-1;i>=0;i--){var m=history[i];if(m.Tool=="文字"&&HitText(m,p,false)==Gesture.Translate){kind=Gesture.Translate;activeText=m;break;}}
        }
        if(activeText==null){Invalidate();return false;}
        if(clicks>=2&&kind==Gesture.Translate){
            editingText=activeText;textAt=activeText.P[0];size.Value=activeText.Size;font.SelectedItem=activeText.Font;color=activeText.Color;
            words.Text=activeText.Text;words.Location=new Point(textAt.X*ClientSize.Width/frame.Width,textAt.Y*ClientSize.Height/frame.Height);
            words.Visible=true;words.BringToFront();words.SelectAll();words.Focus();Rebuild();Invalidate();return true;
        }
        textGesture=kind;originalText=activeText;gestureChanged=false;drag=true;anchor=p;Capture=true;Invalidate();return true;
    }
    void MoveText(Point p){
        if(!gestureChanged&&p==anchor)return;
        if(!gestureChanged){Snapshot();gestureChanged=true;}
        Mark next=originalText.Clone();Point start=originalText.P[0];int dx=p.X-anchor.X,dy=p.Y-anchor.Y;
        if(textGesture==Gesture.Translate){
            next.P=new List<Point>{new Point(Math.Max(selection.Left,Math.Min(selection.Right-1,start.X+dx)),Math.Max(selection.Top,Math.Min(selection.Bottom-1,start.Y+dy)))};
        }else{
            double x=p.X-start.X,y=p.Y-start.Y,ax=anchor.X-start.X,ay=anchor.Y-start.Y;
            if(textGesture==Gesture.Scale)next.Size=Math.Max(4,Math.Min(200,(int)Math.Round(originalText.Size*Math.Sqrt((x*x+y*y)/Math.Max(1,ax*ax+ay*ay)))));
            else{
                // Keep the visual center fixed while turning the rotation handle.
                SizeF box=TextSize(originalText);double a=originalText.Angle*Math.PI/180,hw=box.Width/2,hh=box.Height/2;
                double cx=start.X+hw*Math.Cos(a)-hh*Math.Sin(a),cy=start.Y+hw*Math.Sin(a)+hh*Math.Cos(a);
                double turn=Math.Atan2(p.Y-cy,p.X-cx)-Math.Atan2(anchor.Y-cy,anchor.X-cx);
                double angle=a+turn;next.Angle=(float)(angle*180/Math.PI);
                next.P=new List<Point>{new Point((int)Math.Round(cx-hw*Math.Cos(angle)+hh*Math.Sin(angle)),(int)Math.Round(cy-hw*Math.Sin(angle)-hh*Math.Cos(angle)))};
            }
        }
        history[history.IndexOf(activeText)]=next;activeText=next;Rebuild();Invalidate();
    }
    void UpdatePointer(Point p){
        if(selecting){Cursor=Cursors.Cross;return;}
        var hit=HitText(activeText,p,true);
        if(hit==Gesture.Rotate)Cursor=Cursors.Hand;
        else if(hit==Gesture.Scale)Cursor=Cursors.SizeNWSE;
        else if(hit==Gesture.Translate)Cursor=Cursors.SizeAll;
        else if(history.Count==0&&selection.Contains(p)){
            int r=(int)HandleRadius(),x=Math.Abs(p.X-selection.Left)<=r?-1:Math.Abs(p.X-selection.Right)<=r?1:0,y=Math.Abs(p.Y-selection.Top)<=r?-1:Math.Abs(p.Y-selection.Bottom)<=r?1:0;
            if(x!=0&&y!=0)Cursor=x==y?Cursors.SizeNWSE:Cursors.SizeNESW;
            else if(x!=0)Cursor=Cursors.SizeWE;else if(y!=0)Cursor=Cursors.SizeNS;
            else Cursor=tool.SelectedIndex<0?Cursors.SizeAll:tool.Text=="文字"?Cursors.IBeam:Cursors.Cross;
        }
        else Cursor=selection.Contains(p)?(tool.SelectedIndex<0?Cursors.SizeAll:tool.Text=="文字"?Cursors.IBeam:Cursors.Cross):Cursors.Default;
    }
    void DrawTextHandles(Graphics g){
        if(activeText==null||editingText!=null)return;
        var state=g.Save();var m=activeText;var sz=TextSize(m);var origin=m.P[0];float r=HandleRadius();
        g.TranslateTransform(origin.X,origin.Y);g.RotateTransform(m.Angle);
        using(var pen=new Pen(Color.DodgerBlue,1.5f)){
            g.DrawRectangle(pen,0,0,sz.Width,sz.Height);g.DrawLine(pen,sz.Width/2,0,sz.Width/2,-3*r);
            g.FillEllipse(Brushes.White,sz.Width/2-r,-4*r,2*r,2*r);g.DrawEllipse(pen,sz.Width/2-r,-4*r,2*r,2*r);
            g.FillRectangle(Brushes.White,sz.Width-r,sz.Height-r,2*r,2*r);g.DrawRectangle(pen,sz.Width-r,sz.Height-r,2*r,2*r);
        }g.Restore(state);
    }
    Bitmap RenderSelection(){
        CommitText();var b=frame.Clone(selection,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(b))g.DrawImageUnscaled(ink,-selection.X,-selection.Y);return b;
    }
    void CopySelection(){
        try{using(var b=RenderSelection())Clipboard.SetImage(b);}catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show(this,"剪贴板正在使用，请重试。");}
    }
    void SaveAs(){
        using(var dlg=new SaveFileDialog{Filter="PNG 图片|*.png",FileName="示教截图.png"})if(dlg.ShowDialog(this)==DialogResult.OK)
            try{using(var b=RenderSelection())b.Save(dlg.FileName,ImageFormat.Png);}catch(IOException e){MessageBox.Show(this,e.Message);}
    }
    void PinSelection(){
        var b=RenderSelection();var pin=new Form{Text="示教贴图",TopMost=true,StartPosition=FormStartPosition.Manual,Location=PointToScreen(new Point(selection.Left*ClientSize.Width/frame.Width,selection.Top*ClientSize.Height/frame.Height)),ClientSize=new Size(Math.Min(800,b.Width),Math.Min(600,b.Height)),BackgroundImage=b,BackgroundImageLayout=ImageLayout.Zoom};
        pin.FormClosed+=(s,e)=>b.Dispose();pin.KeyPreview=true;pin.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)pin.Close();};pin.Show();SaveImage();
    }
    void AddActions(){
        var more=ButtonFor(tools,"···","更多操作",()=>{});
        var menu=new ContextMenuStrip();
        menu.Items.Add("重做　Ctrl+Y",null,(s,e)=>UndoEdit(true));
        menu.Items.Add("复制图片　Ctrl+C",null,(s,e)=>CopySelection());
        menu.Items.Add("另存为 PNG…",null,(s,e)=>SaveAs());
        menu.Items.Add("钉在桌面并完成",null,(s,e)=>PinSelection());
        menu.Items.Add("取色",null,(s,e)=>{pickingColor=true;Cursor=Cursors.Cross;});
        menu.Items.Add("移动工具栏",null,(s,e)=>{bottom=!bottom;PlaceBar();});
        AddImageTools(menu);
        more.Click+=(s,e)=>menu.Show(more,new Point(0,more.Height));FormClosed+=(s,e)=>menu.Dispose();
    }
    bool pickingColor;
}
