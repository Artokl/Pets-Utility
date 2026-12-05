using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Xml;

// Render the editable vector directly onto an empty, transparent canvas.
// Small frames use BGRA DIB plus an AND mask for Windows/GDI tray compatibility;
// the 256px frame uses PNG for high-resolution application logos.
class BuildIcon {
 static byte[] Png(BitmapSource bitmap){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=new MemoryStream()){encoder.Save(stream);return stream.ToArray();}}
 static RenderTargetBitmap Render(Drawing drawing,int size){var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){dc.PushTransform(new ScaleTransform(size/128.0,size/128.0));dc.DrawDrawing(drawing);dc.Pop();}var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);return bitmap;}
 static byte[] Dib(BitmapSource source){int size=source.PixelWidth,stride=size*4,maskStride=((size+31)/32)*4;var straight=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);byte[] pixels=new byte[stride*size];straight.CopyPixels(pixels,stride,0);using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){writer.Write(40);writer.Write(size);writer.Write(size*2);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(0);writer.Write(stride*size);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);for(int y=size-1;y>=0;y--)writer.Write(pixels,y*stride,stride);for(int y=size-1;y>=0;y--){var mask=new byte[maskStride];for(int x=0;x<size;x++)if(pixels[(y*size+x)*4+3]==0)mask[x/8]|=(byte)(128>>(x%8));writer.Write(mask);}return stream.ToArray();}}
 [STAThread] static void Main(string[] args){if(args.Length!=3&&args.Length!=4)throw new ArgumentException("source.xaml output.ico preview.png [color]");DrawingImage image;using(var xml=XmlReader.Create(args[0]))image=(DrawingImage)XamlReader.Load(xml);if(args.Length==4){var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(args[3]));foreach(GeometryDrawing shape in ((DrawingGroup)image.Drawing).Children)shape.Brush=brush;}image.Freeze();
  File.WriteAllBytes(Path.ChangeExtension(args[1],".png"),Png(Render(image.Drawing,1024)));
  int[] sizes={16,20,24,32,40,48,64,96,128,256};var frames=new List<byte[]>();foreach(int size in sizes){var rendered=Render(image.Drawing,size);frames.Add(size==256?Png(rendered):Dib(rendered));}
  using(var writer=new BinaryWriter(File.Create(args[1]))){writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;for(int i=0;i<sizes.Length;i++){writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)0);writer.Write((byte)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;}foreach(byte[] frame in frames)writer.Write(frame);}
  var sheet=new DrawingVisual();using(var dc=sheet.RenderOpen()){dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(16,17,22)),null,new Rect(0,0,500,160));dc.DrawRectangle(Brushes.White,null,new Rect(0,160,500,160));int[] previewSizes={16,24,32,40,64,128};for(int row=0;row<2;row++){int x=16;foreach(int size in previewSizes){dc.DrawImage(Render(image.Drawing,size),new Rect(x,row*160+(160-size)/2,size,size));x+=size+16;}}}var preview=new RenderTargetBitmap(500,320,96,96,PixelFormats.Pbgra32);preview.Render(sheet);File.WriteAllBytes(args[2],Png(preview));Console.WriteLine("Rendered transparent paw: "+String.Join(", ",sizes));
 }
}
