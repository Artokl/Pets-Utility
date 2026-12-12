using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Media;
using Microsoft.Win32;
using ShifrDesk;

namespace MiniLab {
    // Only read the appearance keys. Keep unknown tables (including fonts,
    // semantic colours and project overrides) out of the global palette.
    internal class MiniTheme {
        internal string Accent,Surface,Ink;
        internal MiniTheme(bool dark=true){
            Surface=dark?"#181818":"#FFFFFF";Ink=dark?"#FFFFFF":"#181818";
        }
        static readonly Regex Section=new Regex(@"^\s*\[([^\]]+)\]\s*(?:#.*)?$",RegexOptions.Compiled);
        static readonly Regex Setting=new Regex(@"^\s*(appearanceTheme|accentColor|appearanceAccentColor|accent|ink|surface)\s*=\s*['""]([^'""]+)['""]\s*(?:#.*)?$",RegexOptions.Compiled);
        internal static MiniTheme Parse(IEnumerable<string> lines,bool systemDark){
            var light=new MiniTheme(false);var dark=new MiniTheme();
            string section="",mode="",legacy=null;
            foreach(var line in lines){
                if(line.TrimStart().StartsWith("[")){
                    var header=Section.Match(line);
                    section=header.Success?header.Groups[1].Value.Trim():"";continue;
                }
                if(section!="desktop"&&section!="desktop.appearanceDarkChromeTheme"&&section!="desktop.appearanceLightChromeTheme")continue;
                var pair=Setting.Match(line);if(!pair.Success)continue;
                string key=pair.Groups[1].Value,value=pair.Groups[2].Value;
                if(section=="desktop"&&key=="appearanceTheme"){mode=value;continue;}
                if(!MiniAccent.Valid(value))continue;
                if(section=="desktop"){
                    if(key=="accentColor"||key=="appearanceAccentColor")legacy=value;
                    continue;
                }
                var theme=section=="desktop.appearanceDarkChromeTheme"?dark:light;
                if(key=="accent")theme.Accent=value;
                if(key=="surface")theme.Surface=value;
                if(key=="ink")theme.Ink=value;
            }
            var chosen=mode=="dark"?dark:mode=="light"?light:systemDark?dark:light;
            if(chosen.Accent==null)chosen.Accent=legacy;
            return chosen;
        }
        static bool SystemDark(){
            try{
                return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))==0;
            }catch(System.Security.SecurityException){return true;}
              catch(UnauthorizedAccessException){return true;}
        }
        internal static MiniTheme Read(string home){
            try{
                using(var f=new FileStream(Path.Combine(home,"config.toml"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var reader=new StreamReader(f)){
                    return Parse(Lines(reader),SystemDark());
                }
            }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        }
        static IEnumerable<string> Lines(TextReader reader){
            string line;while((line=reader.ReadLine())!=null)yield return line;
        }
        internal static Color Mix(Color a,Color b,double fraction){
            return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*fraction),
                (byte)Math.Round(a.G+(b.G-a.G)*fraction),(byte)Math.Round(a.B+(b.B-a.B)*fraction));
        }
        internal static bool Pale(Color c){return c.R*.299+c.G*.587+c.B*.114>=140;}
    }

    internal partial class MiniWindow {
        string appliedTheme;
        MiniTheme palette=new MiniTheme();
        SolidColorBrush ThemeBrush(string key){return (SolidColorBrush)Root.Resources[key];}
        void ApplyTheme(){
            if(local.Theme!=null)palette=local.Theme;
            string accent=palette.Accent??(MiniAccent.Valid(remote.Accent)?remote.Accent:MiniAccent.Default);
            string stamp=palette.Surface+palette.Ink+accent;
            if(appliedTheme==stamp)return;
            appliedTheme=stamp;
            var surface=(SolidColorBrush)U.Brush(palette.Surface);
            var ink=(SolidColorBrush)U.Brush(palette.Ink);
            var primary=(SolidColorBrush)U.Brush(accent);
            var onAccent=MiniTheme.Pale(primary.Color)?U.Brush("#181818"):Brushes.White;
            var background=surface.Color;
            Func<double,SolidColorBrush> tint=amount=>new SolidColorBrush(MiniTheme.Mix(background,ink.Color,amount));
            Root.Resources["MiniSurface"]=surface;
            Root.Resources["MiniInk"]=ink;
            Root.Resources["MiniMuted"]=tint(.654);
            Root.Resources["MiniHint"]=tint(.45);
            Root.Resources["MiniDivider"]=tint(.082);
            Root.Resources["MiniHover"]=tint(.104);
            Root.Resources["MiniPress"]=tint(.18);
            Root.Resources["MiniAccent"]=primary;
            Root.Resources["MiniOnAccent"]=onAccent;
            var card=tint(.026).Color;card.A=230;
            Root.Resources["MiniCard"]=new SolidColorBrush(card);
            var edge=ink.Color;edge.A=56;
            Root.Resources["MiniEdge"]=new SolidColorBrush(edge);
            rendered=null;
        }
    }
}
