using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

public partial class Tape {
    void OpenFiles(){
        var dialog=new OpenFileDialog{Multiselect=true,Filter="Музыка и плейлисты|*.mp3;*.wav;*.m4a;*.flac;*.aac;*.wma;*.aif;*.aiff;*.opus;*.ogg;*.mp4;*.mkv;*.webm;*.m4v;*.mov;*.m3u;*.m3u8"};
        if(dialog.ShowDialog(w)==true)Begin(dialog.FileNames);
    }
    async void Begin(string[] files,Wanted[] retry=null,string manual=null){
        if(importer!=null)return;
        if(LyricsVisible){HideLyrics();if(LyricsVisible)return;}
        if(files.Length==0||files[0]==""){link.Focus();Status("Вставьте ссылку и нажмите Enter");return;}
        if(files.Length==1&&!File.Exists(files[0]))files[0]=Importer.Link(files[0]);
        if(retry==null&&files.Length==1&&Importer.Feed(files[0])){
            string page=files[0];await w.Dispatcher.InvokeAsync(new Action(()=>PickFeed(page)));return;
        }
        var imp=new Importer{AsPlaylist=(db.PlaylistMode||files.Any(Importer.IsList))&&retry==null,Alternatives=db.Alternatives,Retry=retry,Manual=manual};importer=imp;
        var dest=imp.AsPlaylist||retry!=null?null:list;
        if(imp.AsPlaylist&&!files.Any(x=>Lib.Web(x)||x.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".m3u",StringComparison.OrdinalIgnoreCase))) {
            var ans=Form("Импорт плейлиста",new[]{"Название"},new[]{"Плейлист "+(db.Lists.Count+1)});
            if(ans==null||ans[0]==""){importer=null;return;}imp.FileListName=ans[0];
        }
        int added=0;Song first=null;
        Mix from=null;
        imp.Find=url=>w.Dispatcher.Invoke(()=>db.Songs.FirstOrDefault(t=>(t.Url==url||string.Equals(t.Audio,url,StringComparison.OrdinalIgnoreCase))&&File.Exists(t.Audio)));
        imp.Waiting=h=>w.Dispatcher.Invoke(()=>{KeepPending(h);});
        imp.LibraryMatch=h=>w.Dispatcher.Invoke(()=>db.Songs.FirstOrDefault(t=>Importer.Same(h,t.Title,t.Artist,t.Length)&&File.Exists(t.Audio)));
        string previousText=link.Text;
        imp.Status=s=>w.Dispatcher.Invoke(()=>{
            string line="Импорт  /  "+imp.Progress+s;
            Status(line);link.Text=line;link.ScrollToHome();
        });
        imp.Add=(t,name)=>w.Dispatcher.Invoke(()=>{
            db.Pending.RemoveAll(h=>(h.Url==t.Url||h.Url==imp.MatchedUrl)&&(h.Mix==name||string.IsNullOrEmpty(name)));PendingStatus();
            if(imp.AsPlaylist&&string.IsNullOrWhiteSpace(name))name=imp.FileListName??"Импорт "+DateTime.Now.ToString("dd.MM HH-mm");
            if(!db.Songs.Contains(t)){db.Songs.Add(t);added++;}
            if(first==null)first=t;
            if(!string.IsNullOrWhiteSpace(name)){
                var playlist=db.Lists.FirstOrDefault(x=>x.Name==name);
                if(playlist==null){playlist=new Mix{Name=name};db.Lists.Add(playlist);}
                if(!playlist.Ids.Contains(t.Id))playlist.Ids.Add(t.Id);
                if(from==null)from=playlist;
            }
            if(dest!=null&&!dest.Ids.Contains(t.Id))dest.Ids.Add(t.Id);
            if(imp.Count==0&&from!=null&&dest==null){list=from;sort=0;search.Clear();}
            Btn("Import").Content="■ Стоп · "+(imp.Count+1);
            if(imp.Count%10==0)Save();
            if(imp.Count<10||imp.Count%5==0)Refresh();
        });
        Status("Подготовка импорта…");Btn("Import").Content="■  Стоп";Btn("Kind").IsEnabled=false;Btn("Files").IsEnabled=false;link.IsEnabled=false;
        try{await Task.Run(()=>imp.Run(files));}catch(Exception e){imp.Errors.Add(e.GetBaseException().Message);}
        finally{importer=null;Btn("Import").Content=db.StyleMode==2?"[+] ДОБАВИТЬ":"+  Добавить";Btn("Kind").IsEnabled=true;Btn("Files").IsEnabled=true;link.IsEnabled=true;link.Text=previousText;}
        Save();PendingStatus();
        if(first!=null){
            if(retry==null)link.Clear();search.Clear();
            if(dest==null&&from!=null)list=from;
            else if(dest==null&&db.FilterOn&&!FilteredSongs().Contains(first)){list=null;db.FilterOn=false;}
            if(!opened&&!playing){current=first;ShowArt();}
            Refresh(first);Save();tracks.Focus();
        }
        string result=(imp.Stop?"Остановлено. ":"")+"Добавлено: "+added+"  /  Уже было: "+(imp.Count-added);
        if(imp.Recovered>0)result+="  /  Альтернативы: "+imp.Recovered;
        if(imp.Missing>0)result+="  /  Осталось: "+imp.Missing;
        if(imp.Errors.Count>0){
            Status(result+"  /  Ошибок: "+imp.Errors.Count);
            string report=result+"\n\n"+string.Join("\n",imp.Errors.Distinct().Take(4));
            if(!imp.Stop&&first==null&&imp.Alternatives&&!imp.AsPlaylist&&files.Length==1&&Lib.Web(files[0])&&retry==null){
                Choose("Не удалось прочитать ссылку",new[]{"Искать по названию и исполнителю","Показать причину","Закрыть"},n=>{
                    if(n==1)Info("Импорт",report);
                    if(n!=0)return;
                    var query=Form("Поиск другой публикации",new[]{"Исполнитель","Название трека"},new[]{"",""});
                    if(query==null||query.Any(string.IsNullOrWhiteSpace))return;
                    var track=new Wanted{Artist=query[0],Title=query[1],Url=files[0],Mix=dest!=null&&dest!=queue?dest.Name:""};
                    Begin(files,new[]{track});
                });
            }else Info("Импорт",report+"\n\nПроверьте тип ссылки и доступность страницы. Записи без аудио можно открыть в списке «Не найдено».");
        }
        else if(imp.Notice!=""&&!imp.Stop){Status(result);Info("Импорт",result+"\n\n"+imp.Notice);}
        else Status(result);
    }
    void Switch(Mix mix){
        if(LyricsVisible)HideLyrics();list=mix;if(mix==null)db.FilterOn=false;sort=0;search.Clear();Refresh();tracks.Focus();
        tracks.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.3,1,TimeSpan.FromMilliseconds(175)));
    }
    void Lists(){Shelf();}
    void AddTo(Mix mix,Song t){
        if(!mix.Ids.Contains(t.Id)){mix.Ids.Add(t.Id);Status("Добавлено  /  "+mix.Name);}
        else Status("Уже есть  /  "+mix.Name);
        if(mix!=queue)Save();Refresh();
    }
    void Enqueue(Song t){AddTo(queue,t);}
    void NewMix(Song t,bool all=false){
        string[] result=Form("Новый плейлист",new[]{"Название"},new[]{""});
        if(result==null||result[0]=="")return;
        var mix=new Mix{Name=result[0]};
        if(db.Lists.Any(p=>string.Equals(p.Name,mix.Name,StringComparison.CurrentCultureIgnoreCase))){Status("Плейлист с таким названием уже существует");return;}
        db.Lists.Add(mix);if(t!=null)mix.Ids.Add(t.Id);if(all)mix.Ids.AddRange(view.Select(x=>x.Id));
        Save();Status("Создано  /  "+mix.Name);
        if(all)Switch(mix);else if(t==null)Status("Плейлист создан. Добавляйте треки через ···");
    }
    void Actions(){
        var names=new List<string>{"Сохранить список как новый плейлист","Добавить видимые треки в очередь","Открыть папку библиотеки"};
        if(list==queue)names.Add("Очистить очередь");
        else if(list!=null)names.Add("Удалить плейлист");
        else if(db.Songs.Any(t=>t.FileName.StartsWith("Demo/")))names.Add("Убрать демотреки");
        Choose(list==null?"Медиатека":list.Name,names,i=>{
            if(i==0)NewMix(null,true);
            else if(i==1){foreach(var t in view)if(!queue.Ids.Contains(t.Id))queue.Ids.Add(t.Id);Refresh();Status("В очереди: "+queue.Ids.Count);}
            else if(i==2)System.Diagnostics.Process.Start("explorer.exe","\""+Lib.Root+"\"");
            else if(list==queue){queue.Ids.Clear();Refresh();}
            else if(list!=null)DeletePlaylist(list,w);
            else if(Confirm("Убрать демотреки из медиатеки?")){foreach(var t in db.Songs.Where(x=>x.FileName.StartsWith("Demo/")).ToList())Forget(t);}
        });
    }
    void Forget(Song t){
        if(current==t){StopPlayer();current=null;}
        db.Songs.Remove(t);queue.Ids.Remove(t.Id);foreach(var x in db.Lists)x.Ids.Remove(t.Id);order.Remove(t.Id);history.Clear();
        if(current==null){current=db.Songs.FirstOrDefault();ShowArt();}
        Save();Refresh();
    }
    void Copy(Song t){try{Clipboard.SetText(t.Url);Status("Источник скопирован");}catch{Status("Не удалось скопировать ссылку");}}
    void More(Song t){
        if(t==null)return;
        var names=new List<string>{"▶  Воспроизвести","+  В очередь","+  В плейлист","Изменить название, артиста и жанр","Выбрать обложку","Копировать источник","Сохранить аудиофайл как…",list==null?"Убрать из медиатеки":"Убрать из списка","Текст песни / караоке"};
        Choose(t.Title,names,i=>{
            switch(i){
                case 0:SelectPlay(t);break;
                case 1:Enqueue(t);break;
                case 2:Choose("Добавить в плейлист",new[]{"+  Новый плейлист"}.Concat(db.Lists.Select(x=>x.Name)),n=>{if(n==0)NewMix(t);else AddTo(db.Lists[n-1],t);});break;
                case 3:
                    var f=Form("О треке",new[]{"Название","Исполнитель","Жанр"},new[]{t.Title,t.Artist,t.Genre});
                    if(f!=null&&f[0]!=""){t.Title=f[0];t.Artist=f[1];t.Genre=f[2];Save();Refresh(t);if(t==current)ShowArt();}
                    break;
                case 4:
                    var op=new OpenFileDialog{Filter="Обложка|*.jpg;*.png;*.jpeg;*.bmp;*.webp"};
                    if(op.ShowDialog(w)==true){using(var st=File.OpenRead(op.FileName))Lib.Cover(t,st);t.CustomImage=true;Save();if(t==current)ShowArt();}
                    break;
                case 5:if(t.AudioUrl=="")Copy(t);else Choose("Копировать источник",new[]{"Исходная ссылка  /  "+t.Source,"Файл  /  "+Lib.Site(t.AudioUrl)},id=>{Clipboard.SetText(id==0?t.Url:t.AudioUrl);Status("Ссылка скопирована");});break;
                case 6:
                    var ext=Path.GetExtension(t.Audio);
                    var dlg=new SaveFileDialog{FileName=new string(t.Title.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).ToArray())+ext,Filter="Аудио|*"+ext,DefaultExt=ext};
                    if(dlg.ShowDialog(w)==true){File.Copy(t.Audio,dlg.FileName,true);Status("Сохранено  /  "+dlg.FileName);}break;
                case 8:OpenWords(t);break;
                case 7:
                    if(list!=null){list.Ids.Remove(t.Id);Save();Refresh();}
                    else if(Confirm("Убрать трек из медиатеки и списков? Копия на диске останется."))Forget(t);
                    break;
            }
        });
    }
    void Export(){
        if(!CommitWords()||view.Count==0)return;
        Choose("Экспорт  /  "+view.Count,new[]{"Плейлист с аудио, обложками и CSV","Только M3U8 для этого компьютера"},async i=>{
            var dialog=new SaveFileDialog{FileName="Tape.m3u8",Filter="Плейлист M3U8|*.m3u8",DefaultExt=".m3u8"};
            if(dialog.ShowDialog(w)!=true)return;
            string file=dialog.FileName;var songs=view.ToList();
            Status("Экспорт…");
            try{await Task.Run(()=>Lib.Export(file,songs,i==0));Status("Экспортировано  /  "+file);}
            catch(Exception ex){Info("Экспорт",ex.Message);}
        });
    }
    Window Dialog(string title,out StackPanel box,int width=465){
        var win=new Window{Owner=w,Title=title,Width=width,SizeToContent=SizeToContent.Height,MaxHeight=Math.Min(w.ActualHeight-36,720),
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Background=w.Background,Foreground=w.Foreground,
            FontFamily=w.FontFamily,FontSize=14,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        win.Resources=w.Resources;
        box=new StackPanel{Margin=new Thickness(23,17,23,23)};
        var top=new DockPanel{Margin=new Thickness(0,0,0,13)};
        var close=new Button{Content="×",FontSize=18,Padding=new Thickness(9,2,9,2),IsCancel=true};
        DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
        top.Children.Add(new TextBlock{Text=(db.StyleMode==0?"":"//  ")+title,FontSize=19,FontWeight=FontWeights.Bold,Foreground=hot,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});box.Children.Add(top);
        win.Content=new Border{Background=w.Background,BorderBrush=(Brush)w.Resources["line"],BorderThickness=new Thickness(1),Child=new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}};
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
        return win;
    }
    TextBlock Label(string s){return new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,LineHeight=22,Margin=new Thickness(0,6,0,6)};}
    Button ActionBtn(string s,bool accent=false){return new Button{Content=new TextBlock{Text=s,TextTrimming=TextTrimming.CharacterEllipsis},Margin=new Thickness(0,3,0,3),Padding=new Thickness(10,10,10,10),Style=(Style)w.Resources[accent?"primary":"rim"]};}
    void Choose(string title,IEnumerable<string> names,Action<int> select){
        StackPanel box;var win=Dialog(title,out box);
        int choice=-1;
        var buttons=new List<Button>();
        foreach(string name in names){
            var b=ActionBtn(name);int index=buttons.Count;
            string glyph=name.StartsWith("Изменить")?"\uE70F":name.StartsWith("Выбрать обложку")?"\uEB9F":name.StartsWith("Копировать")?"\uE8C8":name.StartsWith("Сохранить")?"\uE74E":name.StartsWith("Удалить")||name.StartsWith("Убрать")||name.StartsWith("Очистить")?"\uE74D":name.StartsWith("Открыть папку")?"\uE8B7":name.StartsWith("Текст песни")?"\uE8D2":name.StartsWith("Добавить")?"\uE710":"";
            if(glyph!=""&&db.StyleMode!=2)b.Content=Symbol(glyph,name);
            b.Click+=(s,e)=>{choice=index;win.Close();};buttons.Add(b);box.Children.Add(b);
        }
        win.Loaded+=(s,e)=>{if(buttons.Count!=0)buttons[0].Focus();};
        win.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Up||e.Key==Key.Down){int index=buttons.IndexOf(Keyboard.FocusedElement as Button);buttons[(index+buttons.Count+(e.Key==Key.Up?-1:1))%buttons.Count].Focus();e.Handled=true;}
        };
        win.ShowDialog();if(choice>=0)select(choice);
    }
    string[] Form(string title,string[] labels,string[] values,string action="Сохранить"){
        StackPanel box;var win=Dialog(title,out box);
        var fields=new List<TextBox>();
        for(int i=0;i<values.Length;i++){
            box.Children.Add(Label(labels[i]));
            var field=new TextBox{Text=values[i],MaxLength=200,Height=37,Margin=new Thickness(0,0,0,10)};
            box.Children.Add(field);fields.Add(field);
        }
        var ok=ActionBtn(action,true);ok.IsDefault=true;ok.Click+=(s,e)=>win.DialogResult=true;box.Children.Add(ok);
        win.Loaded+=(s,e)=>{fields[0].Focus();fields[0].SelectAll();};
        return win.ShowDialog()==true?fields.Select(x=>Lib.Clean(x.Text)).ToArray():null;
    }
    bool Confirm(string text){
        StackPanel box;var win=Dialog("Подтверждение",out box);
        box.Children.Add(Label(text));var yes=ActionBtn("Убрать",true);yes.Click+=(s,e)=>win.DialogResult=true;
        box.Children.Add(yes);var no=ActionBtn("Отмена");no.IsCancel=true;box.Children.Add(no);return win.ShowDialog()==true;
    }
    void Info(string title,string body){StackPanel box;var win=Dialog(title,out box,535);box.Children.Add(Label(body));var done=ActionBtn("Закрыть");done.IsCancel=true;box.Children.Add(done);win.ShowDialog();}
    void Help(){Info("Управление",
        "F2       аудиоэффекты и наборы\nF3       оформление и автозагрузка\nF4       объединение плейлистов\nF5       витрина плейлистов\nF6       слова песни и караоке\nF8       поставить время строки в редакторе\nCtrl+Enter   сохранить и читать текст\nCtrl+L   ссылка → Enter для импорта\nCtrl+O   выбрать файлы или M3U8\nCtrl+F   поиск по открытому списку\nEsc      сбросить поиск и вернуться к трекам\n\n↑ ↓      выбрать трек\nEnter    играть выбранный трек\nПробел   пауза / продолжить\n← →      перемотка на 5 секунд\nCtrl+← → предыдущий / следующий\nCtrl+↑ ↓ громкость     M   без звука\nS        перемешать   R   повтор одного трека\nQ        добавить в очередь\nCtrl+Q   открыть временную очередь\nCtrl+H   статистика\n\nОдин щелчок по строке запускает трек. Правая кнопка или ··· открывает меню трека. Очередь очищается при выходе. Экспорт учитывает поиск и сортировку.");}
}
