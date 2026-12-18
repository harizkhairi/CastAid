using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
class Badge {
 static void Main(){
   int[] sizes={16,20,24,32,40,48,64,128,256};
   var layers=new List<byte[]>();
   foreach(int n in sizes)using(var b=new Bitmap(n,n,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){
     g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/64f,n/64f);
     var sea=Color.FromArgb(96,244,220);var violet=Color.FromArgb(186,169,255);
     using(var path=new GraphicsPath()){
       path.AddArc(1,1,29,29,180,90);path.AddArc(34,1,29,29,270,90);path.AddArc(34,34,29,29,0,90);path.AddArc(1,34,29,29,90,90);path.CloseFigure();
       using(var fill=new LinearGradientBrush(new Point(0,0),new Point(64,64),Color.FromArgb(44,55,100),Color.FromArgb(13,25,45)))g.FillPath(fill,path);
     }
     using(var pen=new Pen(violet,5.7f)){
       pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
       g.DrawLines(pen,new Point[]{new Point(11,20),new Point(11,13),new Point(53,13),new Point(53,47),new Point(42,47)});
       pen.Color=sea;pen.Width=5.3f;
       g.DrawArc(pen,-11,6,44,44,270,90);g.DrawArc(pen,0,28,22,22,270,90);
       using(var dot=new SolidBrush(sea))g.FillEllipse(dot,8,47,6,6);
     }
     using(var mem=new MemoryStream()){b.Save(mem,ImageFormat.Png);layers.Add(mem.ToArray());}
   }
   using(var output=new BinaryWriter(File.Create("CastAid.ico"))){
    output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)layers.Count);
    int pos=6+16*layers.Count;
    for(int i=0;i<layers.Count;i++){
     output.Write((byte)sizes[i]);output.Write((byte)sizes[i]);output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)32);
     output.Write(layers[i].Length);output.Write(pos);pos+=layers[i].Length;
    }
    foreach(var layer in layers)output.Write(layer);
   }
 }
}
