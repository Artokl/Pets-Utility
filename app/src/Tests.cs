using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace ShifrDesk {
 public static class SelfTests {
  static List<string> passed=new List<string>();
  static void Check(bool value,string label){if(!value)throw new Exception("FAIL: "+label);passed.Add(label);}
  static string E(string type,string payload){return "{\"timestamp\":\""+DateTime.UtcNow.ToString("o")+"\",\"type\":\""+type+"\",\"payload\":{"+payload+"}}";}
  public static int Run(string root){string temp=System.IO.Path.Combine(root,"test-work");Directory.CreateDirectory(temp);try{
   var r=new RolloutReader("unused");
   r.Feed(E("event_msg","\"type\":\"task_started\",\"turn_id\":\"one\""));
   Check(r.State.Active&&r.State.Phase(false)=="working","Start remains working without tools");
   r.State.LastEventUtc=DateTime.UtcNow.AddMinutes(-30);
   Check(r.State.Phase(false)=="working","No inactivity fallback during a long answer");
   Check(r.State.Phase(true)=="working","A tool-free interval is work, not assumed reasoning");
   r.Feed(E("response_item","\"type\":\"custom_tool_call\",\"call_id\":\"a\""));r.Feed(E("response_item","\"type\":\"function_call\",\"call_id\":\"b\""));
   Check(r.State.Pending.Count==2&&r.State.Phase(true)=="working","Concurrent tool calls tracked independently");
   r.Feed(E("response_item","\"type\":\"custom_tool_call_output\",\"call_id\":\"a\""));
   Check(r.State.Pending.Count==1&&r.State.Active,"One returned tool does not end the answer");
   r.Feed(E("event_msg","\"type\":\"task_complete\",\"turn_id\":\"different\""));Check(r.State.Active,"Unrelated completion cannot close the current turn");
   r.Feed(E("event_msg","\"type\":\"task_complete\",\"turn_id\":\"one\""));Check(!r.State.Active&&r.State.Pending.Count==0&&r.State.Phase(false)=="ready","Explicit completion clears pending tools and shows ready");
   r.State.CompletedUtc=DateTime.UtcNow.AddSeconds(-7);Check(r.State.Phase(false)=="idle","Ready reaction returns to idle");
   r.Feed(E("event_msg","\"type\":\"task_started\",\"turn_id\":\"two\""));r.Feed(E("event_msg","\"type\":\"turn_aborted\",\"turn_id\":\"two\""));Check(!r.State.Active&&r.State.Phase(false)=="failed","Interruption has a distinct reaction");
   r.State.Clear();Check(r.State.Phase(false)=="idle","Manual reset clears a stale unfinished turn");
   string log=System.IO.Path.Combine(temp,"partial.jsonl");string start=E("event_msg","\"type\":\"task_started\",\"turn_id\":\"Юникод\"");
   File.WriteAllText(log,start.Substring(0,start.Length-2),new UTF8Encoding(false));using(var reader=new RolloutReader(log)){reader.Poll();Check(!reader.State.Active,"Incomplete JSON line is buffered");File.AppendAllText(log,start.Substring(start.Length-2)+"\n",new UTF8Encoding(false));reader.Poll();Check(reader.State.Active,"Partial tail is completed on the next poll");File.AppendAllText(log,E("event_msg","\"type\":\"task_complete\",\"turn_id\":\"Юникод\"")+"\n",new UTF8Encoding(false));reader.Poll();Check(!reader.State.Active,"Live appended completion is observed");}
   var missing=new RolloutReader(System.IO.Path.Combine(temp,"does-not-exist"));missing.Poll();Check(missing.Error.Length>0,"Missing source produces a visible diagnostic");missing.Dispose();
   var settings=new Settings();settings.PetName="Шифр";settings.Scenes.Add(new Scene{Name="Фокус",Animation="running",Seconds=0});settings.Bindings["click"]="review";string cfg=System.IO.Path.Combine(temp,"settings.json");settings.Save(cfg);settings.Save(cfg);var loaded=Settings.Load(cfg);Check(loaded.PetName=="Шифр"&&loaded.Scenes.Count==1&&loaded.Animation("click")=="review"&&File.Exists(cfg+".bak"),"Settings and custom scenes survive save/reload with backup");
   var art=new Atlas();art.Load(System.IO.Path.Combine(root,"assets/spritesheet.png"));Check(art.Rows==11&&art.Frames.Length==88,"Packaged v2 artwork loads and crops correctly");
   Check(AnimationInfo.Find("running").Row==7,"Laptop is assigned to working row");for(int ms=0;ms<18000;ms+=37)Check(Enumerable.Range(0,6).Any(i=>Object.ReferenceEquals(art.Frame("running",ms),art.Frames[7,i])),"loop-frame-"+ms);passed.RemoveAll(x=>x.StartsWith("loop-frame-"));passed.Add("Working animation uses only laptop frames over 18 seconds without idle fallback");
   Check(art.Look(0)!=null&&art.Look(15)!=null,"Sixteen look directions available");
   var nativeSettings=new Settings();Check(nativeSettings.NativeDockEnabled,"Mini integration is the default; no unbound duplicate pet");
   System.Windows.Point nativeAnchor=NativeDock.Anchor(1000,800,80,40);Check(nativeAnchor.X==920&&nativeAnchor.Y==760,"Native anchor preserves the user-selected offset from the control window");
   System.Windows.Point shifted=NativeDock.Anchor(1120,830,80,40);Check(shifted.X-nativeAnchor.X==120&&shifted.Y-nativeAnchor.Y==30,"Pet anchor follows native window translation");
   var nativeDock=new NativeDock();System.Windows.Point unused;Check(!nativeDock.TryAnchor(nativeSettings,out unused)&&nativeDock.LastError.Length>0,"Unbound native target fails closed with a diagnostic");
   string legacy=System.IO.Path.Combine(temp,"v02-settings.json");File.WriteAllText(legacy,"{\"NativeDockEnabled\":true}");Check(Settings.Load(legacy).MoveMiniWithPet,"Existing v0.2 settings enable joint dragging on upgrade");
   settings.MoveMiniWithPet=false;settings.Save(cfg);Check(!Settings.Load(cfg).MoveMiniWithPet,"Independent pet adjustment preference survives reload");
   Check(NativeDock.IsFloatingMoveTarget(0x90000000u,0,true)&&NativeDock.IsFloatingMoveTarget(0x10000000u,0x80,true),"Popup and tool windows can be moved without activation");
   Check(!NativeDock.IsFloatingMoveTarget(0x10CF0000u,0,true)&&!NativeDock.IsFloatingMoveTarget(0x91C10000u,0,true),"Main framed window is rejected even if marked as a popup");
   Check(!NativeDock.IsFloatingMoveTarget(0xD0000000u,0x80,true)&&!NativeDock.IsFloatingMoveTarget(0x90000000u,0,false)&&!NativeDock.IsFloatingMoveTarget(0x91000000u,0,true),"Child, non-root and maximized targets are rejected");
   var press=new System.Windows.Point(300,200);var pointer=new System.Windows.Point(-1800,370);var nativeOrigin=new System.Windows.Point(-1900,-50);var petOrigin=new System.Windows.Point(-1700,-200);
   var nativeMoved=NativeDock.Translate(nativeOrigin,press,pointer);var petMoved=NativeDock.Translate(petOrigin,press,pointer);
   Check(nativeMoved.X==-4000&&nativeMoved.Y==120&&petMoved.X-nativeMoved.X==200&&petMoved.Y-nativeMoved.Y==-150,"Drag preserves pair spacing with physical pixels and negative monitor coordinates");
   System.Windows.Point returned=new System.Windows.Point();for(int i=0;i<1000;i++)returned=NativeDock.Translate(nativeOrigin,press,i==999?press:new System.Windows.Point(300+i*.5,200-i*.25));Check(returned==nativeOrigin,"Absolute drag coordinates return to the start without accumulated rounding drift");
   var shipped=new PetLibrary(root);Check(new[]{"codex","dewey","fireball","hoots","rocky","seedy","stacky","bsod","null-signal"}.All(id=>shipped.Find(id)!=null&&shipped.Find(id).Rows==11),"All nine installed Codex pets have full v2 artwork and look directions");
   string fixtureRoot=System.IO.Path.Combine(temp,"library-"+Guid.NewGuid().ToString("N"));var fixture=new PetLibrary(fixtureRoot);string fixtureImage=System.IO.Path.Combine(fixture.Root,"pets/test_initial/spritesheet.png");Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fixtureImage));File.Copy(System.IO.Path.Combine(root,"assets/spritesheet.png"),fixtureImage);
   var initialPet=new PetEntry{Id="test_initial",Name="Одинаковое имя",IsCustom=true,SpriteFile="pets/test_initial/spritesheet.png"};var serializer=new JavaScriptSerializer();PetLibrary.AtomicJson(System.IO.Path.Combine(fixture.Root,"catalog.json"),serializer.Serialize(new PetCatalog{Version=1,Pets=new List<PetEntry>{initialPet}}));fixture.Refresh();
   var newPet=new PetEntry{Id="test_new",Name="Одинаковое имя",IsCustom=true,SpriteFile=initialPet.SpriteFile};string inboxFile=System.IO.Path.Combine(fixture.Root,"inbox/test_new.json");PetLibrary.AtomicJson(inboxFile,serializer.Serialize(newPet));fixture.Refresh();Check(fixture.Entries.Count==2&&fixture.Find("test_new")!=null,"A new Codex export appears on refresh; identical names retain distinct IDs");
   File.WriteAllText(inboxFile,"{\"Id\":");fixture.Refresh();Check(fixture.Entries.Count==2&&fixture.Error.Length>0,"A partial export retains the last valid library snapshot with a diagnostic");
   newPet.Name="Обновлённое имя";PetLibrary.AtomicJson(inboxFile,serializer.Serialize(newPet));fixture.Refresh();Check(fixture.Entries.Count==2&&fixture.Find("test_new").Name==newPet.Name&&fixture.Error=="","Repair and update replace the matching stable ID without duplicating it");
   bool pathRejected=false;try{PetLibrary.ResolveSprite(fixture.Root,"../outside.png");}catch{pathRejected=true;}Check(pathRejected,"Library artwork cannot escape its folder by traversal");
   pathRejected=false;try{PetLibrary.ResolveSprite(fixture.Root,@"\\server\share\sprite.png");}catch{pathRejected=true;}Check(pathRejected,"Remote UNC artwork is rejected before loading");
   string special="Имя & ? # + "+Environment.NewLine+"Запрос";string link=PetCodexBridge.BuildUri(special);var uri=new Uri(link);Check(uri.Scheme=="codex"&&uri.Host=="threads"&&uri.AbsolutePath=="/new"&&Uri.UnescapeDataString(uri.Query.Substring("?prompt=".Length))==special,"Codex draft link safely round-trips Unicode, separators and newlines");
   var draft=PetCodexBridge.Prepare(fixture,"create","Новый",special);var brief=serializer.Deserialize<PetBridgeRequest>(File.ReadAllText(draft.File));Check(brief.Kind=="create"&&brief.Concept==special&&draft.Prompt.Contains("BRIDGE.md")&&draft.Prompt.Contains("Mini"),"Creation prepares a durable brief and Codex handoff without starting generation");
   bool emptyRejected=false;try{PetCodexBridge.Prepare(fixture,"create",""," ");}catch{emptyRejected=true;}Check(emptyRejected,"Empty creation descriptions are blocked before opening Codex");
   settings.SelectedPetId="test_new";settings.NativeRightOffset=55;settings.NativeBottomOffset=70;settings.Save(cfg);var selectedSettings=Settings.Load(cfg);Check(selectedSettings.SelectedPetId=="test_new"&&selectedSettings.NativeRightOffset==55&&selectedSettings.NativeBottomOffset==70&&selectedSettings.Auto==settings.Auto,"Pet selection persists alongside Mini alignment and automation settings");
   var walkClock=new AnimationPlayback();walkClock.Elapsed("running-right",0);double walkElapsed=0;var walkFrames=new HashSet<System.Windows.Media.ImageSource>();for(int ms=35;ms<=7000;ms+=35){string facing=ms%70==0?"running-left":"running-right";walkElapsed=walkClock.Elapsed(facing,ms);walkFrames.Add(art.Frame(facing,walkElapsed));}Check(walkElapsed==7000&&walkFrames.Count>8,"Seven-second drag keeps advancing frames through repeated direction changes");
   Check(walkClock.Elapsed("idle",7100)==0&&walkClock.Elapsed("running-right",7200)==0,"Releasing and starting a new drag resets the animation normally");
   var facingDirection=new DragDirection();facingDirection.Begin(400);for(int i=0;i<100;i++)facingDirection.Update(400+(i%2==0?1:-1));Check(facingDirection.Right,"One-pixel pointer jitter does not reverse walking direction");facingDirection.Update(392);Check(!facingDirection.Right,"A real horizontal reversal changes walking direction");
   int idleDuration=AnimationInfo.Find("idle").Durations.Sum();Check(AnimationInfo.Find("idle").Durations.SequenceEqual(new[]{1680,660,660,840,840,1920})&&idleDuration==6600,"Idle matches the exact native Codex 26.1201.5006 frame timings");
   Check(Object.ReferenceEquals(art.Frame("idle",0),art.Frame("idle",idleDuration))&&!Object.ReferenceEquals(art.Frame("idle",0),art.Frame("idle",1680)),"Native idle advances at the correct frame boundary and loops");
   Check(AnimationInfo.Find("running").Durations.Sum()==820&&AnimationInfo.Find("running-right").Durations.Sum()==1060,"Idle slowdown preserves working and walking speeds");
   FailureTests.Run(Check);
   UpdateTests.Run(root,temp,Check);UpdateExperienceTests.Run(Check);CodexIntegrationTests.Run(Check);ActiveChatTests.Run(temp,Check);
   UniversalMotionTests.Run(root,Check);
   ExtensionTests.Run(temp,Check);
   DirectionalTests.Run(temp,Check);
   AssetReloadTests.Run(root,temp,Check);
   DockDragTests.Run(Check);
#if !MINI_LAB
   MiniReleaseTests.Run(Check);
#endif
   var report=new {ok=true,tests=passed.Count,passed=passed};File.WriteAllText(System.IO.Path.Combine(root,"self-test-report.json"),new JavaScriptSerializer().Serialize(report),Encoding.UTF8);return 0;
  }catch(Exception e){File.WriteAllText(System.IO.Path.Combine(root,"self-test-report.json"),new JavaScriptSerializer().Serialize(new{ok=false,error=e.ToString(),passed=passed}),Encoding.UTF8);return 1;}}
 }
}
