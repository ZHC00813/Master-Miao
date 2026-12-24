using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.IO;
partial class Editor : Form {
    readonly Bitmap frame;
    Bitmap ink;
    readonly List<Mark> history=new List<Mark>();
    readonly FlowLayoutPanel bar=new FlowLayoutPanel();
    readonly ComboBox tool=new ComboBox(),style=new ComboBox(),font=new ComboBox();
    readonly NumericUpDown width=new NumericUpDown(),size=new NumericUpDown(),eraser=new NumericUpDown();
    readonly TextBox words=new TextBox();
    Color color=Color.Red;
    Rectangle selection; Point anchor; bool selecting=true,drag;
    Mark current;
    public event Action<byte[]> Saved;
    class Mark{public string Tool,Style,Font,Text;public Color Color;public int Width,Size;public float Angle;public Mark Clone(){return (Mark)MemberwiseClone();}public List<Point> P=new List<Point>();}
    public Editor(Bitmap image,Rectangle bounds){
        frame=image;ink=new Bitmap(image.Width,image.Height);
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=bounds;TopMost=true;DoubleBuffered=true;KeyPreview=true;Cursor=Cursors.Cross;
        Font=SystemFonts.MessageBoxFont;
        bar.FlowDirection=FlowDirection.TopDown;bar.WrapContents=false;bar.AutoSize=true;
        bar.AutoSizeMode=AutoSizeMode.GrowAndShrink;bar.Padding=new Padding(7);
        bar.BackColor=Color.White;bar.ForeColor=Color.FromArgb(45,51,60);bar.Cursor=Cursors.Default;
        bar.Paint+=(s,e)=>ControlPaint.DrawBorder(e.Graphics,bar.ClientRectangle,Color.FromArgb(211,215,220),ButtonBorderStyle.Solid);
        bar.Visible=false;Controls.Add(bar);
        foreach(var row in new[]{tools,settings}){
            row.MaximumSize=new Size(Math.Max(100,bounds.Width-24),0);
            row.AutoSize=true;row.AutoSizeMode=AutoSizeMode.GrowAndShrink;row.Margin=Padding.Empty;
            bar.Controls.Add(row);
        }
        string[] names={"矩形","圆形／椭圆","表情","箭头","涂画","马赛克","文字","打点","橡皮擦"};
        string[] icons={"▭","○","☺","↗","✎","▦","T","●","擦"};
        ButtonFor(tools,"↖","选择、移动或调整文字",()=>{CommitText();tool.SelectedIndex=-1;RefreshSettings();});
        tool.Items.AddRange(names);
        for(int i=0;i<names.Length;i++){
            string name=names[i];
            var button=ButtonFor(tools,icons[i],name,()=>{CommitText();activeText=null;Invalidate();tool.SelectedIndex=tool.Text==name?-1:Array.IndexOf(names,name);RefreshSettings();});
            buttons.Add(name,button);
        }
        SeparateTools();
        ButtonFor(tools,"译","翻译选区",async()=>await Analyze("翻译成中文"));
        ButtonFor(tools,"识","提取文字",async()=>await ReadText());
        ButtonFor(tools,"↕","滚动长截图",BeginScroll);
        SeparateTools();
        ButtonFor(tools,"↶","撤销",()=>UndoEdit(false));
        ButtonFor(tools,"⇩","另存 PNG",SaveAs);
        ButtonFor(tools,"钉","钉在桌面并完成",PinSelection);
        ButtonFor(tools,"➦","系统分享",async()=>await Share());
        AddActions();
        ButtonFor(tools,"×","取消截图",Close);
        var save=ButtonFor(tools,"✓","完成并加入示教",SaveImage);save.ForeColor=Color.White;save.BackColor=Color.FromArgb(215,25,32);
        style.Items.AddRange(new[]{"实线","虚线","点线"});style.SelectedIndex=0;style.Width=72;
        foreach(var f in FontFamily.Families)font.Items.Add(f.Name);
        font.SelectedItem="Microsoft YaHei";if(font.SelectedIndex<0)font.SelectedIndex=0;font.Width=140;
        foreach(var combo in new[]{font,style})combo.DropDownStyle=ComboBoxStyle.DropDownList;
        Configure(width,4,80);Configure(eraser,32,300);Configure(size,32,200);
        words.Multiline=true;words.Height=48;words.Width=150;words.AccessibleName="标注文字";
        tool.SelectedIndex=-1;Controls.Add(words);words.Visible=false;RefreshSettings();
        FormClosed+=(s,e)=>{tips.Dispose();frame.Dispose();ink.Dispose();};
    }
    readonly FlowLayoutPanel tools=new FlowLayoutPanel(),settings=new FlowLayoutPanel();
    readonly ToolTip tips=new ToolTip();
    readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
    bool bottom;
    Button ButtonFor(FlowLayoutPanel row,string caption,string title,Action action){
        var b=new Button{Text=caption,AccessibleName=title,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Color.FromArgb(45,51,60),Size=new Size(39,34),Margin=new Padding(2),Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>action();tips.SetToolTip(b,title);
        if(row==tools){
            b.Size=new Size(32,32);b.Margin=new Padding(1);
            var icon=ToolbarIcon(caption);b.Image=icon;b.Text=String.Empty;b.Disposed+=(s,e)=>icon.Dispose();
            b.FlatAppearance.MouseOverBackColor=caption=="✓"?Color.Firebrick:Color.FromArgb(242,243,245);
        }
        row.Controls.Add(b);return b;
    }
    void SeparateTools(){tools.Controls.Add(new Panel{BackColor=Color.Gainsboro,Width=1,Height=24,Margin=new Padding(4,7,4,0)});}
    void Configure(NumericUpDown c,int value,int max){c.Minimum=1;c.Maximum=max;c.Value=value;c.Width=52;}
    void Field(string title,Control c){
        settings.Controls.Add(new Label{Text=title,AutoSize=true,Margin=new Padding(6,8,2,2)});
        c.Margin=new Padding(2,5,4,2);settings.Controls.Add(c);
    }
    void RefreshSettings(){
        settings.SuspendLayout();
        foreach(Control c in new List<Control>(ToControls(settings))){settings.Controls.Remove(c);if(c is Label||c is Button)c.Dispose();}
        string name=tool.Text;settings.Visible=tool.SelectedIndex>=0;
        foreach(var item in buttons)item.Value.BackColor=item.Key==name?Color.FromArgb(255,225,227):Color.White;
        if(name=="橡皮擦")Field("橡皮直径",eraser);
        else{
            var swatch=ButtonFor(settings,"●","选择标注颜色",()=>{using(var d=new ColorDialog{Color=color,FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK){color=d.Color;RefreshSettings();}});
            swatch.ForeColor=color;
            foreach(var preset in new[]{Color.FromArgb(215,25,32),Color.Gold,Color.LimeGreen,Color.DodgerBlue,Color.Black,Color.White}){
                var c=preset;var chip=ButtonFor(settings,"●",ColorTranslator.ToHtml(c),()=>{color=c;RefreshSettings();});chip.ForeColor=c;chip.Width=25;chip.FlatAppearance.BorderSize=c==Color.White?1:0;
            }
            if(name=="表情"){foreach(var glyph in new[]{"👍","🙂","⚠","✓","★"}){var choice=ButtonFor(settings,glyph,"选择"+glyph,()=>sticker=glyph);choice.Width=40;}}else if(name=="文字"){Field("字体",font);Field("字号",size);}
            else{Field(name=="打点"?"点径":"线宽",width);if(name!="打点")Field("线型",style);}
        }
        settings.ResumeLayout(true);PlaceBar();
    }
    static Control[] ToControls(Control c){var list=new Control[c.Controls.Count];c.Controls.CopyTo(list,0);return list;}
    void PlaceBar(){
        bar.PerformLayout();
        int right=selection.Right*ClientSize.Width/frame.Width,below=selection.Bottom*ClientSize.Height/frame.Height+6,above=selection.Top*ClientSize.Height/frame.Height-bar.Height-6;
        bar.Left=Math.Max(0,Math.Min(ClientSize.Width-bar.Width,right-bar.Width));
        bar.Top=Math.Max(0,Math.Min(ClientSize.Height-bar.Height,bottom?(above>=0?above:below):(below+bar.Height<=ClientSize.Height?below:above)));
    }
    Rectangle original;int hx,hy;bool adjusting;Point textAt;
    void CommitText(){
        if(!words.Visible)return;
        if(words.Text.Trim().Length>0){var m=new Mark{Tool="文字",Font=font.Text,Text=words.Text,Color=color,Width=1,Size=(int)size.Value};m.P.Add(textAt);Snapshot();if(editingText!=null){m.Angle=editingText.Angle;history[history.IndexOf(editingText)]=m;}else history.Add(m);activeText=m;Rebuild();}
        editingText=null;words.Visible=false;words.Clear();Invalidate();
    }
    string sticker="👍";Point pointer;bool hasPointer;Rectangle hover;
    Point Pixel(Point p){return new Point(Math.Max(0,Math.Min(frame.Width-1,(int)((long)p.X*frame.Width/ClientSize.Width))),Math.Max(0,Math.Min(frame.Height-1,(int)((long)p.Y*frame.Height/ClientSize.Height))));}
    static Rectangle Box(Point a,Point b){return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X)+1,Math.Max(a.Y,b.Y)+1);}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){Close();return;}
        if(e.Button!=MouseButtons.Left)return;Point p=Pixel(e.Location);if(pickingColor){color=frame.GetPixel(p.X,p.Y);pickingColor=false;RefreshSettings();return;}
        CommitText();
        if(!selecting){
            if(BeginTextGesture(p,e.Clicks))return;
            int margin=Math.Max(4,6*frame.Width/ClientSize.Width);
            hx=Math.Abs(p.X-selection.Left)<=margin?-1:Math.Abs(p.X-selection.Right)<=margin?1:0;
            hy=Math.Abs(p.Y-selection.Top)<=margin?-1:Math.Abs(p.Y-selection.Bottom)<=margin?1:0;
            var hit=selection;hit.Inflate(margin,margin);if(!hit.Contains(p))return;
            if(tool.SelectedIndex<0&&selection.Contains(p)&&e.Clicks>=2){SaveImage();return;}
            if(history.Count==0 && (hx!=0||hy!=0||tool.SelectedIndex<0)){
                original=selection;anchor=p;adjusting=true;drag=true;Capture=true;return;
            }
            if(tool.SelectedIndex<0||!selection.Contains(p))return;
            if(tool.Text=="表情"){var stamp=new Mark{Tool="文字",Text=sticker,Font="Segoe UI Emoji",Size=(int)size.Value,Width=1,Color=color};stamp.P.Add(p);Snapshot();history.Add(stamp);activeText=stamp;tool.SelectedIndex=-1;RefreshSettings();Rebuild();Invalidate();return;}
            if(tool.Text=="文字"){textAt=p;words.Location=e.Location;words.Width=Math.Max(15,Math.Min(240,selection.Right*ClientSize.Width/frame.Width-e.X));words.Visible=true;words.BringToFront();words.Focus();return;}
        }
        drag=true;Capture=true;anchor=p;
        if(selecting)selection=Box(p,p);else{current=new Mark{Tool=tool.Text,Style=style.Text,Font=font.Text,Text=words.Text,Color=color,Width=(int)(tool.Text=="橡皮擦"?eraser.Value:width.Value),Size=(int)size.Value};current.P.Add(p);}Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){Point p=Pixel(e.Location);
        var previous=pointer;bool hadPointer=hasPointer;pointer=p;hasPointer=true;
        if(!drag){if(selecting){
            var next=HoverBox(e.Location);
            if(!hadPointer||next!=hover){hover=next;Invalidate();}
            else if(previous!=p){Invalidate(LoupeBounds(previous));Invalidate(LoupeBounds(p));}
        }else if(pickingColor)Invalidate();UpdatePointer(p);return;}if(textGesture!=Gesture.None){MoveText(p);return;}if(adjusting){
            if(hx==0&&hy==0)selection=new Rectangle(Math.Max(0,Math.Min(frame.Width-original.Width,original.X+p.X-anchor.X)),Math.Max(0,Math.Min(frame.Height-original.Height,original.Y+p.Y-anchor.Y)),original.Width,original.Height);
            else selection=Rectangle.FromLTRB(hx<0?Math.Min(original.Right-1,p.X):original.Left,hy<0?Math.Min(original.Bottom-1,p.Y):original.Top,hx>0?Math.Max(original.Left+1,p.X+1):original.Right,hy>0?Math.Max(original.Top+1,p.Y+1):original.Bottom);
            PlaceBar();
        }else if(selecting){
            var old=selection;selection=Box(anchor,p);SelectionDelta(old,selection);return;
        }else current.P.Add(p);Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){if(!drag)return;OnMouseMove(e);drag=false;Capture=false;if(textGesture!=Gesture.None){textGesture=Gesture.None;return;}if(adjusting){adjusting=false;Invalidate();return;}
        if(selecting){if(selection.Width<4&&selection.Height<4)selection=HoverBox(e.Location);selecting=false;bottom=false;bar.Visible=true;PlaceBar();}
        else{Snapshot();history.Add(current);using(var g=Graphics.FromImage(ink))PaintMark(g,current);current=null;}Invalidate();}
    void PaintMark(Graphics g,Mark m){
        g.SetClip(selection);Point a=m.P[0],b=m.P[m.P.Count-1];Rectangle r=Box(a,b);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.CompositingMode=m.Tool=="橡皮擦"?CompositingMode.SourceCopy:CompositingMode.SourceOver;
        using(var pen=new Pen(m.Tool=="橡皮擦"?Color.Transparent:m.Color,m.Width))
        using(var brush=new SolidBrush(pen.Color)){
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            if(m.Tool!="橡皮擦")pen.DashStyle=m.Style=="虚线"?DashStyle.Dash:m.Style=="点线"?DashStyle.Dot:DashStyle.Solid;
            if(m.Tool=="遮盖")g.FillRectangle(Brushes.Black,r);else if(m.Tool=="马赛克"){
                int tile=Math.Max(6,m.Width*2);
                for(int i=0;i<m.P.Count;i++){
                    Point prev=i==0?m.P[i]:m.P[i-1],next=m.P[i];int steps=1+Math.Max(Math.Abs(next.X-prev.X),Math.Abs(next.Y-prev.Y))/tile;
                    for(int j=1;j<=steps;j++){int x=(prev.X+(next.X-prev.X)*j/steps)/tile*tile,y=(prev.Y+(next.Y-prev.Y)*j/steps)/tile*tile;
                        using(var fill=new SolidBrush(frame.GetPixel(x,y)))g.FillRectangle(fill,x,y,tile,tile);}
                }
            }else if(m.Tool=="矩形")g.DrawRectangle(pen,r);
            else if(m.Tool=="圆形／椭圆")g.DrawEllipse(pen,r);
            else if(m.Tool=="文字"){var state=g.Save();g.TranslateTransform(a.X,a.Y);g.RotateTransform(m.Angle);using(var f=new Font(m.Font,m.Size,GraphicsUnit.Pixel))g.DrawString(m.Text,f,brush,PointF.Empty);g.Restore(state);}
            else if(m.Tool=="箭头"){pen.EndCap=LineCap.ArrowAnchor;g.DrawLine(pen,a,b);}
            else if(m.Tool=="打点"||m.P.Count==1||a==b&&m.P.Count==2)g.FillEllipse(brush,a.X-m.Width/2f,a.Y-m.Width/2f,m.Width,m.Width);
            else g.DrawLines(pen,m.P.ToArray());
        }
    }
    void Rebuild(){using(var g=Graphics.FromImage(ink)){g.Clear(Color.Transparent);foreach(var mark in history)if(mark!=editingText)PaintMark(g,mark);}}
    internal System.Diagnostics.Stopwatch MeasureCapture;
    long firstPaint=-1;
    readonly List<double> paintCosts=new List<double>();
    internal string PerformanceSummary(){
        paintCosts.Sort();
        return "截图 "+ClientSize.Width+" × "+ClientSize.Height+"，首次绘制 "+firstPaint+" ms。"+
            (paintCosts.Count==0?"":"拖框重绘 "+paintCosts.Count+" 次，中位数 "+paintCosts[paintCosts.Count/2].ToString("F2")+" ms，P95 "+paintCosts[(int)(paintCosts.Count*.95)].ToString("F2")+" ms。");
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        var timer=MeasureCapture==null?null:System.Diagnostics.Stopwatch.StartNew();var g=e.Graphics;
        if(frame.Size==ClientSize){
            var clip=Rectangle.Intersect(ClientRectangle,e.ClipRectangle);
            if(clip.IsEmpty)return;
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImage(frame,clip,clip,GraphicsUnit.Pixel);
            g.CompositingMode=CompositingMode.SourceOver;
        }else{
            g.ScaleTransform((float)ClientSize.Width/frame.Width,(float)ClientSize.Height/frame.Height);
            g.DrawImageUnscaled(frame,0,0);
        }
        if(current!=null && current.Tool=="橡皮擦"){
            using(var tmp=(Bitmap)ink.Clone()){using(var layer=Graphics.FromImage(tmp))PaintMark(layer,current);g.DrawImageUnscaled(tmp,0,0);}
        }else{
            if(history.Count>0)g.DrawImageUnscaled(ink,0,0);
            if(current!=null){var state=g.Save();PaintMark(g,current);g.Restore(state);}
        }
        if(!selection.IsEmpty){using(var shade=new Region(new Rectangle(Point.Empty,frame.Size)))using(var dim=new SolidBrush(Color.FromArgb(136,0,0,0))){shade.Exclude(selection);g.FillRegion(dim,shade);}}
        DrawTextHandles(g);
        if(hasPointer&&((selecting&&!drag)||pickingColor))DrawLoupe(g,pointer);if(!selection.IsEmpty && (selecting||adjusting))DrawDimensions(g);Rectangle border=selection.IsEmpty?(hover.IsEmpty?new Rectangle(1,1,frame.Width-3,frame.Height-3):hover):selection;
        using(var p=new Pen(Color.DodgerBlue,2))g.DrawRectangle(p,border);if(!selecting && history.Count==0){foreach(int x in new[]{border.Left,border.Left+border.Width/2,border.Right-1})foreach(int y in new[]{border.Top,border.Top+border.Height/2,border.Bottom-1})if(x!=border.Left+border.Width/2||y!=border.Top+border.Height/2)g.FillRectangle(Brushes.DodgerBlue,x-3,y-3,6,6);}
        if(timer!=null){
            if(firstPaint<0)firstPaint=MeasureCapture.ElapsedMilliseconds;
            if(drag&&selecting)paintCosts.Add(timer.Elapsed.TotalMilliseconds);
        }
    }
    void SaveImage(){CommitText();using(var outBmp=frame.Clone(selection,PixelFormat.Format32bppArgb)){
        using(var g=Graphics.FromImage(outBmp))g.DrawImageUnscaled(ink,-selection.X,-selection.Y);
        using(var ms=new MemoryStream()){outBmp.Save(ms,ImageFormat.Png);if(Saved!=null)Saved(ms.ToArray());}
    }Close();}
    protected override bool ProcessCmdKey(ref Message msg,Keys key){if(key==(Keys.Control|Keys.Shift|Keys.C)&&hasPointer){Clipboard.SetText(ColorTranslator.ToHtml(frame.GetPixel(pointer.X,pointer.Y)));return true;}if(key==Keys.Escape){if(words.Visible){words.Clear();CommitText();Rebuild();Invalidate();}else Close();return true;}if(key==(Keys.Shift|Keys.Enter)&&words.Visible){words.SelectedText=Environment.NewLine;return true;}if(key==Keys.Enter&&!selecting){if(words.Visible)CommitText();else SaveImage();return true;}if(!words.Focused&&key==(Keys.Control|Keys.Z)){UndoEdit(false);return true;}if(!words.Focused&&key==(Keys.Control|Keys.Y)){UndoEdit(true);return true;}if(!words.Focused&&key==Keys.Delete&&activeText!=null){Snapshot();history.Remove(activeText);activeText=null;Rebuild();Invalidate();return true;}if(key==(Keys.Control|Keys.C)&&!words.Focused&&!selecting){CopySelection();return true;}return base.ProcessCmdKey(ref msg,key);}
}
