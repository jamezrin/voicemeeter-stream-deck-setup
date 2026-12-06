
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class DeskArt
{
    public static void Render(string path, string shape, string label, string status, string hex, bool illuminated)
    {
        using (var stream = System.IO.File.Create(path)) Render(stream, shape, label, status, hex, illuminated);
    }

    public static void Render(System.IO.Stream output, string shape, string label, string status, string hex, bool illuminated)
    {
        Color accent = ColorTranslator.FromHtml(hex);
        using (var bitmap = new Bitmap(144,144,PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(8,12,17));
            using (var frame = RoundRect(3,3,138,138,21))
            using (var bg = new LinearGradientBrush(new Rectangle(0,0,144,144),
                Blend(Color.FromArgb(20,27,37), accent, illuminated ? .28 : .13),
                Color.FromArgb(10,15,23), 112f))
            using (var edge = new Pen(Color.FromArgb(illuminated ? 190 : 74,accent),1.7f))
            {
                g.FillPath(bg,frame);
                g.DrawPath(edge,frame);
            }
            using (var edge = new Pen(Color.FromArgb(illuminated ? 215 : 155,accent),2.6f))
            {
                edge.StartCap = edge.EndCap = LineCap.Round;
                g.DrawLine(edge,15,15,35,15);
            }
            if (illuminated)
            {
                using (var halo = new SolidBrush(Color.FromArgb(20,accent))) g.FillEllipse(halo,35,20,74,74);
                using (var dot = new SolidBrush(accent)) g.FillEllipse(dot,117,13,9,9);
            }
            using (var p = new Pen(accent,4.0f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                g.TranslateTransform(44,30);
                DrawGlyph(g,p,shape);
                g.ResetTransform();
            }

            using (var labelBrush = new SolidBrush(Color.FromArgb(246,248,255)))
                DrawText(g,label,labelBrush,18.3f,94,129);
            if (!String.IsNullOrEmpty(status))
                using (var statusBrush = new SolidBrush(accent))
                    DrawText(g,status,statusBrush,14.4f,118,123);
            bitmap.Save(output,ImageFormat.Png);
        }
    }

    private static Color Blend(Color a,Color b,double mix)
    {
        return Color.FromArgb((int)(a.R+(b.R-a.R)*mix),(int)(a.G+(b.G-a.G)*mix),(int)(a.B+(b.B-a.B)*mix));
    }

    private static GraphicsPath RoundRect(float x,float y,float w,float h,float r)
    {
        var path = new GraphicsPath();
        path.AddArc(x,y,r,r,180,90); path.AddArc(x+w-r,y,r,r,270,90);
        path.AddArc(x+w-r,y+h-r,r,r,0,90); path.AddArc(x,y+h-r,r,r,90,90);
        path.CloseFigure();
        return path;
    }

    private static void DrawText(Graphics g,string text,Brush brush,float size,float y,int maxWidth)
    {
        using (var format = new StringFormat(StringFormat.GenericTypographic))
        {
            format.Alignment = StringAlignment.Center;
            format.LineAlignment = StringAlignment.Center;
            while (size >= 9)
            {
                using (var font = new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
                {
                    if (g.MeasureString(text,font,200,format).Width <= maxWidth)
                    {
                        g.DrawString(text,font,brush,new RectangleF(4,y-10,136,20),format);
                        return;
                    }
                }
                size -= .5f;
            }
        }
    }

    private static void Line(Graphics g,Pen p,params int[] pts)
    {
        var path = new Point[pts.Length/2];
        for (int i=0;i<path.Length;i++) path[i]=new Point(pts[i*2],pts[i*2+1]);
        g.DrawLines(p,path);
    }
    private static void Box(Graphics g,Pen p,int x,int y,int w,int h,int radius)
    {
        using (var path=RoundRect(x,y,w,h,radius)) g.DrawPath(p,path);
    }
    private static void Speaker(Graphics g,Pen p)
    {
        Line(g,p,6,22,17,22,28,12,28,44,17,34,6,34,6,22);
    }

    private static void DrawGlyph(Graphics g,Pen p,string icon)
    {
        switch (icon)
        {
            case "mic":
            case "mic-off":
                Box(g,p,21,5,14,30,13); g.DrawArc(p,14,15,28,28,0,180);
                Line(g,p,28,43,28,52); Line(g,p,19,52,37,52);
                if (icon=="mic-off") Line(g,p,8,7,48,50);
                break;
            case "transmit":
                g.DrawEllipse(p,25,25,6,6);
                g.DrawArc(p,14,14,28,28,137,87); g.DrawArc(p,14,14,28,28,317,87);
                g.DrawArc(p,4,4,48,48,137,87); g.DrawArc(p,4,4,48,48,317,87);
                break;
            case "duck":
                Line(g,p,5,17,13,17,23,37,33,37,43,17,51,17);
                Line(g,p,28,12,28,28); Line(g,p,22,22,28,28,34,22);
                break;
            case "note":
            case "note-minus":
            case "note-plus":
                g.DrawEllipse(p,8,33,13,10); Line(g,p,21,38,21,13,40,9,40,23);
                if (icon=="note") { g.DrawEllipse(p,27,23,13,10); Line(g,p,40,14,21,19); }
                else
                {
                    Line(g,p,31,37,48,37);
                    if (icon=="note-plus") Line(g,p,39,29,39,45);
                }
                break;
            case "airpods":
                Box(g,p,8,7,17,14,12); Box(g,p,31,7,17,14,12);
                Line(g,p,19,21,19,42,13,42); Line(g,p,37,21,37,42,43,42); break;
            case "headset":
                g.DrawArc(p,7,8,42,42,180,180); Line(g,p,7,29,7,42); Line(g,p,49,29,49,42);
                Box(g,p,7,31,11,16,6); Box(g,p,38,31,11,16,6); break;
            case "speakers":
                Box(g,p,7,8,16,40,6); Box(g,p,33,8,16,40,6);
                g.DrawEllipse(p,11,28,8,8); g.DrawEllipse(p,37,28,8,8);
                Line(g,p,14,18,16,18); Line(g,p,40,18,42,18); break;
            case "play":
                Line(g,p,8,12,8,44,31,28,8,12);
                Line(g,p,40,13,40,43); Line(g,p,48,13,48,43); break;
            case "previous":
                Line(g,p,11,13,11,43); Line(g,p,44,13,17,28,44,43,44,13); break;
            case "next":
                Line(g,p,45,13,45,43); Line(g,p,12,13,39,28,12,43,12,13); break;
            case "mixer":
                Line(g,p,13,9,13,26); Line(g,p,13,35,13,47);
                Line(g,p,28,9,28,17); Line(g,p,28,26,28,47);
                Line(g,p,43,9,43,32); Line(g,p,43,41,43,47);
                Line(g,p,8,30,18,30); Line(g,p,23,21,33,21); Line(g,p,38,37,48,37);
                break;
            case "discord":
                Line(g,p,8,12,48,12,48,38,26,38,15,48,15,38,8,38,8,12);
                g.DrawEllipse(p,16,23,4,4); g.DrawEllipse(p,26,23,4,4); g.DrawEllipse(p,36,23,4,4);
                break;
            case "gamepad":
                using (var path=new GraphicsPath())
                {
                    path.AddBezier(7,33,10,11,12,12,22,16); path.AddLine(22,16,34,16);
                    path.AddBezier(34,16,44,12,46,11,49,33);
                    path.AddBezier(49,33,51,48,42,46,35,35);
                    path.AddLine(35,35,21,35); path.AddBezier(21,35,14,46,5,48,7,33);
                    g.DrawPath(p,path);
                }
                Line(g,p,14,25,22,25); Line(g,p,18,21,18,29);
                g.DrawEllipse(p,35,23,3,3); g.DrawEllipse(p,42,28,3,3); break;
            case "right": Line(g,p,7,28,48,28); Line(g,p,34,15,48,28,34,41); break;
            case "left": Line(g,p,8,28,49,28); Line(g,p,22,15,8,28,22,41); break;
            case "web":
                g.DrawEllipse(p,8,8,40,40); g.DrawEllipse(p,18,8,20,40);
                Line(g,p,9,28,47,28); break;
            case "download":
                Line(g,p,28,8,28,34); Line(g,p,19,25,28,34,37,25);
                Line(g,p,9,34,9,46,47,46,47,34); break;
            case "doc":
                Line(g,p,13,7,33,7,44,18,44,49,13,49,13,7);
                Line(g,p,33,7,33,18,44,18); Line(g,p,20,28,37,28); Line(g,p,20,37,37,37); break;
            case "folder":
                Line(g,p,7,19,7,12,24,12,28,19,49,19,49,45,7,45,7,19,49,19); break;
            case "calc":
                Box(g,p,12,6,32,44,7); Box(g,p,18,12,20,9,3);
                using (var fill=new SolidBrush(p.Color))
                    for(int i=0;i<3;i++) for(int j=0;j<2;j++) g.FillEllipse(fill,18+8*i,28+9*j,4,4);
                break;
            case "snip":
                Line(g,p,7,20,7,9,18,9); Line(g,p,38,9,49,9,49,20);
                Line(g,p,7,36,7,47,18,47); Line(g,p,38,47,49,47,49,36);
                Box(g,p,17,20,22,17,5); g.DrawEllipse(p,25,25,6,6); break;
            case "optical":
                Box(g,p,9,10,38,36,9); g.DrawEllipse(p,22,22,12,12);
                Line(g,p,28,2,28,7); Line(g,p,11,4,14,8); Line(g,p,45,4,42,8); break;
            case "deafen":
                g.DrawArc(p,7,8,42,42,180,180); Line(g,p,7,29,7,42); Line(g,p,49,29,49,42);
                Box(g,p,7,31,11,16,6); Box(g,p,38,31,11,16,6);
                Line(g,p,7,7,49,50); break;
            case "desktop":
                Box(g,p,6,9,44,31,5); Line(g,p,28,40,28,49); Line(g,p,19,49,37,49); break;
            case "vol-plus":
            case "vol-minus":
            case "vol-mute":
                Speaker(g,p);
                if (icon=="vol-mute") { Line(g,p,36,21,49,35); Line(g,p,49,21,36,35); }
                else { Line(g,p,35,28,50,28); if (icon=="vol-plus") Line(g,p,43,20,43,36); }
                break;
            case "macro":
                for(int i=0;i<2;i++) for(int j=0;j<2;j++) Box(g,p,9+i*22,9+j*22,16,16,5);
                break;
            case "restart":
                g.DrawArc(p,8,8,40,40,35,286); Line(g,p,45,8,46,20,34,19); break;
            case "sound":
                Speaker(g,p);
                g.DrawArc(p,19,17,25,23,-54,108); g.DrawArc(p,22,9,30,39,-60,120); break;
            case "task":
                Box(g,p,6,10,44,36,7); Line(g,p,11,32,18,32,23,22,29,37,36,26,44,26); break;
        }
    }
}
