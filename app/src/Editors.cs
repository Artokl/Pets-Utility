using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ShifrDesk {
 public partial class ControlWindow {
  class AnimationInput {public string Name="",Description="";public int Tempo=1;}
  readonly Dictionary<string,AnimationInput> animationInputs=new Dictionary<string,AnimationInput>();
  FrameworkElement behaviorEditor;string preferredAnimation;
  public void ExtensionsChanged(){if(page=="Анимации"||page=="Поведение"){double offset=contentScroll.VerticalOffset;Navigate(page);contentScroll.ScrollToVerticalOffset(offset);}else RefreshLive();}
  static int Number(TextBox field,int minimum,int maximum,string label){int n;if(!Int32.TryParse(field.Text,out n)||n<minimum||n>maximum)throw new Exception(label+": от "+minimum+" до "+maximum+".");return n;}
  static TextBox Entry(string value,int length=100){return new TextBox{Text=value,MaxLength=length,Margin=new Thickness(0,4,0,12)};}
  static void Attempt(TextBlock status,Action action){try{action();}catch(Exception e){status.Text=e.Message;}}
  void ShowEditor(FrameworkElement editor){Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(editor!=null)editor.BringIntoView();}));}
  void ForgetAnimation(string key){if(StandardMotions.Contains(key)){MessageBox.Show("Стандартные анимации остаются в библиотеке.");return;}if(h.Config.Bindings.Values.Contains(key)||h.Config.Rules.Any(r=>r.Animation==key)){MessageBox.Show("Сначала убери это движение из реакций и правил поведения.");return;}h.Config.CustomAnimations.RemoveAll(a=>a.Id==key);if(h.ManualAnimation==key)h.ManualAnimation=null;h.Save();double offset=contentScroll.VerticalOffset;Navigate("Анимации");contentScroll.ScrollToVerticalOffset(offset);}
  void OpenBehaviorEditor(string animation){preferredAnimation=animation;Navigate("Поведение");ShowEditor(behaviorEditor);}

  void AppendAnimationCreator(){
   body.Children.Add(U.Text("Добавить новую анимацию",24));
   var form=U.Stack();
   form.Children.Add(U.Text("Опиши движение — Codex создаст его для «"+h.Config.PetName+"»",18));
   form.Children.Add(U.Text("Внешность питомца подставится автоматически. Готовое движение появится в этой библиотеке, и его можно будет выбрать в поведении.",13,"#AAA6B7"));
   string pet=h.Config.SelectedPetId??"";AnimationInput draft;if(!animationInputs.TryGetValue(pet,out draft)){draft=new AnimationInput();animationInputs[pet]=draft;}
   form.Children.Add(U.Text("Название · необязательно",13));var name=Entry(draft.Name);name.TextChanged+=delegate{draft.Name=name.Text;};form.Children.Add(name);
   form.Children.Add(U.Text("Что делает питомец?",15));var description=Entry(draft.Description,12000);description.AcceptsReturn=true;description.TextWrapping=TextWrapping.Wrap;description.Height=130;description.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;description.TextChanged+=delegate{draft.Description=description.Text;};form.Children.Add(description);
   form.Children.Add(U.Text("Опиши направление, позу, движения рук и ног и характер движения. Каждое отдельное движение можно создать своим запросом.",12,"#AAA6B7"));
   form.Children.Add(U.Text("Темп",13));var tempo=new ComboBox{ItemsSource=new[]{"Быстрый","Обычный","Спокойный"},SelectedIndex=draft.Tempo,Width=240,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,12)};tempo.SelectionChanged+=delegate{draft.Tempo=tempo.SelectedIndex;};form.Children.Add(tempo);
   var status=U.Text("Кнопка откроет готовый запрос в Codex. Проверь и отправь его там — после создания движение подгрузится автоматически.",12,"#9995A6");
   Action<bool> create=copy=>Attempt(status,()=>{int[] timings={80,120,180};var request=h.Extras.Prepare(h.Config,h.Library.Find(h.Config.SelectedPetId),name.Text,description.Text,timings[tempo.SelectedIndex]);if(copy){Clipboard.SetText(request.Prompt);status.Text="Запрос скопирован. Отправь его в Codex; готовая анимация появится здесь автоматически.";}else{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(request.Uri){UseShellExecute=true});status.Text="Запрос открыт в Codex. Отправь его, чтобы начать создание. Утилита сама подхватит результат.";}});
   var actions=U.Row();actions.Children.Add(U.Button("Создать по описанию",()=>create(false),true));actions.Children.Add(U.Button("Скопировать запрос",()=>create(true)));form.Children.Add(actions);form.Children.Add(status);body.Children.Add(U.Card(form));
   if(!String.IsNullOrEmpty(h.Extras.Error))body.Children.Add(U.Text("Не удалось подхватить результат: "+h.Extras.Error,12,"#E6C7A7"));
  }

  void AppendBehaviorEditor(){
   body.Children.Add(U.Text("Добавить новое поведение",24));
   body.Children.Add(U.Text("Событие → движение. Можно выбрать готовую или созданную по описанию анимацию. Правила сохраняются для «"+h.Config.PetName+"».",13,"#AAA6B7"));
   BehaviorRule editing=null;Button submit=null;var form=U.Stack();behaviorEditor=form;
   form.Children.Add(U.Text("Имя правила",14));var name=Entry("Моё поведение");form.Children.Add(name);
   form.Children.Add(U.Text("Когда",14));var triggers=TriggerInfo.All.Where(t=>BehaviorRule.Triggers.Contains(t.Key)).ToArray();var trigger=new ComboBox{ItemsSource=triggers,SelectedItem=triggers.First(t=>t.Key=="idle"),Margin=new Thickness(0,4,0,12)};form.Children.Add(trigger);
   var hint=U.Text("",12,"#AAA6B7");form.Children.Add(hint);form.Children.Add(U.Text("Выполнить анимацию",14));var animation=AnimationCombo(preferredAnimation??"idle");preferredAnimation=null;form.Children.Add(animation);
   var times=U.Row();var delayField=U.Stack();delayField.Width=260;delayField.Margin=new Thickness(0,0,16,0);delayField.Children.Add(U.Text("Задержка после события, секунд",12,"#AAA6B7"));var delay=Entry("0",4);delayField.Children.Add(delay);times.Children.Add(delayField);
   var durationField=U.Stack();durationField.Width=260;durationField.Children.Add(U.Text("Длительность, секунд",12,"#AAA6B7"));var seconds=Entry("0",4);durationField.Children.Add(seconds);times.Children.Add(durationField);form.Children.Add(times);
   var timeHint=U.Text("",12,"#AAA6B7");form.Children.Add(timeHint);
   Action updateHint=()=>{var t=(TriggerInfo)trigger.SelectedItem;hint.Text=t.Explanation;bool drag=BehaviorRule.Drag(t.Key);delay.IsEnabled=seconds.IsEnabled=!drag;if(drag){delay.Text=seconds.Text="0";timeHint.Text="Играет всё время, пока держишь и тянешь питомца в этом направлении, включая короткие остановки. При смене направления включается соответствующее движение; после отпускания — обычное состояние. Таймер не нужен.";}else{timeHint.Text="0 в длительности — пока сохраняется состояние. Конечная длительность — один запуск при наступлении события. Для наведения, щелчка и запуска нужна длительность больше нуля и задержка 0.";if(BehaviorRule.Gesture(t.Key)){delay.Text="0";if(seconds.Text=="0")seconds.Text="3";}}};trigger.SelectionChanged+=delegate{updateHint();};updateHint();
   var status=U.Text("",12,"#E6C7A7");
   submit=U.Button("Создать поведение",()=>Attempt(status,()=>{var selected=(TriggerInfo)trigger.SelectedItem;var r=new BehaviorRule{Id=editing==null?"rule_"+Guid.NewGuid().ToString("N"):editing.Id,Enabled=editing==null||editing.Enabled,Name=name.Text.Trim(),PetId=h.Config.SelectedPetId,Trigger=selected.Key,Animation=((AnimationInfo)animation.SelectedItem).Key,DelaySeconds=Number(delay,0,3600,"Задержка"),Seconds=Number(seconds,0,3600,"Длительность")};BehaviorRule.Validate(h.Config,r,h.AvailableAnimations());if(editing==null)h.Config.Rules.Add(r);else h.Config.Rules[h.Config.Rules.IndexOf(editing)]=r;h.Rules.Reset();h.Save();h.AddEvent("Поведение сохранено",r.Name);Navigate(page);ShowEditor(behaviorEditor);}),true);form.Children.Add(submit);form.Children.Add(status);body.Children.Add(U.Card(form));
   body.Children.Add(U.Text("Свои правила · "+h.Config.PetName,22));
   var rules=h.Config.Rules.Where(r=>r!=null&&r.PetId==h.Config.SelectedPetId).ToArray();
   if(rules.Length==0)body.Children.Add(U.Text("Создай движение в конце «Анимаций», затем выбери здесь событие — например, перетаскивание вверх или вниз — и назначь ему это движение.",13,"#9995A6"));
   foreach(var rule in rules){var item=rule;var card=U.Stack();var enabled=new CheckBox{Content=item.Name,IsChecked=item.Enabled,FontSize=17,Margin=new Thickness(0,0,0,10)};enabled.Checked+=delegate{item.Enabled=true;h.Rules.Reset();h.Save();};enabled.Unchecked+=delegate{item.Enabled=false;h.Rules.Reset();h.Save();};card.Children.Add(enabled);
    var t=TriggerInfo.All.FirstOrDefault(x=>x.Key==item.Trigger);string time=BehaviorRule.Drag(item.Trigger)?"всё перетаскивание":"задержка "+item.DelaySeconds+" с · "+(item.Seconds==0?"пока состояние активно":item.Seconds+" с");card.Children.Add(U.Text((t==null?item.Trigger:t.Title)+" → "+h.Info(item.Animation).Title+" · "+time,12,"#AAA6B7"));
    var actions=U.Row();actions.Children.Add(U.Button("Изменить",()=>{editing=item;name.Text=item.Name;trigger.SelectedItem=triggers.First(x=>x.Key==item.Trigger);animation.SelectedItem=((AnimationInfo[])animation.ItemsSource).FirstOrDefault(x=>x.Key==item.Animation)??AnimationInfo.All[0];delay.Text=item.DelaySeconds.ToString();seconds.Text=item.Seconds.ToString();submit.Content="Сохранить поведение";status.Text="Редактирование: "+item.Name;ShowEditor(behaviorEditor);}));actions.Children.Add(U.Button("Проверить движение",()=>h.Preview(item.Animation,item.Name+" · предпросмотр",item.Seconds==0?5:item.Seconds)));actions.Children.Add(U.Button("Удалить правило",()=>{h.Config.Rules.Remove(item);h.Rules.Reset();h.Save();Navigate(page);ShowEditor(behaviorEditor);}));card.Children.Add(actions);body.Children.Add(U.Card(card));
   }
   body.Children.Add(U.Text("Во время перетаскивания действует правило выбранного направления. В остальных состояниях ручной предпросмотр имеет приоритет. Правила наведения работают в покое с включённой реакцией, запуска — с включённым приветствием.",12,"#9995A6"));
  }
 }
}
