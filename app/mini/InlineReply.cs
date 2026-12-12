using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace MiniLab {
    internal partial class MiniWindow {
        Card replyCard;
        readonly Dictionary<string,string> replies=new Dictionary<string,string>();
        TextBox ReplyText {get{return El<TextBox>("ReplyText");}}
        void ReplyChanged(){
            bool empty=String.IsNullOrWhiteSpace(ReplyText.Text);
            El<TextBlock>("ReplyHint").Visibility=ShowIf(ReplyText.Text.Length==0);
            Btn("ReplySend").Visibility=ShowIf(!empty);
            Btn("ReplySend").IsEnabled=!busy&&!empty;
            ReplyText.IsReadOnly=busy;
        }
        void CloseReply(bool sent=false){
            if(replyCard==null)return;
            if(!sent&&ReplyText.Text.Length>0&&replyCard.Id!=null)replies[replyCard.Id]=ReplyText.Text;
            else if(replyCard.Id!=null)replies.Remove(replyCard.Id);
            replyCard=null;ReplyText.Clear();
            El<Border>("ReplyField").Visibility=Visibility.Collapsed;
        }
        void ToggleReply(Card card){
            if(!HasMini||busy)return;
            bool close=card==replyCard;
            CloseReply();
            if(!close){
                if(composing)Compose(false);
                toastUntil=DateTime.MinValue;
                replyCard=card;
                string saved;
                ReplyText.Text=card.Id!=null&&replies.TryGetValue(card.Id,out saved)?saved:"";
                ReplyText.CaretIndex=ReplyText.Text.Length;
                AutomationProperties.SetName(ReplyText,"Продолжить · "+card.Title);
                ReplyChanged();
            }
            Refresh();
            if(!close&&!smoke){Activate();ReplyText.Focus();Keyboard.Focus(ReplyText);}
        }
        // Never transfer an open draft to a different card just because it
        // inherited the same index, label or status in the refreshed feed.
        void PinReply(){
            if(replyCard==null)return;
            var current=visible.FirstOrDefault(c=>c==replyCard||replyCard.Id!=null&&c.Id==replyCard.Id);
            if(current==null&&replyCard.Id==null){
                visible.RemoveAll(c=>c.Id==null&&c.Title==replyCard.Title);
            }
            if(current==null){
                current=local.Cards.FirstOrDefault(c=>replyCard.Id!=null&&c.Id==replyCard.Id)??replyCard;
                visible.Insert(0,current);
                if(visible.Count>3)visible.RemoveAt(3);
            }
            replyCard=current;
        }
        void LayoutReply(){
            int index=visible.IndexOf(replyCard);
            var box=El<Border>("ReplyField");
            box.Visibility=ShowIf(index>=0&&cards.Visibility==Visibility.Visible&&HasMini);
            if(place==null)return;
            int first=Math.Max(0,index+1-place.Rows);
            for(int i=0;i<cards.Children.Count;i++)
                cards.Children[i].Visibility=ShowIf(i>=first&&i<first+place.Rows);
            if(index<0)return;
            Canvas.SetLeft(box,place.CardLeft+14);
            Canvas.SetTop(box,place.CardY+64*(index-first)+56);
        }
        void SendReply(){
            var card=replyCard;
            string text=ReplyText.Text.Trim();
            if(card==null||text==""||busy||smoke||!HasMini||demo!=""||
               El<Border>("ReplyField").Visibility!=Visibility.Visible)return;
            int epoch=generation,pid=Connection.Pid;
            string home=h.CodexHome();
            Act(()=>desktop.ContinueChat(card,text,pid,home,()=>Volatile.Read(ref closed)||
                Volatile.Read(ref suspended)||Volatile.Read(ref generation)!=epoch),()=>{
                if(card.Id!=null)replies.Remove(card.Id);
                CloseReply(true);nextLocal=DateTime.MinValue;Refresh();
            });
        }
    }
}
