using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MiniLab {
    internal sealed class VoiceDeviceException:Exception {}
    // The session worker owns all WinMM handles. No callbacks into managed
    // memory, and buffers stay pinned in native memory until unprepared.
    internal sealed class PcmDevice:IAudio {
        [StructLayout(LayoutKind.Sequential, Pack=2)]
        struct Format {
            public ushort tag,channels;
            public uint rate,average;
            public ushort align,bits,extra;
            public Format(int hz,int count){
                tag=1;channels=(ushort)count;rate=(uint)hz;
                align=(ushort)(2*count);average=rate*align;bits=16;extra=0;
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header {
            public IntPtr data;
            public int length,recorded;
            public IntPtr user;
            public int flags,loops;
            public IntPtr next,reserved;
        }
        const string Lib="winmm.dll";
        [DllImport(Lib)] static extern uint waveInOpen(out IntPtr h,uint id,ref Format f,IntPtr callback,IntPtr instance,uint flags);
        [DllImport(Lib)] static extern uint waveOutOpen(out IntPtr h,uint id,ref Format f,IntPtr callback,IntPtr instance,uint flags);
        [DllImport(Lib)] static extern uint waveInPrepareHeader(IntPtr h,IntPtr p,int size);
        [DllImport(Lib)] static extern uint waveInUnprepareHeader(IntPtr h,IntPtr p,int size);
        [DllImport(Lib)] static extern uint waveInAddBuffer(IntPtr h,IntPtr p,int size);
        [DllImport(Lib)] static extern uint waveInStart(IntPtr h);
        [DllImport(Lib)] static extern uint waveInReset(IntPtr h);
        [DllImport(Lib)] static extern uint waveInClose(IntPtr h);
        [DllImport(Lib)] static extern uint waveOutPrepareHeader(IntPtr h,IntPtr p,int size);
        [DllImport(Lib)] static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr p,int size);
        [DllImport(Lib)] static extern uint waveOutWrite(IntPtr h,IntPtr p,int size);
        [DllImport(Lib)] static extern uint waveOutReset(IntPtr h);
        [DllImport(Lib)] static extern uint waveOutClose(IntPtr h);
        static readonly int size=Marshal.SizeOf(typeof(Header));
        static readonly int flags=Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
        static readonly int recorded=Marshal.OffsetOf(typeof(Header),"recorded").ToInt32();
        readonly Queue<IntPtr> capture=new Queue<IntPtr>(),playback=new Queue<IntPtr>();
        IntPtr mic,speaker;
        int rate,channels,queued;
        const int Packet=2400;
        static void Check(uint result){if(result!=0)throw new VoiceDeviceException();}
        static bool Done(IntPtr header){return (Marshal.ReadInt32(header,flags)&1)!=0;}
        void Add(byte[] samples){
            bool input=samples==null;
            int length=input?Packet:samples.Length;
            IntPtr p=Marshal.AllocHGlobal(size+length);
            IntPtr data=IntPtr.Add(p,size);
            Marshal.StructureToPtr(new Header{data=data,length=length},p,false);
            if(!input)Marshal.Copy(samples,0,data,length);
            uint result=input?waveInPrepareHeader(mic,p,size):waveOutPrepareHeader(speaker,p,size);
            if(result!=0){Marshal.FreeHGlobal(p);throw new VoiceDeviceException();}
            (input?capture:playback).Enqueue(p);
            Check(input?waveInAddBuffer(mic,p,size):waveOutWrite(speaker,p,size));
        }
        public PcmDevice(){
            try{
                var fmt=new Format(24000,1);
                Check(waveInOpen(out mic,uint.MaxValue,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
                for(int i=0;i<6;i++)Add(null);
                Check(waveInStart(mic));
            }catch{Dispose();throw;}
        }
        public byte[] Capture(){
            while(playback.Count>0&&Done(playback.Peek())){
                IntPtr done=playback.Peek();
                Check(waveOutUnprepareHeader(speaker,done,size));
                queued-=Marshal.ReadInt32(done,IntPtr.Size);
                Marshal.FreeHGlobal(playback.Dequeue());
            }
            IntPtr p=capture.Peek();
            if(!Done(p))return null;
            int count=Marshal.ReadInt32(p,recorded);
            if(count<0||count>Packet||count%2!=0)throw new VoiceDeviceException();
            byte[] data=new byte[count];
            Marshal.Copy(IntPtr.Add(p,size),data,0,count);
            Marshal.WriteInt32(p,recorded,0);
            Check(waveInAddBuffer(mic,p,size));
            capture.Enqueue(capture.Dequeue());
            return count==0?null:data;
        }
        public void Play(byte[] audio,int hz,int count){
            if(audio.Length==0)return;
            if(hz<8000||hz>96000||count<1||count>2||audio.Length%(2*count)!=0)
                throw new VoiceDeviceException();
            if(speaker==IntPtr.Zero){
                rate=hz;channels=count;
                var fmt=new Format(hz,count);
                Check(waveOutOpen(out speaker,uint.MaxValue,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
            }
            if(hz!=rate||count!=channels||audio.Length>rate*channels*40-queued)throw new VoiceDeviceException();
            Add(audio);queued+=audio.Length;
        }
        public void Dispose(){
            if(mic!=IntPtr.Zero){
                waveInReset(mic);
                foreach(var p in capture)if(waveInUnprepareHeader(mic,p,size)==0)Marshal.FreeHGlobal(p);
                capture.Clear();waveInClose(mic);mic=IntPtr.Zero;
            }
            if(speaker!=IntPtr.Zero){
                waveOutReset(speaker);
                foreach(var p in playback)if(waveOutUnprepareHeader(speaker,p,size)==0)Marshal.FreeHGlobal(p);
                playback.Clear();waveOutClose(speaker);speaker=IntPtr.Zero;
            }
        }
    }
}
