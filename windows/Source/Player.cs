using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

public class Entry {
    public Song Track;
    public bool Current;
    public string Index {get;set;}
    public string Title {get{return Track.Title;}}
    public string Time {get{return Track.Time;}}
    public string Artist {get{return Track.Artist==""?"Без исполнителя":Track.Artist;}}
    public string Genre {get{return Track.Genre==""?"—":Track.Genre;}}
    public string Source {get{return Track.Source;}}
    public string Url {get{return Track.Url;}}
    public string Tint {get{return Current?Tape.Hue:Tape.Dim;}}
    public string Ink {get{return Current?Tape.Hue:Tape.Ink;}}
}
public partial class Tape {
    Window w;
    CollectionData db;
    ListBox tracks;
    TextBox search,link;
    Slider vol,seek;
    Deck player;
    bool playing,opened,internalChange,shuffle,repeat;
    double lastPosition;
    double audible;
    bool counted;
    Song current;
    List<Song> view=new List<Song>();
    Mix queue=new Mix{Name="Очередь"},list;
    List<string> order=new List<string>();
    Stack<string> history=new Stack<string>();
    ShuffleBag bag=new ShuffleBag();
    string dbfile,statsDir;
    int sort;
    string[] sorts={"Порядок","По жанру","Название","Платформа","Артист","Сначала новые"};
    Brush hot;
    Importer importer;
    DispatcherTimer timer,scroll;
    ScrollViewer viewer;
    double target;
    T UI<T>(string id) where T:class{return (T)w.FindName(id);}
    TextBlock Txt(string id){return UI<TextBlock>(id);}
    Button Btn(string id){return UI<Button>(id);}
    void Wire(string name,Action a){Btn(name).Click+=(s,e)=>a();}
    void Status(string s){Txt("Status").Text=s;Txt("Status").ToolTip=s;}
    void Save(){db.Last=current==null?"":current.Id;Lib.Save(dbfile,db);}
    Song ById(string id){return db.Songs.FirstOrDefault(t=>t.Id==id);}
    Song Selected{get{var e=tracks.SelectedItem as Entry;return e==null?null:e.Track;}}
    static void Fatal(Exception e){MessageBox.Show(e.GetBaseException().Message,"TAPE",MessageBoxButton.OK,MessageBoxImage.Warning);}
    [STAThread] public static void Main(string[] args){
        bool first;
        using(var gate=new Mutex(true,@"Local\TapePlayerDesktop_v1",out first)){
            if(!first){
                var active=Process.GetProcessesByName("Tape").FirstOrDefault(p=>p.Id!=Process.GetCurrentProcess().Id&&(p.MainWindowTitle=="TAPE   /   Музыка"||p.MainWindowTitle=="TAPE 3.2   /   Музыка"||p.MainWindowTitle=="TAPE 3.1   /   Музыка"));
                if(active==null){MessageBox.Show("Плеер уже открыт.","TAPE 3.3");return;}
                if(MessageBox.Show("Сейчас запущена предыдущая версия TAPE. Закрыть её и открыть 3.3? Воспроизведение остановится, временная очередь очистится. Медиатека и плейлисты сохранятся.","Обновление TAPE",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                if(!active.CloseMainWindow()||!active.WaitForExit(7000)){MessageBox.Show("Закройте предыдущую версию после завершения импорта и запустите TAPE снова.","TAPE");return;}
                try{if(!gate.WaitOne(2500))return;}catch(AbandonedMutexException){}
            }
            try{
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{Fatal(e.Exception);e.Handled=true;};
                var tape=new Tape();tape.Init();app.Run(tape.w);
            }catch(Exception e){Fatal(e);}
        }
    }
    void Init(){
        RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        using(var xml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(xml);
        w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width);w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height);
        w.MinWidth=Math.Min(w.MinWidth,w.Width);w.MinHeight=Math.Min(w.MinHeight,w.Height);
        hot=(Brush)w.Resources["hot"];
        Directory.CreateDirectory(Lib.Music);Directory.CreateDirectory(Lib.Covers);
        statsDir=Directory.CreateDirectory(Path.Combine(Lib.Root,"History")).FullName;
        dbfile=Path.Combine(Lib.Root,"library.json");
        db=Lib.Read<CollectionData>(dbfile);
        InitFeatures();SetupLyrics();
        if(!File.Exists(dbfile)){
            for(int i=0;i<4;i++){
                var t=new Song{Id="demo"+i,Title=new[]{"Solar Drift","Тёплый шум","After Hours","Орбита"}[i],Artist="TAPE  /  0"+(i+1),
                    Source="Демо",FileName="Demo/"+i+".wav",Genre=new[]{"Synthwave","Lo-fi","Deep House","Ambient"}[i],Length=new[]{24,31,28,35}[i]};
                if(!File.Exists(t.Audio))continue;
                t.Url="TAPE • Sound • Демо";
                var image=Path.ChangeExtension(t.Audio,".jpg");
                if(File.Exists(image)){t.Image=t.Id+".jpg";File.Copy(image,Path.Combine(Lib.Covers,t.Image),true);}
                else Artwork.Save(t,i);
                db.Songs.Add(t);
            }
            Save();
        }
        tracks=UI<ListBox>("Tracks");search=UI<TextBox>("Search");link=UI<TextBox>("Link");
        vol=UI<Slider>("Vol");seek=UI<Slider>("Seek");
        current=ById(db.Last)??db.Songs.FirstOrDefault();
        search.TextChanged+=(s,e)=>{Hint(search,"SearchHint");Btn("Clear").Visibility=search.Text==""?Visibility.Collapsed:Visibility.Visible;Refresh();};
        link.TextChanged+=(s,e)=>Hint(link,"LinkHint");
        DataObject.AddPastingHandler(link,(s,e)=>{
            if(!db.AutoPaste||importer!=null||link.SelectionLength!=link.Text.Length||!e.DataObject.GetDataPresent(DataFormats.UnicodeText))return;
            var pasted=Importer.Link(e.DataObject.GetData(DataFormats.UnicodeText) as string??"");
            if(!Lib.Web(pasted))return;
            e.CancelCommand();link.Text=pasted;Begin(new[]{pasted});
        });
        Wire("Clear",()=>{search.Clear();search.Focus();});
        Wire("Quit",w.Close);Wire("Max",Maximize);Wire("Min",()=>w.WindowState=WindowState.Minimized);
        UI<Border>("Header").MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Maximize();else if(e.LeftButton==MouseButtonState.Pressed)w.DragMove();};
        Wire("Import",()=>{if(importer!=null)importer.Stop=true;else Begin(new[]{link.Text.Trim()});});
        Wire("Files",OpenFiles);
        Wire("Albums",Lists);Wire("DeleteMix",()=>DeletePlaylist(list,w));Wire("Lists",Lists); Wire("NewList",()=>NewMix(null));Wire("Actions",Actions);Wire("Export",Export);
        Wire("Queue",()=>Switch(list==queue?null:queue));
        Wire("Sort",()=>Choose("Сортировка",sorts,i=>{sort=i;Refresh();}));
        Wire("Play",Toggle);Wire("Next",()=>Step(1));Wire("Prev",()=>Step(-1));
        Wire("Shuffle",()=>{shuffle=!shuffle;bag.Clear();ModeButtons();Status(shuffle?"Случайный порядок без повторов":"По порядку");});
        Wire("Repeat",()=>{repeat=!repeat;ModeButtons();Status(repeat?"Повтор трека включён":"Повтор выключен");});
        Wire("Mute",()=>vol.Value=vol.Value>0?0:Math.Max(15,db.Volume*100));
        Wire("ArtMode",()=>{db.StyleMode=(db.StyleMode+1)%3;ApplyTheme();Save();});
        Wire("Stats",Statistics);Wire("Help",Help);
        Txt("Origin").MouseLeftButtonUp+=(s,e)=>{if(current!=null)Copy(current);};
        vol.ValueChanged+=(s,e)=>{if(vol.Value>0)db.Volume=vol.Value/100;if(player!=null)player.Volume=vol.Value/100;Txt("Level").Text=Math.Round(vol.Value)+"%";};
        vol.Value=db.Volume*100;
        seek.ValueChanged+=(s,e)=>{if(!internalChange&&opened){player.Position=TimeSpan.FromSeconds(seek.Value);lastPosition=seek.Value;Txt("Elapsed").Text=Lib.Time(seek.Value);}};
        tracks.PreviewMouseLeftButtonDown+=RowClick;
        tracks.PreviewMouseRightButtonDown+=(s,e)=>{var row=Parent<ListBoxItem>(e.OriginalSource as DependencyObject);if(row!=null){row.IsSelected=true;e.Handled=true;More(Selected);}};
        tracks.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{var b=e.OriginalSource as Button;if(b!=null&&b.Tag as string=="More"){tracks.SelectedItem=b.DataContext;More(Selected);}}));
        w.PreviewKeyDown+=Keys;
        w.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
        w.PreviewDrop+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Handled=true;Begin((string[])e.Data.GetData(DataFormats.FileDrop));}};
        w.Closing+=(s,e)=>{
            if(importer!=null){importer.Stop=true;Status("Останавливаю импорт… Закройте окно после остановки.");e.Cancel=true;return;}
            if(!CommitWords()){e.Cancel=true;return;}
            lookupVersion++;lyricClock.Stop();lyricScrollTimer.Stop();draftTimer.Stop();timer.Stop();scroll.Stop();Tick();Flush();Save();if(player!=null)player.Close();
        };
        timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};timer.Tick+=(s,e)=>Tick();
        scroll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        scroll.Tick+=(s,e)=>{target=Math.Max(0,Math.Min(target,viewer.ScrollableHeight));double diff=target-viewer.VerticalOffset;if(Math.Abs(diff)<3){viewer.ScrollToVerticalOffset(target);scroll.Stop();}else viewer.ScrollToVerticalOffset(viewer.VerticalOffset+diff*.25);};
        tracks.PreviewMouseWheel+=(s,e)=>{
            if(viewer==null)viewer=Child<ScrollViewer>(tracks);if(viewer==null)return;
            e.Handled=true;target=Math.Max(0,Math.Min(viewer.ScrollableHeight,(scroll.IsEnabled?target:viewer.VerticalOffset)-e.Delta*.95));scroll.Start();
        };
        ApplyTheme();Status("Готово  /  Ctrl+L для ввода ссылки");
        w.ContentRendered+=(s,e)=>tracks.Focus();
    }
    void Maximize(){w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    static T Parent<T>(DependencyObject x) where T:DependencyObject{
        while(x!=null&&!(x is T))x=VisualTreeHelper.GetParent(x);return x as T;
    }
    static T Child<T>(DependencyObject x) where T:DependencyObject{
        if(x is T)return x as T;for(int i=0;i<VisualTreeHelper.GetChildrenCount(x);i++){var c=Child<T>(VisualTreeHelper.GetChild(x,i));if(c!=null)return c;}return null;
    }
    void Hint(TextBox b,string name){Txt(name).Visibility=b.Text==""?Visibility.Visible:Visibility.Collapsed;}
    void Refresh(Song focus=null){
        scroll.Stop();
        var pick=focus??Selected??current;
        IEnumerable<Song> items=db.Songs;
        if(list!=null){var map=db.Songs.ToDictionary(x=>x.Id);items=list.Ids.Where(map.ContainsKey).Select(id=>map[id]);}
        if(list==null&&db.FilterOn)items=FilteredSongs();
        UpdateFilter();
        foreach(string word in search.Text.ToLowerInvariant().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
            items=items.Where(x=>(x.Title+" "+x.Artist+" "+x.Genre+" "+x.Source+" "+(Lib.Web(x.AudioUrl)?Lib.Site(x.AudioUrl):"")).ToLowerInvariant().Contains(word));
        switch(sort){
            case 1:items=items.OrderBy(x=>x.Genre=="").ThenBy(x=>x.Genre).ThenBy(x=>x.Title);break;
            case 2:items=items.OrderBy(x=>x.Title);break;
            case 3:items=items.OrderBy(x=>x.Source);break;
            case 4:items=items.OrderBy(x=>x.Artist);break;
            case 5:items=items.Reverse();break;
        }
        view=items.ToList();
        var source=view.Select((t,i)=>new Entry{Track=t,Current=t==current,Index=t==current?(playing?"▮▮":"►"):(i+1).ToString("00")}).ToList();
        tracks.ItemsSource=source;
        tracks.SelectedIndex=view.Count==0?-1:Math.Max(0,view.IndexOf(pick));
        if(focus!=null&&tracks.SelectedItem!=null)tracks.ScrollIntoView(tracks.SelectedItem);
        Btn("DeleteMix").Visibility=list!=null&&list!=queue?Visibility.Visible:Visibility.Collapsed;
        Txt("ListTitle").Text=(list==null?(db.FilterOn?"Подборка":"Медиатека"):list.Name)+(db.StyleMode==2?"  [v]":"  ▾");
        Btn("Sort").Content="↕  "+sorts[sort];
        Btn("Queue").Content=(list==queue?"← Назад":"Очередь")+"  "+queue.Ids.Count;
        Btn("Queue").Foreground=list==queue?hot:w.Foreground;
        Txt("Empty").Text=view.Count!=0?"":search.Text!=""?"Ничего не найдено. Измените запрос.":list!=null?"Пока пусто. Откройте медиатеку и нажмите ··· у трека.":
            "Перетащите аудиофайлы сюда\nили вставьте ссылку в поле сверху и нажмите Enter.";
        Txt("Total").Text="Треков  "+view.Count.ToString("00")+"   /   "+Lib.Time(view.Sum(t=>t.Length));
        Btn("Export").IsEnabled=view.Count>0;
    }
    void ShowArt(){
        LyricsOnTrack();
        var t=current;var art=UI<Image>("Art");
        BitmapSource img=null;
        if(t!=null&&t.Image!="")try{using(var stream=File.OpenRead(Path.Combine(Lib.Covers,t.Image)))img=Lib.Bitmap(stream,760);}catch{}
        art.Source=CoverView(t,img);
        art.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(260)));
        Btn("ArtMode").Content=new[]{"ASCII  0%","ASCII  50%","ASCII  100%"}[db.StyleMode];
        Txt("TitleText").Text=t==null?"TAPE":t.Title;Txt("TitleText").ToolTip=Txt("TitleText").Text;
        Txt("ArtistText").Text=t==null?"Добавьте первый трек":t.Artist==""?"Без исполнителя":t.Artist;
        Txt("Origin").Text=t==null?"":t.Source+(t.AudioUrl==""?"":" → "+Lib.Site(t.AudioUrl))+"   /   "+(t.Genre==""?"Жанр не указан":t.Genre)+"  ↗";
        Txt("Origin").ToolTip=t==null?null:t.Url+(t.AudioUrl==""?"":"\nАудио  /  "+t.AudioUrl)+"\nНажмите, чтобы скопировать источник";
        Txt("Duration").Text=t==null?"00:00":t.Time;
    }
    void ModeButtons(){
        Btn("Shuffle").Foreground=shuffle?hot:w.Foreground;
        Btn("Repeat").Foreground=repeat?hot:w.Foreground;
        if(db.StyleMode==2)Btn("Play").Content=playing?"||":"|>";else playShape.Data=Geometry.Parse(playing?"M0 0h6v22h-6z M12 0h6v22h-6z":"M0,0 L18,11 0,22 Z");
        Txt("Mode").Text=(db.StyleMode==0?"":"//  ")+(playing?"СЕЙЧАС ИГРАЕТ":opened?"ПАУЗА":"НА ПЛЁНКЕ");
    }
    void Toggle(){
        if(player==null||!opened){if(LyricsVisible&&lyricTrack!=null)Play(lyricTrack);else SelectPlay(Selected??current);return;}
        if(playing){Tick();player.Pause();playing=false;timer.Stop();Flush();}
        else{player.Play();playing=true;timer.Start();}
        ModeButtons();Refresh();
    }
    void SelectPlay(Song t){
        if(t==null||!view.Contains(t))return;
        order=view.Select(x=>x.Id).ToList();bag.Clear();history.Clear();Play(t);
    }
    void Play(Song t){
        if(t==null)return;
        Tick();Flush();if(player!=null){player.Close();player=null;}
        current=t;opened=false;playing=true;lastPosition=0;audible=0;counted=false;
        ShowArt();ModeButtons();Refresh(t);
        internalChange=true;seek.Maximum=Math.Max(1,t.Length);seek.Value=0;internalChange=false;Txt("Elapsed").Text="00:00";
        try{
            var p=new Deck(t.Audio,db.Fx);player=p;p.Volume=vol.Value/100;
            p.Ended+=err=>w.Dispatcher.BeginInvoke(new Action(()=>{
                if(p!=player)return;
                if(err!=null){StopPlayer();Status("Ошибка аудио  /  "+err.Message);return;}
                Tick();if(repeat)Play(t);else Step(1,true);
            }));
            opened=true;if(p.Duration>0){t.Length=p.Duration;seek.Maximum=Math.Max(1,t.Length);Txt("Duration").Text=t.Time;}
            p.Play();timer.Start();Status("Играет  /  "+t.Title);
        }catch(Exception ex){StopPlayer();Status("Ошибка воспроизведения  /  "+ex.GetBaseException().Message);}
    }
    void StopPlayer(){
        Tick();Flush();var p=player;player=null;if(p!=null)p.Close();timer.Stop();playing=false;opened=false;
        internalChange=true;seek.Value=0;internalChange=false;Txt("Elapsed").Text="00:00";ModeButtons();Refresh();
    }
    void Step(int dir,bool ended=false){
        if(!ended||order.Count==0){
            if(!ended&&view.Count==0){Status("В списке нет треков");return;}
            var ids=view.Select(t=>t.Id).ToList();
            if(ids.Count>0&&!order.SequenceEqual(ids)){order=ids;bag.Clear();history.Clear();}
        }
        if(order.Count==0){StopPlayer();return;}
        string id=current==null?"":current.Id;
        int i=order.IndexOf(id);
        if(dir<0&&history.Count!=0){Play(ById(history.Pop()));return;}
        if(ended&&!shuffle&&i==order.Count-1){StopPlayer();Status("Плейлист завершён");return;}
        if(dir>0&&i>=0){if(history.Count>=4096)history=new Stack<string>(history.Take(2048).Reverse());history.Push(id);}
        string next=shuffle&&dir>0?bag.Next(order,id):order[i<0?0:(i+dir+order.Count)%order.Count];
        Play(ById(next));
    }
    void Keys(object sender,KeyEventArgs e){
        if(LyricsKeys(e)){e.Handled=true;return;}
        if(editor.IsKeyboardFocusWithin)return;
        if(e.Key==Key.Escape){search.Clear();tracks.Focus();e.Handled=true;return;}
        bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if(ctrl&&(e.Key==Key.L||e.Key==Key.F)){
            var b=e.Key==Key.L?link:search;b.Focus();b.SelectAll();e.Handled=true;return;
        }
        if(e.Key==Key.Enter&&link.IsKeyboardFocusWithin){if(importer==null)Begin(new[]{link.Text.Trim()});e.Handled=true;return;}
        if(e.Key==Key.Enter&&search.IsKeyboardFocusWithin){tracks.Focus();SelectPlay(Selected);e.Handled=true;return;}
        if(link.IsKeyboardFocusWithin||search.IsKeyboardFocusWithin)return;
        switch(e.Key){
            case Key.F1:Help();break;
            case Key.F2:Effects();break;
            case Key.F3:Settings();break;
            case Key.F5:Lists();break;
            case Key.F4:FilterDialog();break;
            case Key.O:if(!ctrl)return;OpenFiles();break;
            case Key.H:if(!ctrl)return;Statistics();break;
            case Key.Q:if(ctrl)Switch(list==queue?null:queue);else if(Selected!=null)Enqueue(Selected);break;
            case Key.Space:Toggle();break;
            case Key.Enter:if(Keyboard.FocusedElement is Button)return;SelectPlay(Selected);break;
            case Key.Up:case Key.Down:
                int k=e.Key==Key.Up?-1:1;
                if(ctrl)vol.Value-=k*5;
                else if(view.Count>0){
                    if(!tracks.IsKeyboardFocusWithin)tracks.Focus();
                    tracks.SelectedIndex=Math.Max(0,Math.Min(view.Count-1,tracks.SelectedIndex+k));
                    if(viewer==null)viewer=Child<ScrollViewer>(tracks);
                    if(viewer!=null){
                        double row=tracks.SelectedIndex*59;
                        if(row<viewer.VerticalOffset||row+59>viewer.VerticalOffset+viewer.ViewportHeight){
                            target=row<viewer.VerticalOffset?row:row+59-viewer.ViewportHeight;
                            scroll.Start();
                        }
                    }
                }
                break;
            case Key.Left:case Key.Right:int n=e.Key==Key.Left?-1:1;if(ctrl)Step(n);else if(opened)seek.Value+=n*5;break;
            case Key.S:case Key.R:case Key.M:Btn(e.Key==Key.S?"Shuffle":e.Key==Key.R?"Repeat":"Mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));break;
            case Key.Apps:if(Selected!=null)More(Selected);break;
            default:return;
        }
        e.Handled=true;
    }
}
