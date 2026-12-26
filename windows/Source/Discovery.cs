using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Web;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

public class PublicLink {
    public string Url="",Title="";
}
public partial class Importer {
    public static string Platform(string url){
        if(!Lib.Web(url))return "";
        var host=Domain(url);
        if(Under(host,"soundcloud.com"))return "SoundCloud";
        if(Under(host,"spotify.com"))return "Spotify";
        if(Under(host,"youtube.com")||host=="youtu.be")return "YouTube";
        return "";
    }
    public static string PlayableLink(string url){
        var platform=Platform(url);if(platform=="")return "";
        var u=new Uri(url);var path=u.AbsolutePath.TrimEnd('/');
        var seg=path.Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries);
        if(platform=="SoundCloud"){
            if(u.Host!="soundcloud.com"&&u.Host!="www.soundcloud.com"&&u.Host!="m.soundcloud.com")return "";
            if(seg.Length<2||new[]{"discover","stream","settings","you","search","charts","popular","stations","pages","messages","notifications","upload","terms-of-use","jobs","go"}.Contains(seg[0]))return "";
            if(seg.Length==2&&new[]{"tracks","reposts","albums","sets","likes","following","followers","popular-tracks","comments","spotlight"}.Contains(seg[1]))return "";
            if(seg.Length!=2&&(seg.Length!=3||seg[1]!="sets"))return "";
            return "https://soundcloud.com"+path;
        }
        if(platform=="Spotify"){
            var m=Regex.Match(path,@"/(track|album|playlist)/([A-Za-z0-9]{22})$");
            return m.Success?"https://open.spotify.com"+m.Value:"";
        }
        string code=HttpUtility.ParseQueryString(u.Query)["v"];
        if(u.Host=="youtu.be"&&seg.Length>0)code=seg[0];
        if(seg.Length==2&&new[]{"shorts","embed","live"}.Contains(seg[0]))code=seg[1];
        if(!string.IsNullOrEmpty(code)&&Regex.IsMatch(code,@"^[A-Za-z0-9_-]{11}$"))return "https://www.youtube.com/watch?v="+code;
        string list=HttpUtility.ParseQueryString(u.Query)["list"];
        if(path=="/playlist"&&!string.IsNullOrEmpty(list)&&Regex.IsMatch(list,@"^[A-Za-z0-9_-]+$"))return "https://www.youtube.com/playlist?list="+list;
        return "";
    }
    public static bool Feed(string url){
        string service=Platform(url);if(service=="")return false;
        var uri=new Uri(url);string path=uri.AbsolutePath.TrimEnd('/');
        if(uri.Host=="on.soundcloud.com"||uri.Host=="youtu.be")return false;
        if(path=="")return true;
        if(service=="SoundCloud")return Regex.IsMatch(path,@"^/(discover|search|stream|charts|you|popular)(/|$)")||Regex.IsMatch(path,@"^/[^/]+/(sets|likes|tracks|reposts|albums|popular-tracks)$");
        if(service=="Spotify")return Regex.IsMatch(path,@"^/(?:intl-[a-z]+/)?(search|artist|genre|collection|browse|home)(/|$)");
        return Regex.IsMatch(path,@"^/(feed|results|channel|music|trending|explore|c|user|@[^/]+)(/|$)");
    }
    public List<PublicLink> SearchLinks(string service,string text){
        dir=Directory.CreateDirectory(Path.Combine(Lib.Root,"temp",Guid.NewGuid().ToString("N"))).FullName;
        try{
            string key=service=="SoundCloud"?"scsearch15:":"ytsearch15:";
            return Lookup(key+Lib.Clean(text),true).Select(d=>new PublicLink{
                Url=PlayableLink(Get(d,"webpage_url","url")),Title=Lib.Clean(Get(d,"title"))+
                    (Number(d,"duration")>0?"   ·   "+Lib.Time(Number(d,"duration")):"")
            }).Where(x=>x.Url!="").ToList();
        }finally{try{Directory.Delete(dir,true);}catch{}}
    }
}
public class FeedWindow : Window {
    readonly string start,platform;
    readonly Brush accent;
    readonly WebView2 web;
    readonly ListBox list;
    readonly TextBlock note;
    readonly TextBox query;
    readonly Button add,inspect,open,find,returnToWeb;
    readonly Dictionary<string,PublicLink> marked=new Dictionary<string,PublicLink>();
    readonly HashSet<string> shown=new HashSet<string>();
    bool gone,ready;
    Importer engine;
    public string[] Picked=new string[0];
    public int LinkCount {get{return shown.Count;}}
    public string StatusText {get{return note.Text;}}
    public bool LoadedPage {get;private set;}
    Button ButtonFor(string title,Action action){
        var b=new Button{Content=title,Margin=new Thickness(3,2,3,2),Padding=new Thickness(10,7,10,7),Style=(Style)Resources["rim"]};
        b.Click+=(s,e)=>action();return b;
    }
    public FeedWindow(Window owner,string url){
        start=url;platform=Importer.Platform(start);
        Title="TAPE   /   "+platform;Owner=owner;Resources=owner.Resources;FontFamily=owner.FontFamily;
        FontSize=14;Background=owner.Background;Foreground=owner.Foreground;accent=(Brush)Resources["hot"];
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=Math.Min(1110,SystemParameters.WorkArea.Width);Height=Math.Min(775,SystemParameters.WorkArea.Height);
        MinWidth=Math.Min(780,Width);MinHeight=Math.Min(500,Height);
        var root=new DockPanel{Margin=new Thickness(14,10,14,12)};
        Content=root;
        var nav=new DockPanel{Margin=new Thickness(0,0,0,9)};
        DockPanel.SetDock(nav,Dock.Top);root.Children.Add(nav);
        nav.Children.Add(new TextBlock{Text=platform,Foreground=accent,FontSize=17,FontWeight=FontWeights.Bold,Margin=new Thickness(5,0,15,0),VerticalAlignment=VerticalAlignment.Center});
        nav.Children.Add(ButtonFor("←",()=>{if(ready&&web.CanGoBack){Browser();web.GoBack();}}));
        nav.Children.Add(ButtonFor("Лента",()=>{Browser();if(ready)web.CoreWebView2.Navigate(start);}));
        find=ButtonFor("Поиск",Search);DockPanel.SetDock(find,Dock.Right);nav.Children.Add(find);
        query=new TextBox{MaxLength=185,Margin=new Thickness(8,1,6,1),ToolTip="Исполнитель или название песни"};
        query.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Search();}};nav.Children.Add(query);
        note=new TextBlock{Margin=new Thickness(4,0,4,9),Text="Загружаю страницу…",TextTrimming=TextTrimming.CharacterEllipsis,Foreground=(Brush)Resources["muted"]};
        DockPanel.SetDock(note,Dock.Bottom);root.Children.Add(note);
        var foot=new DockPanel{Margin=new Thickness(0,10,0,8)};DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        add=ButtonFor("Добавить  0",Commit);add.Style=(Style)Resources["primary"];add.IsEnabled=false;
        DockPanel.SetDock(add,Dock.Right);foot.Children.Add(add);
        inspect=ButtonFor("Выбрать со страницы",async ()=>await Scan());foot.Children.Add(inspect);inspect.IsEnabled=false;
        returnToWeb=ButtonFor("← К странице",Browser);foot.Children.Add(returnToWeb);returnToWeb.Visibility=Visibility.Collapsed;
        open=ButtonFor("Добавить открытое",()=>{
            string target=Current();
            if(target!=""){marked[target]=new PublicLink{Url=target};Commit();}
        });open.IsEnabled=false;foot.Children.Add(open);
        var clear=ButtonFor("Сбросить",()=>{marked.Clear();foreach(CheckBox b in list.Items)b.IsChecked=false;UpdateCount();});
        clear.HorizontalAlignment=HorizontalAlignment.Left;foot.Children.Add(clear);
        var grid=new Grid();root.Children.Add(grid);
        web=new WebView2{DefaultBackgroundColor=System.Drawing.Color.FromArgb(15,15,17)};
        grid.Children.Add(web);
        list=new ListBox{Foreground=Foreground,Background=Background,BorderBrush=(Brush)Resources["line"],Visibility=Visibility.Collapsed};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);grid.Children.Add(list);
        Loaded+=(s,e)=>StartPage();
        Closed+=(s,e)=>{gone=true;if(engine!=null)engine.Stop=true;web.Dispose();};
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(list.IsVisible)Browser();else Close();}};
    }
    string Current(){
        return ready&&web.Source!=null?Importer.PlayableLink(web.Source.AbsoluteUri):"";
    }
    void UpdateCount(){
        add.Content="Добавить  "+marked.Count;add.IsEnabled=marked.Count>0;
    }
    void Commit(){
        Picked=marked.Keys.ToArray();Close();
    }
    void Browser(){
        list.Visibility=Visibility.Collapsed;web.Visibility=Visibility.Visible;returnToWeb.Visibility=Visibility.Collapsed;
        inspect.Visibility=Visibility.Visible;open.Visibility=Visibility.Visible;
        note.Text="Прокрутите ленту и нажмите «Выбрать со страницы». Можно ввести название в поле сверху.";
    }
    async void StartPage(){
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Lib.Root,"WebView"));
            if(gone)return;
            await web.EnsureCoreWebView2Async(env);
            if(gone)return;
            var core=web.CoreWebView2;
            core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsWebMessageEnabled=false;core.Settings.AreHostObjectsAllowed=false;
            core.Settings.AreDevToolsEnabled=false;
            core.IsMuted=true;
            core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.NewWindowRequested+=(s,e)=>{e.Handled=true;if(Importer.Platform(e.Uri)==platform)core.Navigate(e.Uri);};
            core.DownloadStarting+=(s,e)=>e.Cancel=true;
            core.NavigationStarting+=(s,e)=>{
                if(Importer.Platform(e.Uri)!=platform||!e.Uri.StartsWith("https://",StringComparison.OrdinalIgnoreCase)){e.Cancel=true;return;}
                LoadedPage=false;
            };
            core.SourceChanged+=(s,e)=>{if(!gone)open.IsEnabled=Current()!="";};
            core.NavigationCompleted+=(s,e)=>{
                if(gone)return;
                LoadedPage=true;inspect.IsEnabled=true;open.IsEnabled=Current()!="";
                if(!list.IsVisible)note.Text=e.IsSuccess?"Прокрутите ленту и нажмите «Выбрать со страницы» или найдите трек через поиск.":"Лента не открылась. Попробуйте поиск по названию.";
            };
            ready=true;core.Navigate(start);
        }catch(Exception e){if(!gone)note.Text="Не удалось открыть ленту. Доступен поиск. "+e.GetBaseException().Message;}
    }
    public async Task Scan(){
        #if FEEDTEST
        Console.WriteLine("READY "+ready+" gone "+gone);
        #endif
        if(!ready||gone)return;
        inspect.IsEnabled=false;
        try{
            var rows=await web.CoreWebView2.ExecuteScriptAsync(@"(() => Array.from(document.querySelectorAll('a[href]')).filter(a=>a.getClientRects().length>0).slice(0,3000).map(a=>({Url:a.href,Title:(a.innerText||a.title||a.getAttribute('aria-label')||'').trim().slice(0,185)})))()");
            if(gone)return;
            var links=Lib.Json().Deserialize<PublicLink[]>(rows)??new PublicLink[0];
            #if FEEDTEST
            Console.WriteLine("Page "+web.Source.GetLeftPart(UriPartial.Path)+" "+links.Length+" anchors, e.g. "+string.Join(" ",links.Select(l=>Lib.Web(l.Url)?new Uri(l.Url).AbsolutePath:"").Distinct().Take(9)));
            #endif
            var result=links.Where(l=>Importer.Platform(l.Url)==platform).Select(l=>new PublicLink{
                Url=Importer.PlayableLink(l.Url),Title=Lib.Clean(l.Title.Replace("\n"," "))
            }).Where(l=>l.Url!="").GroupBy(l=>l.Url).Select(g=>g.OrderByDescending(x=>x.Title.Length).First()).ToList();
            ShowLinks(result);
        }catch(Exception ex){
            #if FEEDTEST
            Console.WriteLine(ex.GetBaseException().Message);
            #endif
            if(!gone){note.ToolTip=ex.GetBaseException().Message;note.Text="Не удалось прочитать список. Дождитесь загрузки ленты или воспользуйтесь поиском.";}
        }
        finally{if(!gone)inspect.IsEnabled=true;}
    }
    void ShowLinks(List<PublicLink> results){
        if(gone)return;
        shown.Clear();
        if(results.Count==0){note.Text="Нет видимых треков. Откройте подборку на странице, прокрутите её или введите запрос сверху.";query.Focus();return;}
        web.Visibility=Visibility.Hidden;list.Visibility=Visibility.Visible;inspect.Visibility=Visibility.Collapsed;
        returnToWeb.Visibility=Visibility.Visible;open.Visibility=Visibility.Collapsed;
        list.Items.Clear();
        foreach(var item in results){
            if(!shown.Add(item.Url))continue;
            var entry=item;
            var texts=new StackPanel{Margin=new Thickness(9,0,4,0)};
            texts.Children.Add(new TextBlock{Text=(Importer.IsList(item.Url)?"ПЛЕЙЛИСТ   ":"")+(item.Title==""?Uri.UnescapeDataString(new Uri(item.Url).AbsolutePath):item.Title),FontWeight=FontWeights.Bold,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Foreground});
            texts.Children.Add(new TextBlock{Text=item.Url,Foreground=(Brush)Resources["muted"],FontSize=12,Margin=new Thickness(0,3,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
            var row=new CheckBox{Content=texts,Margin=new Thickness(10,9,10,9),VerticalContentAlignment=VerticalAlignment.Center,IsChecked=marked.ContainsKey(item.Url),Cursor=Cursors.Hand};
            row.Checked+=(s,e)=>{marked[entry.Url]=entry;UpdateCount();};
            row.Unchecked+=(s,e)=>{marked.Remove(entry.Url);UpdateCount();};
            list.Items.Add(row);
        }
        note.Text="Найдено  "+shown.Count+"   /   Отметьте треки или целые плейлисты. Выбор сохранится при переходе к другой странице.";
    }
    async void Search(){
        if(gone||engine!=null)return;
        string q=Lib.Clean(query.Text);if(q==""){note.Text="Введите исполнителя или название песни в строку поиска.";query.Focus();return;}
        if(platform=="Spotify"&&ready){Browser();web.CoreWebView2.Navigate("https://open.spotify.com/search/"+Uri.EscapeDataString(q)+"/tracks");return;}
        engine=new Importer();find.IsEnabled=false;
        note.Text="Ищу записи  /  "+(platform=="Spotify"?"YouTube":platform)+"…";
        try{var result=await Task.Run(()=>engine.SearchLinks(platform,q));if(!gone)ShowLinks(result);}
        catch(Exception e){if(!gone)note.Text="Поиск не удался. "+e.GetBaseException().Message;}
        finally{if(!gone)find.IsEnabled=true;engine=null;}
    }
}
public partial class Tape {
    void PickFeed(string url){
        if(importer!=null)return;
        var picker=new FeedWindow(w,url);picker.ShowDialog();
        if(picker.Picked.Length>0){link.Clear();Begin(picker.Picked);}
        else Status("Выбор закрыт");
    }
}
