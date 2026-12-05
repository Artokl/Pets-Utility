using System;
using System.Windows;
namespace ShifrDesk {
 // Physical pixels; independent of the transparent container's reflow.
 public class DockDrag {
  Point grip;Size originalSize;Point originalPin,currentPin;
  public Point PetOrigin {get;private set;}
  public Point PinOffset(Size petSize){return new Point(originalPin.X*petSize.Width/originalSize.Width,originalPin.Y*petSize.Height/originalSize.Height);}
  public void Begin(Rect pet,Point pointer,Point pin){originalSize=pet.Size;grip=new Point((pointer.X-pet.Left)/pet.Width,(pointer.Y-pet.Top)/pet.Height);originalPin=currentPin=new Point(pin.X-pet.Left,pin.Y-pet.Top);PetOrigin=pet.TopLeft;}
  public DockStep Plan(Rect native,Size petSize,Point pointer,Rect work,Size mini){Point pin=PinOffset(petSize);Point requested=new Point(pointer.X-grip.X*petSize.Width,pointer.Y-grip.Y*petSize.Height);Point pet=ClampPair(requested,petSize,pin,mini,work,8);return new DockStep{Pet=pet,Native=new Point(native.Left+pet.X+pin.X-PetOrigin.X-currentPin.X,native.Top+pet.Y+pin.Y-PetOrigin.Y-currentPin.Y),Pin=pin};}
  public Point Commit(DockStep requested,Point actualNative){PetOrigin=new Point(requested.Pet.X+actualNative.X-requested.Native.X,requested.Pet.Y+actualNative.Y-requested.Native.Y);currentPin=requested.Pin;return PetOrigin;}
  public Point Commit(DockStep requested,Rect actualNative,Size beforeSize){return Commit(requested,actualNative.Size!=beforeSize?requested.Native:actualNative.TopLeft);}
  public void ReconcilePet(Point actual){PetOrigin=actual;}
  public static Point ClampPair(Point origin,Size pet,Point pin,Size mini,Rect work,double margin){double left=Math.Min(0,pin.X-mini.Width/2),right=Math.Max(pet.Width,pin.X+mini.Width/2),top=Math.Min(0,pin.Y),bottom=Math.Max(pet.Height,pin.Y+mini.Height);double minX=work.Left+margin-left,maxX=work.Right-margin-right,minY=work.Top+margin-top,maxY=work.Bottom-margin-bottom;return new Point(Math.Round(Math.Max(minX,Math.Min(Math.Max(minX,maxX),origin.X))),Math.Round(Math.Max(minY,Math.Min(Math.Max(minY,maxY),origin.Y))));}
 }
 public class DockStep {public Point Native,Pet,Pin;}
}
