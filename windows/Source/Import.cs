using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

public partial class Importer {
    public volatile bool Stop;
    public bool AsPlaylist;
    public string FileListName;
    public Action<Song,string> Add;
    public Action<string> Status;
    public Func<string,Song> Find;
    public List<string> Errors=new List<string>();
    public int Count;
    static readonly string[] Exts={".mp3",".m4a",".wav",".wma",".aac",".flac",".aif",".aiff"};
    string dir;
    void Check(){if(Stop)throw new OperationCanceledException();}
    static string Ext(string input){return Path.GetExtension(input).ToLowerInvariant();}
    public void Run(string[] inputs){
        dir=Path.Combine(Lib.Root,"temp",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            if(Retry!=null){foreach(var h in Retry){Check();try{Resolve(h,false,Manual);}catch(OperationCanceledException){throw;}catch(Exception e){SaveMissing(h,e.Message);}}return;}
            foreach(string s in inputs){
                Check();
                try{
                    if(Lib.Web(s)){
                        var u=new Uri(s);
                        var ext=Ext(u.AbsolutePath);
                        if(ext==".m3u"||ext==".m3u8"){
                            var path=Path.Combine(dir,"net.m3u8");Download(s,path,2097152);
                            if(File.ReadLines(path).Any(x=>x.StartsWith("#EXT-X-")))Site(s);else Playlist(path,u);
                        }else Site(s);
                    } else if(File.Exists(s)){
                        if(Ext(s)==".m3u"||Ext(s)==".m3u8")Playlist(s,null);
                        else Local(s,null,null,null,null);
                    }else Errors.Add("Вставьте ссылку http(s) или выберите аудиофайл.");
                }catch(OperationCanceledException){throw;}catch(Exception ex){Errors.Add(ex.Message);}
            }
        }catch(OperationCanceledException){}
        finally{try{Directory.Delete(dir,true);}catch{}}
    }
    void Emit(Song t,string mix){Check();Add(t,mix);Count++;}
    void Playlist(string file,Uri origin){
        var name=Lib.Clean(Path.GetFileNameWithoutExtension(origin==null?file:origin.AbsolutePath));
        if(name=="")name="Импорт";
        string title=null;
        string[] meta=null;
        foreach(var raw in File.ReadLines(file)){
            Check();
            var line=raw.Trim();
            if(line.StartsWith("#EXT-X-"))throw new Exception("Эта ссылка ведёт на поток HLS. Нужен список отдельных треков.");
            if(line.StartsWith("#EXTINF:"))title=line.Substring(line.IndexOf(',')+1);
            if(line.StartsWith("#TAPE:")&&origin==null){try{meta=Lib.Json().Deserialize<string[]>(line.Substring(6));}catch{meta=null;}}
            if(line.StartsWith("#")||line=="")continue;
            try{
                string path=origin==null?line:new Uri(origin,line).AbsoluteUri;
                if(Lib.Web(path)){
                    if(IsMedia(path)) DirectUrl(path,name,title);
                    else if(origin==null)Site(path,name);
                    else throw new Exception("В сетевом M3U нужны прямые ссылки на аудио.");
                }else if(origin==null){
                    string local=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file),line));
                    if(local.StartsWith(@"\\"))throw new Exception("Сетевой путь пропущен.");
                    Local(local,name,title,meta,Path.GetDirectoryName(file));
                }
            }catch(OperationCanceledException){throw;}catch(Exception ex){Errors.Add(ex.Message);}
            title=null;meta=null;
        }
    }
    void Local(string path,string mix,string title,string[] meta,string folder){
        if(!Exts.Contains(Ext(path))&&!ConvertExt.Contains(Ext(path)))throw new Exception("Формат не поддерживается: "+Ext(path));
        if(!File.Exists(path))throw new Exception("Файл не найден: "+Path.GetFileName(path));
        var old=Find(path);
        if(old!=null){Emit(old,mix);return;}
        var t=new Song{Url=path,Source="Файл",Title=Lib.Clean(title??Path.GetFileNameWithoutExtension(path))};
        Status(t.Title);
        Place(t,path,true);
        if(meta!=null&&meta.Length>=6&&meta.All(x=>x!=null)){
            t.Title=Lib.Clean(meta[0]);t.Artist=Lib.Clean(meta[1]);t.Genre=Lib.Clean(meta[2]);
            t.Source=Lib.Clean(meta[3]);if(Lib.Web(meta[4]))t.Url=meta[4];if(meta.Length>6&&Lib.Web(meta[6]))t.AudioUrl=meta[6];
            try{
                string picture=Path.GetFullPath(Path.Combine(folder,meta[5]));
                if(picture.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Ext(picture)==".jpg"&&File.Exists(picture))
                    using(var f=File.OpenRead(picture))Lib.Cover(t,f);
            }catch{}
            try{Words.Restore(t,path);}catch{}
        }
        Emit(t,mix);
    }
    void Download(string url,string path,int max){
        var request=(HttpWebRequest)WebRequest.Create(url);
        request.UserAgent="TapePlayer/1.0";request.Timeout=18000;request.ReadWriteTimeout=15000;
        using(var response=(HttpWebResponse)request.GetResponse()){
            if(response.ContentType.StartsWith("text/html")||response.ContentLength>max)
                throw new Exception("Вместо файла получена страница или файл слишком большой.");
            using(var input=response.GetResponseStream())
            using(var output=File.Create(path)){
                byte[] buffer=new byte[65536];int n;
                while((n=input.Read(buffer,0,buffer.Length))>0){
                    Check();
                    if(output.Length+n>max)throw new Exception("Превышен допустимый размер файла.");
                    output.Write(buffer,0,n);
                }
                if(output.Length==0)throw new Exception("Получен пустой файл.");
            }
        }
    }
    static string Get(Dictionary<string,object> d,params string[] keys){
        foreach(string k in keys)if(d.ContainsKey(k)&&d[k]!=null&&d[k].ToString().Trim()!="")return d[k].ToString();
        return "";
    }
}
