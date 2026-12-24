using System.Drawing;
using System.Drawing.Drawing2D;

partial class Editor {
    // Draw the toolbar on the same grid so strokes, corners and alignment stay consistent.
    static Bitmap ToolbarIcon(string symbol){
        var image=new Bitmap(24,24);
        Color foreground=symbol=="✓"?Color.White:Color.FromArgb(46,53,61);
        using(var g=Graphics.FromImage(image))
        using(var p=new Pen(foreground,1.65f))
        using(var b=new SolidBrush(foreground)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            switch(symbol){
                case "↖": g.DrawPolygon(p,new[]{new Point(5,3),new Point(18,13),new Point(12,14),new Point(10,20)});break;
                case "▭": g.DrawRectangle(p,4,6,16,12);break;
                case "○": g.DrawEllipse(p,4,4,16,16);break;
                case "☺": g.DrawEllipse(p,4,4,16,16);g.FillEllipse(b,8,9,2,2);g.FillEllipse(b,14,9,2,2);g.DrawArc(p,8,10,8,6,10,160);break;
                case "↗": g.DrawLine(p,5,19,19,5);g.DrawLine(p,12,5,19,5);g.DrawLine(p,19,5,19,12);break;
                case "✎": g.DrawPolygon(p,new[]{new Point(4,20),new Point(6,14),new Point(16,4),new Point(20,8),new Point(10,18)});g.DrawLine(p,14,6,18,10);break;
                case "▦": for(int x=0;x<4;x++)for(int y=0;y<4;y++)if((x+y)%2==0)g.FillRectangle(b,4+x*4,4+y*4,4,4);g.DrawRectangle(p,4,4,16,16);break;
                case "T": g.DrawLine(p,5,5,19,5);g.DrawLine(p,12,5,12,19);g.DrawLine(p,8,19,16,19);break;
                case "●": g.FillEllipse(b,8,8,8,8);break;
                case "擦": g.DrawPolygon(p,new[]{new Point(4,14),new Point(14,4),new Point(20,10),new Point(11,19),new Point(9,19)});g.DrawLine(p,9,9,15,15);g.DrawLine(p,10,19,20,19);break;
                case "译": using(var f=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel))g.DrawString("译",f,b,3,2);break;
                case "识": g.DrawLine(p,4,9,4,5);g.DrawLine(p,4,5,8,5);g.DrawLine(p,16,5,20,5);g.DrawLine(p,20,5,20,9);g.DrawLine(p,4,15,4,19);g.DrawLine(p,4,19,8,19);g.DrawLine(p,16,19,20,19);g.DrawLine(p,20,15,20,19);g.DrawLine(p,8,10,16,10);g.DrawLine(p,8,14,14,14);break;
                case "↕": g.DrawRectangle(p,6,3,12,18);g.DrawLine(p,12,6,12,17);g.DrawLine(p,9,14,12,17);g.DrawLine(p,12,17,15,14);break;
                case "↶": g.DrawBezier(p,5,10,17,6,22,12,18,18);g.DrawLine(p,5,10,9,5);g.DrawLine(p,5,10,10,13);break;
                case "⇩": g.DrawLine(p,12,3,12,15);g.DrawLine(p,7,11,12,16);g.DrawLine(p,12,16,17,11);g.DrawLine(p,4,16,4,20);g.DrawLine(p,4,20,20,20);g.DrawLine(p,20,20,20,16);break;
                case "钉": g.DrawPolygon(p,new[]{new Point(13,3),new Point(20,10),new Point(17,10),new Point(13,14),new Point(13,17),new Point(7,11),new Point(10,10),new Point(14,6)});g.DrawLine(p,10,14,4,20);break;
                case "➦": g.DrawLine(p,7,12,16,6);g.DrawLine(p,7,12,16,18);g.FillEllipse(b,3,9,6,6);g.FillEllipse(b,15,3,6,6);g.FillEllipse(b,15,15,6,6);break;
                case "···": for(int x=4;x<20;x+=6)g.FillEllipse(b,x,10,3,3);break;
                case "×": g.DrawLine(p,6,6,18,18);g.DrawLine(p,6,18,18,6);break;
                case "✓": p.Width=2.3f;g.DrawLines(p,new[]{new Point(4,12),new Point(10,17),new Point(20,6)});break;
            }
        }
        return image;
    }
}
