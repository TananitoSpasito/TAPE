using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Data=System.Collections.Generic.Dictionary<string,object>;

public class Wanted {
    public string Title="", Artist="", Url="", Cover="", Mix="", Error="";
    public double Seconds;
}
public partial class Importer {
    public Action<Wanted> Waiting;
    public Func<Wanted,Song> LibraryMatch;
    public bool Alternatives=true;
    public int Recovered;
    public int Missing;
    public string MatchedUrl="",Progress="",Notice="";
    public static string Link(string s){
        s=s.Trim();
        var markdown=Regex.Match(s,@"\[[^\]]*\]\((https?://[^\s)]+)\)",RegexOptions.IgnoreCase);
        if(markdown.Success)return markdown.Groups[1].Value;
        if(Regex.IsMatch(s,@"^(?:[a-z0-9-]+\.)+[a-z]{2,}/",RegexOptions.IgnoreCase))s="https://"+s;
        if(!s.Any(char.IsWhiteSpace)&&Lib.Web(s))return s;
        var found=Regex.Match(s,@"https?://[^\s""<>]+",RegexOptions.IgnoreCase);
        return found.Success?found.Value.TrimEnd('.',',',')',']','»'):s;
    }
    public static bool IsList(string url){
        if(!Lib.Web(url))return false;
        var uri=new Uri(url);
        if(Regex.IsMatch(uri.AbsolutePath,@"/track(s)?/[^/]+/?$",RegexOptions.IgnoreCase))return false;
        if(uri.Host=="music.apple.com"&&System.Web.HttpUtility.ParseQueryString(uri.Query)["i"]!=null)return false;
        return Regex.IsMatch(uri.AbsolutePath,@"/(playlist|playlists|sets|album|albums)(/|$)",RegexOptions.IgnoreCase);
    }
    public Wanted[] Retry;
    public string Manual;
    static readonly string[] ConvertExt={".mp4",".ogg",".webm",".opus",".mkv",".mov",".oga",".m4v",".mka",".alac",".webma",".3gp",".ts",".mpga"};
    string MediaDir {get{return Path.Combine(Lib.Base,@"tools\media");}}
    string YtExe {get{return Path.Combine(Lib.Base,@"tools\yt-dlp.exe");}}
    static string Quote(string x){return "\""+x.Replace("\""," ").Replace("\r"," ").Replace("\n"," ").TrimEnd('\\')+"\"";}
    static string Domain(string url){return new Uri(url).IdnHost.ToLowerInvariant();}
    static bool Under(string host,string domain){return host==domain||host.EndsWith("."+domain,StringComparison.Ordinal);}
    static double Number(Data d,string key){
        double num;return double.TryParse(Get(d,key),NumberStyles.Float,CultureInfo.CurrentCulture,out num)?num:0;
    }
    static string Summary(string msg){
        return Lib.Clean(Regex.Replace(msg??"","https?://[^\\s]+","[ссылка]"));
    }
    string Tmp(string ext){return Path.Combine(dir,Guid.NewGuid().ToString("N")+ext);}
    public static string NameOf(string url){
        string h=Domain(url);
        if(Under(h,"spotify.com"))return "Spotify";
        if(Under(h,"deezer.com"))return "Deezer";
        if(h.StartsWith("music.yandex."))return "Яндекс Музыка";
        if(h=="music.apple.com")return "Apple Music";
        return Lib.Site(url);
    }
    void Transcode(string path,string to,bool picture=false){
        path=Path.GetFullPath(path);
        string exe=Path.Combine(MediaDir,"ffmpeg.exe");
        if(!File.Exists(exe))throw new Exception("Для этого формата нужен tools\\media\\ffmpeg.exe");
        var start=new ProcessStartInfo(exe){
            CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=dir,RedirectStandardError=true,
            Arguments="-nostdin -hide_banner -loglevel error -y -protocol_whitelist file,pipe -i "+Quote(path)+
                (picture?" -frames:v 1 -vf scale=700:-1 -q:v 3 ":" -map 0:a:0 -vn -sn -dn -ac 2 -ar 44100 -c:a libmp3lame -q:a 2 -fs 536870912 ")+Quote(to)
        };
        using(var p=Process.Start(start)){
            var err=p.StandardError.ReadToEndAsync();
            try{
                while(!p.WaitForExit(160))Check();
                if(p.ExitCode!=0||!File.Exists(to)||new FileInfo(to).Length<128)
                    throw new Exception("Не удалось прочитать "+(picture?"обложку":"аудиодорожку")+". "+Summary(err.Result));
            }finally{if(!p.HasExited)p.Kill();}
        }
    }
    void Place(Song t,string path,bool copy=false){
        string ext=Ext(path);
        bool encode=!new[]{".mp3",".m4a",".wav",".wma",".aiff",".aif",".flac"}.Contains(ext);
        if(!encode){
            try{using(var f=TagLib.File.Create(path)){encode=f.Properties.AudioSampleRate<=0;}
                if(!encode&&ext==".flac")using(var decoder=new NAudio.Wave.AudioFileReader(path))encode=decoder.Length<=0;}
            catch{encode=true;}
        }
        if(encode){
            Status("Преобразую аудио  /  "+t.Title);
            var dest=Tmp(".mp3");Transcode(path,dest);path=dest;ext=".mp3";copy=false;
        }
        t.FileName=t.Id+ext;
        if(copy)File.Copy(path,t.Audio);else File.Move(path,t.Audio);
        Lib.Tags(t);
    }
    void Picture(Song t,string image){
        if(!Lib.Web(image)||t.Image!="")return;
        try{
            var file=Tmp(".pic");Download(image,file,10485760);
            try{using(var f=File.OpenRead(file))Lib.Cover(t,f);}
            catch{
                var jpg=Tmp(".jpg");Transcode(file,jpg,true);using(var f=File.OpenRead(jpg))Lib.Cover(t,f);
            }
        }catch(OperationCanceledException){throw;}catch{}
    }
    void Origin(Song t,Wanted hint){
        if(hint==null)return;
        if(t.Url!=hint.Url){t.AudioUrl=t.Url;t.Url=hint.Url;t.Source=NameOf(t.Url);Recovered++;}
        if(hint.Title!="")t.Title=hint.Title;
        if(hint.Artist!="")t.Artist=hint.Artist;
        Picture(t,hint.Cover);
    }
    void SaveMissing(Wanted h,string error){
        Missing++;
        h.Error=Summary(error);
        if(Waiting!=null)Waiting(h);
        else Errors.Add(h.Title+"  /  "+h.Error);
    }
    void DirectUrl(string url,string mix,string title,Wanted hint=null){
        var old=Find(hint==null?url:hint.Url);
        if(old!=null){Emit(old,mix);return;}
        var path=new Uri(url).AbsolutePath;
        var t=new Song{Url=url,Source=NameOf(url),Title=Lib.Clean(title??Uri.UnescapeDataString(Path.GetFileNameWithoutExtension(path)))};
        string ext=Ext(path);
        var tmp=Tmp(Exts.Contains(ext)||ConvertExt.Contains(ext)?ext:".media");
        Status(t.Title);Download(url,tmp,512*1024*1024);
        Place(t,tmp);Origin(t,hint);Emit(t,mix);
    }
    void ForProcess(string args,Action<Data> line,int timeout){
        if(!File.Exists(YtExe))throw new Exception("Не найден tools\\yt-dlp.exe");
        var start=new ProcessStartInfo(YtExe){
            WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,
            Arguments="--ignore-config --no-plugin-dirs --js-runtimes node --encoding utf-8 --no-progress --no-warnings --socket-timeout 12 --retries 1 --fragment-retries 1 --extractor-retries 1 --no-abort-on-error --no-cache-dir --ffmpeg-location "+Quote(MediaDir)+" "+args
        };
        using(var p=Process.Start(start)){
            string last="";
            p.ErrorDataReceived+=(s,e)=>{if(!string.IsNullOrEmpty(e.Data))last=e.Data;};
            p.BeginErrorReadLine();
            var watch=Stopwatch.StartNew();
            try{
                while(true){
                    var task=p.StandardOutput.ReadLineAsync();
                    while(!task.Wait(150)){Check();if(watch.Elapsed.TotalSeconds>timeout)throw new Exception("Истекло время ожидания ответа площадки.");}
                    Check();
                    string text=task.Result;
                    if(text==null)break;
                    if(!text.StartsWith("{"))continue;
                    Data obj;
                    try{obj=Lib.Json().Deserialize<Data>(text);}catch{continue;}
                    line(obj);watch.Restart();
                }
                p.WaitForExit();
                if(p.ExitCode!=0)throw new Exception(Summary(last==""?"Источник не отдал аудио":last));
            }finally{if(!p.HasExited)p.Kill();}
        }
    }
    List<Data> Lookup(string query,bool many){
        var result=new List<Data>();
        try{
            ForProcess("--flat-playlist --skip-download "+(many?"--yes-playlist ":"--no-playlist --playlist-end 1 ")+
                "--print \"%(.{title,track,artist,uploader,channel,webpage_url,url,thumbnail,duration,playlist_title})j\" -- "+Quote(query),d=>result.Add(d),42);
        }catch(OperationCanceledException){throw;}catch{if(result.Count==0)throw;}
        return result;
    }
    void Extract(string url,string mix,Wanted hint,bool playlist){
        int start=Count;
        Status(NameOf(url)+"  /  Получаю аудио…");
        string args=(playlist?"--yes-playlist ":"--no-playlist --playlist-end 1 ")+
            "--no-simulate --max-filesize 512M --match-filter \"!is_live\" --windows-filenames -f \"ba[ext=m4a]/ba[ext=mp3]/ba/b[acodec!=none]/best\" -o \""+
            Guid.NewGuid().ToString("N")+"-%(autonumber)05d.%(ext)s\" --print \"after_move:%(.{filepath,title,track,artist,uploader,genre,webpage_url,thumbnail,duration,playlist_title})j\" -- "+Quote(url);
        ForProcess(args,d=>{
            string path=Path.GetFullPath(Path.Combine(dir,Get(d,"filepath")));
            if(!path.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return;
            string page=Get(d,"webpage_url");if(!Lib.Web(page))page=url;
            string name=mix??(playlist?Lib.Clean(Get(d,"playlist_title")):"");
            var existing=Find(hint==null?page:hint.Url);
            if(existing!=null){Emit(existing,name);return;}
            var t=new Song{Url=page,Source=NameOf(page),Title=Lib.Clean(Get(d,"track","title"))};
            if(hint!=null&&hint.Seconds>30&&Number(d,"duration")>0&&Number(d,"duration")<hint.Seconds*.8)
                throw new Exception("Получен только фрагмент записи.");
            Place(t,path);
            if(t.Artist=="")t.Artist=Lib.Clean(Get(d,"artist","uploader"));
            if(t.Genre=="")t.Genre=Lib.Clean(Get(d,"genre"));
            if(t.Length==0)t.Length=Number(d,"duration");
            if(hint!=null&&hint.Seconds>30&&t.Length>0&&t.Length<hint.Seconds*.8){
                File.Delete(t.Audio);throw new Exception("Аудио оказалось коротким фрагментом.");
            }
            Origin(t,hint);Picture(t,Get(d,"thumbnail"));
            Emit(t,name);
        },420);
        if(Count==start)throw new Exception("Нет доступной аудиодорожки.");
    }
    static string Normal(string text){
        return Regex.Replace((text??"").ToLowerInvariant().Replace('ё','е'),@"[^\p{L}\p{Nd}]+"," ").Trim();
    }
    static bool ContainsWords(string text,string words){
        return words!=""&&(" "+text+" ").Contains(" "+words+" ");
    }
    public static bool Same(Wanted wanted,string title,string artist,double seconds){
        string need=Normal(wanted.Title),who=Normal(wanted.Artist.Split(',', ';')[0]),got=Normal(title),performer=Normal(artist);
        if(need.Length<2||!ContainsWords(got,need))return false;
        if(who!=""&&!ContainsWords(got+" "+performer,who))return false;
        if(seconds<=0||seconds>3600)return false;
        if(wanted.Seconds>0&&Math.Abs(seconds-wanted.Seconds)>Math.Max(4,Math.Min(9,wanted.Seconds*.03)))return false;
        if(wanted.Seconds<=0&&who=="")return false;
        if(who==""&&need.Length<9)return false;
        foreach(var x in new[]{"remix","cover","karaoke","sped","slowed","live","instrumental","nightcore","reverb","remaster","acoustic","концерт","кавер","минус","ремикс","loop","8d","bass boosted","extended","radio edit","rework","tribute","piano version"}){
            if(ContainsWords(got,x)&&!ContainsWords(need+" "+who,x))return false;
        }
        return true;
    }
    void Resolve(Wanted h,bool original=false,string manual=null){
        Check();int start=Count;
        string error="Не найдено точное совпадение";
        var old=Find(h.Url);
        if(old!=null){Emit(old,h.Mix);return;}
        if(!string.IsNullOrEmpty(manual)){
            if(!Lib.Web(manual))throw new Exception("Нужен адрес http(s).");
            if(IsMedia(manual))DirectUrl(manual,h.Mix,h.Title,h);
            else Extract(manual,h.Mix,h,false);return;
        }
        if(original)try{Extract(h.Url,h.Mix,h,false);return;}
        catch(OperationCanceledException){throw;}catch(Exception ex){error=ex.Message;if(Count>start)return;}
        if(LibraryMatch!=null){
            var local=LibraryMatch(h);
            if(local!=null){Recovered++;MatchedUrl=h.Url;try{Emit(local,h.Mix);}finally{MatchedUrl="";}return;}
        }
        if(Alternatives&&h.Title!=""&&(h.Artist!=""||h.Seconds>0)){
            foreach(string provider in new[]{"ytsearch5:","scsearch5:"}){
                Check();
                string service=provider.StartsWith("yt")?"YouTube":"SoundCloud";
                Status("Поиск  /  "+service+"  /  "+h.Artist+" — "+h.Title);
                try{
                    string words=Lib.Clean(h.Artist+" "+h.Title);
                    var hits=Lookup(provider+words,true)
                        .Where(d=>Same(h,Get(d,"track","title"),Get(d,"artist","channel","uploader"),Number(d,"duration")))
                        .OrderBy(d=>Math.Abs(Number(d,"duration")-h.Seconds))
                        .Select(d=>Get(d,"webpage_url","url")).Where(x=>Lib.Web(x)&&x!=h.Url).Distinct().Take(2);
                    foreach(var hit in hits){
                        Check();try{Extract(hit,h.Mix,h,false);return;}
                        catch(OperationCanceledException){throw;}catch(Exception e){error=e.Message;if(Count>start)return;}
                    }
                }catch(OperationCanceledException){throw;}catch(Exception ex){error=ex.Message;}
            }
        }
        SaveMissing(h,error);
    }
    bool IsMedia(string url){
        var ext=Ext(new Uri(url).AbsolutePath);return Exts.Contains(ext)||ConvertExt.Contains(ext);
    }
    public void Site(string url,string overrideName=null){
        if(!Lib.Web(url))throw new Exception("Проверьте адрес страницы.");
        string normalized=Expand(url);
        bool playlist=(AsPlaylist||IsList(normalized))&&overrideName==null;
        var host=Domain(normalized);
        bool catalog=Under(host,"spotify.com")||Under(host,"deezer.com")||host.StartsWith("music.yandex.")||host=="music.apple.com";
        var items=new List<Wanted>();
        string error="";
        if(catalog){
            Status(NameOf(normalized)+"  /  Читаю список…");
            try{items=Catalog(normalized);}
            catch(OperationCanceledException){throw;}catch(Exception e){error=e.Message;}
        }
        int initial=Count;
        if(items.Count==0){
            if(!playlist){var old=Find(normalized);if(old!=null){Emit(old,overrideName);return;}}
            if(IsMedia(normalized))try{DirectUrl(normalized,overrideName,null);return;}
            catch(OperationCanceledException){throw;}catch(Exception e){error=e.Message;}
            try{Extract(normalized,overrideName,null,playlist);return;}
            catch(OperationCanceledException){throw;}catch(Exception e){if(error=="")error=e.Message;}
            if(Count!=initial&&!playlist)return;
            if(!catalog&&!IsMedia(normalized)){
                try{
                    var meta=Lookup(normalized,playlist);
                    foreach(var d in meta){
                        string page=Get(d,"webpage_url","url");if(!Lib.Web(page))page=normalized;
                        if(Find(page)!=null)continue;
                        var h=new Wanted{Title=Lib.Clean(Get(d,"track","title")),Artist=Lib.Clean(Get(d,"artist")),
                            Url=page,Mix=playlist?Lib.Clean(Get(d,"playlist_title")):"",Seconds=Number(d,"duration"),Cover=Get(d,"thumbnail")};
                        Split(h);if(h.Title!="")items.Add(h);
                    }
                }catch(OperationCanceledException){throw;}catch{}
            }
            if(items.Count==0&&Count==initial)try{items=FromPage(normalized,overrideName,playlist);}
            catch(OperationCanceledException){throw;}catch{}
        }
        if(items.Count==0){
            if(Count>initial)return;
            throw new Exception(NameOf(normalized)+"  /  "+Summary(error==""?"Не удалось прочитать страницу":error));
        }
        if(!playlist&&items.Count>1){items=items.Take(1).ToList();Status("Режим «Трек»  /  Только первая песня");}
        int index=0;
        foreach(var h in items){
            if(overrideName!=null||!playlist)h.Mix=overrideName??"";
            if(h.Mix==""&&playlist)h.Mix=NameOf(normalized)+"  /  "+Lib.Clean(items.First().Title);
            Progress=(++index)+" из "+items.Count+"  /  ";
            Status(h.Title);
            try{Resolve(h,!catalog&&playlist&&h.Url!=normalized);}
            catch(OperationCanceledException){
                foreach(var pending in items.Skip(index-1)){
                    if(pending.Mix=="")pending.Mix=h.Mix;
                    SaveMissing(pending,"Импорт остановлен. Можно возобновить поиск.");
                }
                throw;
            }
        }
        Progress="";
    }
}
