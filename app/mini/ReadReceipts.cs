using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MiniLab {
    // Match both identifiers. The previous answer's receipt often remains
    // in the database until the next turn finishes publishing.
    internal static class ReadReceipts {
        const string Lib="winsqlite3.dll";
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int size,out IntPtr stmt,IntPtr tail);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_column_int(IntPtr stmt,int column);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
        public static bool? IsRead(string home,string id,string turn){
            Guid threadId,turnId;
            if(!Guid.TryParseExact(id,"D",out threadId)||!Guid.TryParseExact(turn,"D",out turnId))return null;
            string file=Path.Combine(home,"state_5.sqlite");
            if(!File.Exists(file))return null;
            IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
            try{
                if(sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0)return null;
                string sql="SELECT first_unread_turn IS NULL FROM thread_read_receipts WHERE thread_id='"+
                    threadId+"' AND last_published_turn='"+turnId+"'";
                if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out stmt,IntPtr.Zero)!=0)return null;
                if(sqlite3_step(stmt)!=100)return null;
                return sqlite3_column_int(stmt,0)!=0;
            }catch(DllNotFoundException){return null;}catch(EntryPointNotFoundException){return null;}
            finally{
                if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
                if(db!=IntPtr.Zero)sqlite3_close(db);
            }
        }
    }

    internal class Completion {
        DateTime focused;
        string last;
        bool seen;
        public bool Hidden(string turn,DateTime completed,bool? read,bool viewing,DateTime now){
            if(last!=turn){last=turn;seen=false;focused=DateTime.MinValue;}
            if(seen)return true;
            if(read.HasValue){
                focused=DateTime.MinValue;
                return seen=read.Value;
            }
            // Older clients may have no receipt table. Only infer reading when
            // this particular chat is selected in the foreground desktop app.
            if(!viewing)focused=DateTime.MinValue;
            else if(focused==DateTime.MinValue)focused=now;
            return seen=(viewing && (now-focused).TotalSeconds>=2) || (now-completed).TotalMinutes>=2;
        }
    }
}
