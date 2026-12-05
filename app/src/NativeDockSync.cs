using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
namespace ShifrDesk {
 public class NativeDock {
  [StructLayout(LayoutKind.Sequential)]public struct POINT{public int X,Y;}
  [StructLayout(LayoutKind.Sequential)]public struct RECT{public int Left,Top,Right,Bottom;public Rect Value{get{return new Rect(Left,Top,Math.Max(1,Right-Left),Math.Max(1,Bottom-Top));}}}
  [StructLayout(LayoutKind.Sequential)]struct MONITORINFO{public int Size;public RECT Monitor,Work;public uint Flags;}
  [DllImport("user32.dll")]static extern bool GetCursorPos(out POINT point);
  [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(POINT point);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
  [DllImport("user32.dll")]static extern bool IsWindow(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll",EntryPoint="GetWindowLong")]static extern int GetWindowLong(IntPtr hwnd,int index);
  [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
  [DllImport("user32.dll",SetLastError=true)]static extern IntPtr BeginDeferWindowPos(int count);
  [DllImport("user32.dll",SetLastError=true)]static extern IntPtr DeferWindowPos(IntPtr batch,IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
  [DllImport("user32.dll",SetLastError=true)]static extern bool EndDeferWindowPos(IntPtr batch);
  [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(POINT point,uint flags);
  [DllImport("user32.dll")]static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFO info);
  [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
  [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
  // Synchronous: no activation, resizing or z-order changes. No queued moves
  // can outlive the gesture as happened with SWP_ASYNCWINDOWPOS.
  public const uint MoveFlags=0x0215;
  sealed class PhysicalPixels:IDisposable{IntPtr previous;public PhysicalPixels(){try{previous=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}}public void Dispose(){if(previous!=IntPtr.Zero)SetThreadDpiAwarenessContext(previous);}}
  public string LastError="Ожидает привязки к Mini",MoveStatus="Перетаскивание питомца перемещает связанный блок Mini";
  public int GroupMoveRequests,AtomicMoves,HostReflows,MoveCorrections;
  bool moving,settling,hasMoved;long movingHandle;int movingPid;DockDrag drag=new DockDrag();Rect observedHost;DateTime stableSince,droppedAt;Point heldPet;
  RECT lastBounds;
  static bool IsCodexProcess(uint pid){try{string name=Process.GetProcessById((int)pid).ProcessName;return String.Equals(name,"ChatGPT",StringComparison.OrdinalIgnoreCase)||String.Equals(name,"Codex",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
  public static Point Anchor(int right,int bottom,double x,double y){return new Point(right-x,bottom-y);}
  public static Point Translate(Point origin,Point pressed,Point pointer){return new Point(origin.X+pointer.X-pressed.X,origin.Y+pointer.Y-pressed.Y);}
  public static bool IsFloatingMoveTarget(uint style,uint extendedStyle,bool root){return root&&(style&0x41C10000u)==0&&((style&0x80000000u)!=0||(extendedStyle&0x80u)!=0);}
  public bool Capture(Settings config){using(new PhysicalPixels()){
   POINT point;if(!GetCursorPos(out point)){LastError="Не удалось получить позицию мыши";return false;}IntPtr window=GetAncestor(WindowFromPoint(point),2);uint pid;GetWindowThreadProcessId(window,out pid);
   if(window==IntPtr.Zero||!IsCodexProcess(pid)||!Floating(window)){LastError="Под указателем не плавающий Mini. Наведи мышь на верхнюю середину родного блока и повтори.";return false;}
   RECT bounds;if(!GetWindowRect(window,out bounds)){LastError="Границы окна Codex недоступны";return false;}
   config.NativeWindowHandle=window.ToInt64();config.NativeProcessId=(int)pid;config.NativeRightOffset=bounds.Right-point.X;config.NativeBottomOffset=bounds.Bottom-point.Y;config.NativeDockEnabled=true;moving=settling=hasMoved=false;MoveStatus="Связка готова · общий захват и совместное перемещение";LastError="Привязано к выбранному окну Codex";return true;
  }}
  static bool Floating(IntPtr window){return IsFloatingMoveTarget(unchecked((uint)GetWindowLong(window,-16)),unchecked((uint)GetWindowLong(window,-20)),GetAncestor(window,2)==window);}
  public object Inspect(Settings config){Point anchor;bool valid=TryAnchor(config,out anchor);return new{valid=valid,status=LastError,left=lastBounds.Left,top=lastBounds.Top,width=lastBounds.Right-lastBounds.Left,height=lastBounds.Bottom-lastBounds.Top,anchorX=anchor.X,anchorY=anchor.Y,moving=moving,settling=settling,atomicMoves=AtomicMoves,hostReflows=HostReflows,corrections=MoveCorrections};}
  public bool TryAnchor(Settings config,out Point anchor){using(new PhysicalPixels()){
   anchor=new Point();IntPtr window=new IntPtr(config.NativeWindowHandle);uint pid;if(window==IntPtr.Zero||!IsWindow(window)){LastError="Нет привязки. Выбери Mini в Codex и укажи его блок.";return false;}
   GetWindowThreadProcessId(window,out pid);if(pid!=(uint)config.NativeProcessId||!IsCodexProcess(pid)){LastError="Окно Codex сменилось. Нужна повторная привязка.";return false;}if(!IsWindowVisible(window)||IsIconic(window)){LastError="Блок Codex скрыт; питомец тоже скрыт";return false;}if(!GetWindowRect(window,out lastBounds)){LastError="Не удалось прочитать границы окна Codex";return false;}
   anchor=Anchor(lastBounds.Right,lastBounds.Bottom,config.NativeRightOffset,config.NativeBottomOffset);LastError="Привязано к выбранному окну Codex";return true;
  }}
  bool CheckMoveTarget(Settings config){Point ignored;if(!TryAnchor(config,out ignored)){MoveStatus=LastError;return false;}if(!Floating(new IntPtr(config.NativeWindowHandle))){MoveStatus="Перемещение отклонено: выбранное окно не распознано как плавающий Mini. Повтори привязку.";return false;}return true;}
  public bool BeginMove(Window pet,Settings config,Point pointer){using(new PhysicalPixels()){
   moving=settling=hasMoved=false;if(!CheckMoveTarget(config))return false;RECT bounds;if(!GetWindowRect(new WindowInteropHelper(pet).Handle,out bounds))return false;
   Point pin=Anchor(lastBounds.Right,lastBounds.Bottom,config.NativeRightOffset,config.NativeBottomOffset);drag.Begin(bounds.Value,pointer,pin);heldPet=bounds.Value.TopLeft;observedHost=lastBounds.Value;movingHandle=config.NativeWindowHandle;movingPid=config.NativeProcessId;moving=true;return true;
  }}
  static Rect WorkArea(Point pointer){var info=new MONITORINFO{Size=Marshal.SizeOf(typeof(MONITORINFO))};var monitor=MonitorFromPoint(new POINT{X=(int)Math.Round(pointer.X),Y=(int)Math.Round(pointer.Y)},2);if(!GetMonitorInfo(monitor,ref info))throw new InvalidOperationException("Не удалось определить рабочую область экрана");return info.Work.Value;}
  static double Scale(IntPtr window){try{return Math.Max(1,GetDpiForWindow(window))/96.0;}catch(EntryPointNotFoundException){return 1;}}
  internal bool MovePair(IntPtr native,IntPtr pet,DockStep step){IntPtr batch=BeginDeferWindowPos(2);if(batch!=IntPtr.Zero){batch=DeferWindowPos(batch,native,IntPtr.Zero,(int)Math.Round(step.Native.X),(int)Math.Round(step.Native.Y),0,0,MoveFlags);if(batch!=IntPtr.Zero){batch=DeferWindowPos(batch,pet,IntPtr.Zero,(int)step.Pet.X,(int)step.Pet.Y,0,0,MoveFlags);if(batch!=IntPtr.Zero&&EndDeferWindowPos(batch)){AtomicMoves++;return true;}}}
   // Read actual positions after a failed batch; never advance the pet alone.
   return SetWindowPos(native,IntPtr.Zero,(int)Math.Round(step.Native.X),(int)Math.Round(step.Native.Y),0,0,MoveFlags);
  }
  static bool PlaceAtScreen(IntPtr pet,Point point){RECT current;if(!GetWindowRect(pet,out current))return false;if(current.Left==(int)Math.Round(point.X)&&current.Top==(int)Math.Round(point.Y))return true;return SetWindowPos(pet,IntPtr.Zero,(int)Math.Round(point.X),(int)Math.Round(point.Y),0,0,MoveFlags);}
  void Observe(Rect host){if(host!=observedHost){observedHost=host;HostReflows++;stableSince=DateTime.UtcNow;}}
  public bool MoveTo(Window pet,Settings config,Point pointer){using(new PhysicalPixels()){
   if(!moving)return false;if(config.NativeWindowHandle!=movingHandle||config.NativeProcessId!=movingPid||!CheckMoveTarget(config)){moving=false;MoveStatus="Совместное перемещение остановлено. "+MoveStatus;return false;}
   IntPtr native=new IntPtr(movingHandle),petHandle=new WindowInteropHelper(pet).Handle;RECT petBounds;if(!GetWindowRect(petHandle,out petBounds))return false;Observe(lastBounds.Value);double scale=Scale(native);
   Size hostSize=lastBounds.Value.Size;DockStep step=drag.Plan(lastBounds.Value,petBounds.Value.Size,pointer,WorkArea(pointer),new Size(160*scale,52*scale));bool changed=step.Pet!=drag.PetOrigin;
   if(changed&&!MovePair(native,petHandle,step)){moving=false;MoveStatus="Windows отклонил совместное перемещение (код "+Marshal.GetLastWin32Error()+").";return false;}
   RECT actual;if(!GetWindowRect(native,out actual))return false;if(actual.Value.Size!=hostSize)HostReflows++;Point corrected=drag.Commit(step,actual.Value,hostSize);if(corrected!=step.Pet)MoveCorrections++;
   if(!PlaceAtScreen(petHandle,corrected)){moving=false;MoveStatus="Не удалось согласовать позицию питомца с Mini";return false;}if(GetWindowRect(petHandle,out petBounds)){drag.ReconcilePet(petBounds.Value.TopLeft);heldPet=petBounds.Value.TopLeft;}
   observedHost=actual.Value;Point pin=drag.PinOffset(petBounds.Value.Size);config.NativeRightOffset=actual.Right-heldPet.X-pin.X;config.NativeBottomOffset=actual.Bottom-heldPet.Y-pin.Y;
   if(changed){GroupMoveRequests++;hasMoved=true;}MoveStatus="Общий захват · "+AtomicMoves+" совместных кадров · перестроений Mini: "+HostReflows;return true;
  }}
  public void EndMove(){moving=false;if(hasMoved){settling=true;droppedAt=stableSince=DateTime.UtcNow;hasMoved=false;}}
  public bool Position(Window pet,Settings config,double imageHeight){using(new PhysicalPixels()){
   Point anchor;if(!TryAnchor(config,out anchor))return false;IntPtr petHandle=new WindowInteropHelper(pet).Handle;RECT petBounds;if(!GetWindowRect(petHandle,out petBounds))return false;
   if(settling){if(config.NativeWindowHandle!=movingHandle||config.NativeProcessId!=movingPid){settling=false;return false;}Observe(lastBounds.Value);PlaceAtScreen(petHandle,heldPet);StorePetOffset(pet,config,imageHeight);if((DateTime.UtcNow-stableSince).TotalMilliseconds>=350||(DateTime.UtcNow-droppedAt).TotalMilliseconds>=2000){settling=false;MoveStatus="Питомец и Mini закреплены вместе · общих кадров: "+AtomicMoves+" · перестроений: "+HostReflows;return true;}return false;}
   var source=PresentationSource.FromVisual(pet);if(source==null||source.CompositionTarget==null)return false;double sx=source.CompositionTarget.TransformToDevice.M11,sy=source.CompositionTarget.TransformToDevice.M22;Point target=new Point(Math.Round(anchor.X-config.Size*sx/2),Math.Round(anchor.Y-(imageHeight+8)*sy));PlaceAtScreen(petHandle,target);return false;
  }}
  public void StorePetOffset(Window pet,Settings config,double imageHeight){using(new PhysicalPixels()){
   RECT native,p;var source=PresentationSource.FromVisual(pet);if(source==null||source.CompositionTarget==null||!GetWindowRect(new IntPtr(config.NativeWindowHandle),out native)||!GetWindowRect(new WindowInteropHelper(pet).Handle,out p))return;
   double sx=source.CompositionTarget.TransformToDevice.M11,sy=source.CompositionTarget.TransformToDevice.M22;config.NativeRightOffset=native.Right-(p.Left+config.Size*sx/2);config.NativeBottomOffset=native.Bottom-(p.Top+(imageHeight+8)*sy);
  }}
 }
}
