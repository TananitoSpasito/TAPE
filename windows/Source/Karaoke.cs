using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

public partial class Tape {
    Border songPanel;
    TextBox editor;
    ScrollViewer lyricsScroll;
    StackPanel linesPanel;
    Song lyricTrack,lyricCurrent;
    Words sheet;
    List<Cue> cues=new List<Cue>();
    List<TextBlock> cueLabels=new List<TextBlock>();
    readonly HashSet<string> lookedUp=new HashSet<string>();
    bool editing,dirty,writing,autoFollow=true;
    int focusCue=-1,lookupVersion;
    double lyricTarget;
    DispatcherTimer draftTimer,lyricScrollTimer,lyricClock;
    bool LyricsVisible {get{return songPanel!=null&&songPanel.Visibility==Visibility.Visible;}}
    void ShowPart(string id,bool yes){UI<FrameworkElement>(id).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
    void Note(string msg){Txt("SongNote").Text=msg;Txt("SongNote").ToolTip=msg;}
    void SetupLyrics(){
        songPanel=UI<Border>("SongPanel");editor=UI<TextBox>("SongEdit");
        lyricsScroll=UI<ScrollViewer>("SongScroll");linesPanel=UI<StackPanel>("SongLines");
        draftTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(460)};
        draftTimer.Tick+=(s,e)=>{draftTimer.Stop();CommitWords();};
        lyricScrollTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        lyricScrollTimer.Tick+=(s,e)=>{
            double target=Math.Max(0,Math.Min(lyricsScroll.ScrollableHeight,lyricTarget));
            double diff=target-lyricsScroll.VerticalOffset;
            if(Math.Abs(diff)<2.5){lyricsScroll.ScrollToVerticalOffset(target);lyricScrollTimer.Stop();}
            else lyricsScroll.ScrollToVerticalOffset(lyricsScroll.VerticalOffset+.24*diff);
        };
        lyricClock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(105)};
        lyricClock.Tick+=(s,e)=>UpdateCue();
        Wire("Lyrics",ToggleLyrics);Wire("SongClose",HideLyrics);
        Wire("SongPaste",PasteLyrics);Wire("SongStamp",Stamp);
        Wire("SongUndo",()=>{editor.Focus();if(editor.CanUndo)editor.Undo();});
        Wire("SongRestore",()=>{
            var old=Words.Previous(lyricTrack);
            if(old==null){Note("Предыдущей версии пока нет.");return;}
            if(MessageBox.Show(w,"Вернуть предыдущую сохранённую версию текста?","Текст песни",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            old.Store(lyricTrack);sheet=old;draftTimer.Stop();dirty=false;EditWords();Note("Предыдущая версия восстановлена.");
        });
        DataObject.AddPastingHandler(editor,(s,e)=>{
            if(editor.SelectionLength!=editor.Text.Length)return;
            var target=lyricTrack;
            editor.Dispatcher.BeginInvoke(new Action(()=>{
                if(target!=lyricTrack||!editing)return;
                editor.CaretIndex=0;editor.ScrollToHome();CommitWords();
            }));
        });
        Wire("SongDone",FinishEditing);Wire("SongChange",()=>EditWords());
        Wire("SongFind",()=>LookupWords(false));
        Wire("SongPlain",()=>{sheet.Plain=!sheet.Plain;dirty=true;CommitWords();ReadWords();});
        Wire("SongEarly",()=>SetShift(sheet.Offset-.25));Wire("SongLate",()=>SetShift(sheet.Offset+.25));Wire("SongShift",()=>SetShift(0));
        Wire("SongFollow",()=>{autoFollow=true;focusCue=-1;UpdateCue();});
        editor.TextChanged+=(s,e)=>{
            ShowPart("SongHint",editing&&editor.Text.Length==0);
            if(writing||!editing)return;
            lookupVersion++;Btn("SongFind").IsEnabled=true;dirty=true;draftTimer.Stop();
            if(string.IsNullOrWhiteSpace(editor.Text))Note("Поле пустое. Предыдущий текст остаётся сохранённым.");
            else{Note("Сохраняю…");draftTimer.Start();}
        };
        lyricsScroll.PreviewMouseWheel+=(s,e)=>{autoFollow=false;lyricScrollTimer.Stop();};
        lyricsScroll.PreviewMouseDown+=(s,e)=>{if(Parent<System.Windows.Controls.Primitives.ScrollBar>(e.OriginalSource as DependencyObject)!=null){autoFollow=false;lyricScrollTimer.Stop();}};
    }
    void ToggleLyrics(){
        if(LyricsVisible){HideLyrics();return;}
        OpenWords(playing||opened?current:Selected??current);
    }
    void OpenWords(Song t){
        if(t==null){Status("Выберите песню для текста");return;}
        if(!CommitWords())return;
        Words loaded;
        try{loaded=Words.Load(t);}catch(Exception ex){Status("Ошибка чтения текста  /  "+ex.Message);return;}
        lookupVersion++;Btn("SongFind").IsEnabled=true;
        lyricTrack=t;lyricCurrent=current;sheet=loaded;
        ShowPart("PlaylistPanel",false);ShowPart("SongPanel",true);Btn("Lyrics").Foreground=hot;
        CaptionWords();dirty=false;editing=false;
        if(string.IsNullOrWhiteSpace(sheet.Body)){
            EditWords();
            if(db.AutoLyrics&&!t.FileName.StartsWith("Demo/")&&lookedUp.Add(Words.Key(t)))LookupWords(true);
        }else ReadWords();
    }
    void CaptionWords(){
        if(lyricTrack==null)return;
        var name=lyricTrack.Title+(lyricTrack.Artist==""?"":"   /   "+lyricTrack.Artist);
        Txt("SongName").Text=name;Txt("SongName").ToolTip=name;
    }
    void HideLyrics(){
        if(!LyricsVisible||!CommitWords())return;
        lookupVersion++;draftTimer.Stop();lyricClock.Stop();lyricScrollTimer.Stop();
        editing=false;dirty=false;lyricTrack=null;sheet=null;lyricsScroll.ScrollToTop();
        ShowPart("SongPanel",false);ShowPart("PlaylistPanel",true);Btn("Lyrics").Foreground=w.Foreground;
        cueLabels.Clear();cues.Clear();linesPanel.Children.Clear();editor.Clear();tracks.Focus();
    }
    void LyricsOnTrack(){
        if(!LyricsVisible)return;
        if(lyricCurrent!=current){
            if(editing&&(dirty||!string.IsNullOrEmpty(editor.Text))){
                lyricCurrent=current;CaptionWords();Note("Песня сменилась. Правки остаются у песни, указанной над текстом.");
                return;
            }
            if(current==null){HideLyrics();return;}
            OpenWords(current);return;
        }
        CaptionWords();Btn("Lyrics").Foreground=hot;
        if(!editing)ReadWords();
    }
    void EditWords(){
        lyricClock.Stop();lyricScrollTimer.Stop();editing=true;writing=true;
        ShowPart("SongReadBar",false);ShowPart("SongEditBar",true);ShowPart("SongScroll",false);ShowPart("SongEdit",true);
        editor.IsUndoEnabled=false;editor.Text=Words.Normalize(sheet.Body).Replace("\n","\r\n");editor.IsUndoEnabled=true;
        editor.CaretIndex=0;editor.ScrollToHome();writing=false;
        ShowPart("SongHint",editor.Text.Length==0);Txt("SongType").Text="РЕДАКТОР";
        Note("Автосохранение включено. Ctrl+Enter — читать. F8 — поставить время строки.");
        editor.Focus();
    }
    void PasteLyrics(){
        try{
            string text=Clipboard.GetText();
            if(string.IsNullOrWhiteSpace(text)){Note("Сначала скопируйте слова песни.");return;}
            if(editor.Text.Length+text.Length-editor.SelectionLength>Words.Limit){Note("Слишком много текста. Предел — 250 000 символов.");return;}
            editor.Focus();editor.Paste();CommitWords();
        }catch{Note("Нет доступа к буферу. Вставьте слова через Ctrl+V.");}
    }
    bool CommitWords(){
        if(!dirty||sheet==null||lyricTrack==null)return true;
        if(editing){
            string body=Words.Normalize(editor.Text);
            if(string.IsNullOrWhiteSpace(body)){dirty=false;return true;}
            sheet.Body=body;sheet.Source="Вручную";sheet.Plain=false;
        }
        try{
            sheet.Store(lyricTrack);dirty=false;draftTimer.Stop();
            Note("Сохранено на этом компьютере   ·   "+DateTime.Now.ToString("HH:mm:ss"));return true;
        }catch(Exception ex){Note("Не удалось сохранить. "+ex.Message);return false;}
    }
    void FinishEditing(){
        if(!CommitWords())return;
        if(string.IsNullOrWhiteSpace(sheet.Body)){Note("Вставьте текст или нажмите «Найти текст».");return;}
        ReadWords();
    }
    void Stamp(){
        if(!editing||lyricTrack==null)return;
        if(current!=lyricTrack||player==null||!opened){Note("Сначала запустите именно эту песню и поставьте курсор в нужную строку.");editor.Focus();return;}
        var all=editor.Text;
        int at=Math.Min(editor.CaretIndex,all.Length);
        int start=at<=0?0:all.LastIndexOf('\n',at-1)+1;
        int end=all.IndexOf('\n',start);if(end<0)end=all.Length;
        if(end>start&&all[end-1]=='\r')end--;
        string row=Words.TimeTag.Replace(all.Substring(start,end-start),"").TrimStart();
        string value=Words.Clock(player.Position.TotalSeconds)+row;
        editor.Focus();editor.Select(start,end-start);editor.SelectedText=value;
        all=editor.Text;int next=all.IndexOf('\n',start+value.Length);
        while(next>=0&&next+1<all.Length&&(all[next+1]=='\n'||all[next+1]=='\r'))next=all.IndexOf('\n',next+1);
        editor.CaretIndex=next<0?all.Length:next+1;
        int line=editor.GetLineIndexFromCharacterIndex(editor.CaretIndex);
        if(line>=0&&line>=editor.GetLastVisibleLineIndex()-1)editor.ScrollToLine(Math.Max(0,line-2));
    }
    void SetShift(double seconds){
        sheet.Offset=Math.Min(30,Math.Max(-30,seconds));dirty=true;CommitWords();autoFollow=true;focusCue=-1;
        Btn("SongShift").Content=sheet.Offset.ToString("+0.##;-0.##;0")+" с";UpdateCue();
    }
    void ReadWords(){
        editing=false;autoFollow=true;ShowPart("SongReadBar",true);ShowPart("SongEditBar",false);
        ShowPart("SongEdit",false);ShowPart("SongHint",false);ShowPart("SongScroll",true);
        lyricClock.Stop();lyricScrollTimer.Stop();lyricsScroll.ScrollToTop();focusCue=-1;
        cues=sheet.Parse();cueLabels.Clear();linesPanel.Children.Clear();
        bool timed=cues.Count>0&&!sheet.Plain;
        ShowPart("SongPlain",cues.Count>0);
        Btn("SongPlain").Content=timed?"Статично":"Караоке";
        foreach(var n in new[]{"SongEarly","SongLate","SongShift","SongFollow"})ShowPart(n,timed);
        Btn("SongShift").Content=sheet.Offset.ToString("+0.##;-0.##;0")+" с";
        Txt("SongType").Text=timed?"КАРАОКЕ":"ТЕКСТ ПЕСНИ";
        string source=sheet.Source==""?"":sheet.Source+"   ·   ";
        Note(source+(timed?"Нажмите строку, чтобы перейти к ней. «К строке» вернёт автопрокрутку.":"Сохранено на компьютере. Прокручивайте текст мышью или стрелками."));
        if(!timed){
            linesPanel.Children.Add(new TextBlock{Text=sheet.StaticText(),TextWrapping=TextWrapping.Wrap,Foreground=w.Foreground,FontSize=20,LineHeight=32,FontFamily=w.FontFamily});
        }else{
            foreach(var c in cues){
                var entry=c;
                var line=new TextBlock{Text=c.Text==""?"···":c.Text,Foreground=(Brush)w.Resources["muted"],TextWrapping=TextWrapping.Wrap,
                    FontSize=20,LineHeight=30,Padding=new Thickness(0,7,0,7),Cursor=Cursors.Hand,ToolTip=Lib.Time(c.At+sheet.Offset)};
                line.MouseLeftButtonUp+=(s,e)=>{
                    if(current!=lyricTrack||!opened){var song=lyricTrack;Play(song);}
                    if(current==lyricTrack&&opened){seek.Value=Math.Max(0,entry.At+sheet.Offset);autoFollow=true;focusCue=-1;UpdateCue();}
                };
                cueLabels.Add(line);linesPanel.Children.Add(line);
            }
            lyricClock.Start();UpdateCue();
        }
        Btn("Lyrics").Focus();
    }
    void UpdateCue(){
        if(!LyricsVisible||editing||cueLabels.Count==0)return;
        int idx=lyricTrack==current&&opened&&player!=null?Words.Active(cues,player.Position.TotalSeconds-sheet.Offset):-1;
        if(focusCue==idx)return;
        if(focusCue<0){
            foreach(var old in cueLabels){old.Foreground=(Brush)w.Resources["muted"];old.FontWeight=FontWeights.Normal;}
        }else{cueLabels[focusCue].Foreground=(Brush)w.Resources["muted"];cueLabels[focusCue].FontWeight=FontWeights.Normal;}
        focusCue=idx;
        if(idx<0){if(autoFollow)lyricsScroll.ScrollToTop();return;}
        var active=cueLabels[idx];active.Foreground=hot;active.FontWeight=FontWeights.Bold;
        if(autoFollow){
            linesPanel.UpdateLayout();
            lyricTarget=active.TranslatePoint(new Point(0,0),linesPanel).Y-lyricsScroll.ViewportHeight*.36;
            lyricScrollTimer.Start();
        }
    }
    bool LyricsKeys(KeyEventArgs e){
        bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if(e.Key==Key.F6){ToggleLyrics();return true;}
        if(!LyricsVisible)return false;
        if(e.Key==Key.Escape){HideLyrics();return true;}
        if(e.Key==Key.F8&&editing){Stamp();return true;}
        if(editing&&ctrl&&e.Key==Key.S){CommitWords();return true;}
        if(editing&&ctrl&&e.Key==Key.Enter){FinishEditing();return true;}
        if(editing&&editor.IsKeyboardFocusWithin)return false;
        if(!editing&&!ctrl&&!link.IsKeyboardFocusWithin&&(e.Key==Key.Up||e.Key==Key.Down||e.Key==Key.PageUp||e.Key==Key.PageDown)){
            autoFollow=false;lyricScrollTimer.Stop();
            double step=e.Key==Key.Up||e.Key==Key.Down?44:lyricsScroll.ViewportHeight*.86;
            lyricsScroll.ScrollToVerticalOffset(lyricsScroll.VerticalOffset+step*(e.Key==Key.Up||e.Key==Key.PageUp?-1:1));return true;
        }
        if(ctrl&&e.Key==Key.F)HideLyrics();
        return false;
    }
    async void LookupWords(bool automatic){
        var t=lyricTrack;if(t==null)return;
        string artist=t.Artist,title=t.Title;
        if(!automatic){
            var fields=Form("Найти текст в LRCLIB",new[]{"Исполнитель","Название"},new[]{artist,title},"Найти");
            if(fields==null||fields[1]==""||t!=lyricTrack)return;
            artist=fields[0];title=fields[1];
        }
        int version=++lookupVersion;Btn("SongFind").IsEnabled=false;
        Note("Ищу текст в LRCLIB… Можно сразу вставить свой.");
        try{
            var hits=await Task.Run(()=>Words.Search(artist,title,t.Length));
            if(version!=lookupVersion||t!=lyricTrack||!LyricsVisible)return;
            if(hits.Count==0){Note("Текст не найден. Вставьте слова вручную или уточните название.");return;}
            var exact=hits.FirstOrDefault(h=>Words.Exact(h,t));
            if(automatic){
                if(exact!=null&&editor.Text==""&&sheet.Body=="")UseLyrics(exact);
                else Note("Есть похожие записи. Нажмите «Найти текст» для выбора.");
            }else{
                Choose("Выберите версию",hits.Select(h=>(h.Timed()?"Караоке":"Текст")+"  ·  "+Lib.Time(h.duration??0)+"  "+h.artistName+" — "+h.trackName),i=>{
                    if(version!=lookupVersion||lyricTrack!=t)return;
                    if((!string.IsNullOrWhiteSpace(sheet.Body)||editing&&!string.IsNullOrWhiteSpace(editor.Text))&&
                        MessageBox.Show(w,"Заменить сохранённые слова найденной версией?","Текст песни",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                    UseLyrics(hits[i]);
                });
            }
        }catch{if(version==lookupVersion)Note("Сервис текстов не ответил. Можно вставить слова вручную.");}
        finally{if(version==lookupVersion)Btn("SongFind").IsEnabled=true;}
    }
    void UseLyrics(Words.Hit hit){
        var found=new Words{Body=hit.Content(),Source="LRCLIB"};
        try{found.Store(lyricTrack);}catch(Exception e){Note("Ошибка сохранения. "+e.Message);return;}
        sheet=found;dirty=false;draftTimer.Stop();ReadWords();
    }
}
