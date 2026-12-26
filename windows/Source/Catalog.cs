using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Net;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web;
using Data=System.Collections.Generic.Dictionary<string,object>;
public partial class Importer {
    static object Field(Data d,string key){object value;return d!=null&&d.TryGetValue(key,out value)?value:null;}
    static Data Obj(Data d,params string[] keys){
        foreach(string key in keys)d=Field(d,key) as Data;
        return d??new Data();
    }
    static IEnumerable<Data> Rows(object items){
        var array=items as System.Collections.IList;
        if(array==null){if(items is Data)yield return (Data)items;yield break;}
        foreach(object x in array)if(x is Data)yield return (Data)x;
    }
    static Data First(object obj){return Rows(obj).FirstOrDefault()??new Data();}
    static string Artists(Data d){
        return Lib.Clean(string.Join(", ",Rows(Field(d,"artists")).Select(a=>Get(a,"name")).Where(a=>a!="")));
    }
    static string CleanTitle(string title){return Lib.Clean(WebUtility.HtmlDecode(title??""));}
    static void Split(Wanted h){
        if(h.Artist!="")return;
        var parts=Regex.Split(h.Title,@"\s+[–—-]\s+");
        if(parts.Length==2){h.Artist=parts[0].Trim();h.Title=parts[1].Trim();}
    }
    string ReadPage(string url){
        Check();
        if(!Lib.Web(url))throw new Exception("Недопустимая ссылка");
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Timeout=13000;req.ReadWriteTimeout=13000;
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        req.UserAgent="TapePlayer/2.1";req.Accept="application/json,text/html,application/xml,*/*";
        using(var resp=(HttpWebResponse)req.GetResponse())
        using(var stream=resp.GetResponseStream())
        using(var body=new MemoryStream()){
            int n;byte[] b=new byte[32768];
            while((n=stream.Read(b,0,b.Length))>0){
                Check();if(body.Length+n>12582912)throw new Exception("Размер страницы превышает 12 МБ.");
                body.Write(b,0,n);
            }
            return Encoding.UTF8.GetString(body.ToArray()).TrimStart('\uFEFF');
        }
    }
    string Expand(string url){
        var host=Domain(url);
        if(host!="spotify.link"&&host!="spoti.fi"&&host!="deezer.page.link"&&host!="link.deezer.com"&&host!="share.yandex.ru"&&host!="on.soundcloud.com")return url;
        try{
            var req=(HttpWebRequest)WebRequest.Create(url);req.Timeout=12000;req.UserAgent="TapePlayer/2.1";
            using(var resp=(HttpWebResponse)req.GetResponse()){
                string final=resp.ResponseUri.AbsoluteUri;
                if(Lib.Web(final))return final;
            }
        }catch{}
        return url;
    }
    public static List<Wanted> Spotify(string html,string url){
        var m=Regex.Match(html,@"<script[^>]*\bid\s*=\s*['""]__NEXT_DATA__['""][^>]*>([\s\S]*?)</script>",RegexOptions.IgnoreCase);
        if(!m.Success)throw new Exception("Spotify не отдал публичную карточку.");
        var d=Obj(Lib.Json().Deserialize<Data>(m.Groups[1].Value),"props","pageProps","state","data","entity");
        var result=new List<Wanted>();
        string album=Get(d,"type")=="track"?"":CleanTitle(Get(d,"name","title"));
        foreach(var item in Get(d,"type")=="track"?new[]{d}.AsEnumerable():Rows(Field(d,"trackList"))){
            string id=Get(item,"uri").Split(':').Last();
            if(Get(item,"uri").StartsWith("spotify:episode:"))continue;
            string page=Regex.IsMatch(id,@"^[A-Za-z0-9]{22}$")?"https://open.spotify.com/track/"+id:url;
            string title=CleanTitle(Get(item,"title","name"));if(title=="")continue;
            string artist=Artists(item);if(artist=="")artist=CleanTitle(Get(item,"subtitle"));
            string cover=Get(First(Field(Obj(item,"visualIdentity"),"image")),"url");
            result.Add(new Wanted{Title=title,Artist=artist,Seconds=Number(item,"duration")/1000,Url=page,Cover=cover,Mix=album});
        }
        return result;
    }
    public static List<Wanted> Deezer(Data root,string url){
        var items=new List<Wanted>();
        bool one=Get(root,"type")=="track";
        object tracks=one?root:Field(Obj(root,"tracks"),"data")??Field(root,"data");
        foreach(var r in Rows(tracks)){
            string title=CleanTitle(Get(r,"title"));
            if(title=="")continue;
            string cover=Get(Obj(r,"album"),"cover_big","cover_medium");
            items.Add(new Wanted{Title=title,Artist=Lib.Clean(Get(Obj(r,"artist"),"name")),
                Url="https://www.deezer.com/track/"+Get(r,"id"),Seconds=Number(r,"duration"),
                Cover=cover==""?Get(root,"cover_big","cover_medium"):cover,Mix=one?"":CleanTitle(Get(root,"title"))});
        }
        return items;
    }
    public static List<Wanted> Yandex(Data root){
        var result=new List<Wanted>();var d=Obj(root,"result");
        var tracks=Rows(Field(root,"result")).Where(a=>Field(a,"artists")!=null).ToList();
        var volumes=Field(d,"volumes") as System.Collections.IList;
        if(volumes!=null)foreach(var disc in volumes)tracks.AddRange(Rows(disc));
        if(Field(d,"tracks")!=null)foreach(var row in Rows(Field(d,"tracks")))tracks.Add(Obj(row,"track"));
        foreach(var t in tracks){
            string id=Get(t,"id");string name=CleanTitle(Get(t,"title"));
            if(id==""||name=="")continue;
            string album=Get(First(Field(t,"albums")),"id");
            string cover=Get(t,"coverUri").Replace("%%","600x600");
            if(cover!=""&&!cover.StartsWith("http"))cover="https://"+cover;
            string version=Get(t,"version");
            result.Add(new Wanted{Title=name+(version==""?"":" "+version),Artist=Artists(t),Cover=cover,
                Mix=CleanTitle(Get(d,"title")),Seconds=Number(t,"durationMs")/1000,
                Url="https://music.yandex.ru/"+(album==""?"":"album/"+album+"/")+"track/"+id});
        }
        return result;
    }
    List<Wanted> Catalog(string url){
        var uri=new Uri(url);var path=uri.AbsolutePath;var host=Domain(url);var list=new List<Wanted>();
        if(Under(host,"spotify.com")){
            var m=Regex.Match(path,@"/(track|album|playlist)/([A-Za-z0-9]+)");
            if(!m.Success)return list;
            string embed="https://open.spotify.com/embed/"+m.Groups[1].Value+"/"+m.Groups[2].Value;
            list=Spotify(ReadPage(embed),url);
            if(list.Count>=50)Notice="Spotify показал "+list.Count+" записей. Длинный список может быть неполным.";
        }else if(Under(host,"deezer.com")){
            var m=Regex.Match(path,@"/(track|album|playlist)/(\d+)");
            if(!m.Success)return list;
            var d=Lib.Json().Deserialize<Data>(ReadPage("https://api.deezer.com/"+m.Groups[1].Value+"/"+m.Groups[2].Value+"?limit=500"));
            list=Deezer(d,url);
            string next=Get(Obj(d,"tracks"),"next");var pages=new HashSet<string>();
            while(AsPlaylist&&Lib.Web(next)&&Domain(next)=="api.deezer.com"&&pages.Add(next)){
                var page=Lib.Json().Deserialize<Data>(ReadPage(next));
                foreach(var item in Deezer(page,url)){item.Mix=CleanTitle(Get(d,"title"));list.Add(item);}
                next=Get(page,"next");
            }
        }else if(host.StartsWith("music.yandex.")){
            var track=Regex.Match(path,@"/track/(\d+)");
            var album=Regex.Match(path,@"/album/(\d+)");
            var collection=Regex.Match(path,@"/users/([a-zA-Z0-9_.%-]+)/playlists/(\d+)");
            string api=track.Success?"tracks/"+track.Groups[1].Value:album.Success?"albums/"+album.Groups[1].Value+"/with-tracks":
                collection.Success?collection.Value.TrimStart('/'):"";
            if(api=="")return list;
            list=Yandex(Lib.Json().Deserialize<Data>(ReadPage("https://api.music.yandex.net/"+api)));
        }else if(host=="music.apple.com"){
            string number=HttpUtility.ParseQueryString(uri.Query)["i"]??Regex.Match(path,@"/(\d+)/?$").Groups[1].Value;
            if(!Regex.IsMatch(number,@"^\d+$"))return list;
            var loc=Regex.Match(path,@"^/([a-z]{2})/");string country=loc.Success?loc.Groups[1].Value:"us";
            var d=Lib.Json().Deserialize<Data>(ReadPage("https://itunes.apple.com/lookup?id="+number+"&entity=song&limit=200&country="+country));
            foreach(var song in Rows(Field(d,"results"))){
                if(Get(song,"wrapperType")!="track"||!Lib.Web(Get(song,"trackViewUrl")))continue;
                list.Add(new Wanted{Title=CleanTitle(Get(song,"trackName")),Artist=Lib.Clean(Get(song,"artistName")),
                    Url=Get(song,"trackViewUrl"),Seconds=Number(song,"trackTimeMillis")/1000,Cover=Get(song,"artworkUrl100").Replace("100x100","600x600"),Mix=CleanTitle(Get(song,"collectionName"))});
            }
        }
        return list;
    }
    static string Attribute(string tag,string name){
        var m=Regex.Match(tag,@"(?:\s|<)"+name+@"\s*=\s*(['""])(.*?)\1",RegexOptions.IgnoreCase|RegexOptions.Singleline);
        return m.Success?WebUtility.HtmlDecode(m.Groups[2].Value):"";
    }
    static string Meta(string html,string name){
        foreach(Match m in Regex.Matches(html,@"<meta\s[^>]*>",RegexOptions.IgnoreCase)){
            if(Attribute(m.Value,"property")==name||Attribute(m.Value,"name")==name)return Attribute(m.Value,"content");
        }
        return "";
    }
    List<Wanted> FromPage(string url,string mix,bool playlist){
        string html=ReadPage(url);
        var result=new List<Wanted>();
        var title=CleanTitle(Meta(html,"og:title"));var artist=Lib.Clean(Meta(html,"music:musician"));
        if(Lib.Web(artist))artist="";
        var pic=Meta(html,"og:image");
        string address=Meta(html,"og:audio:secure_url");if(address=="")address=Meta(html,"og:audio");
        if(address=="")address=Attribute(Regex.Match(html,@"<(?:audio|source)\b[^>]*\bsrc\s*=[^>]*>",RegexOptions.IgnoreCase).Value,"src");
        var hint=new Wanted{Url=url,Title=title,Cover=pic,Artist=artist,Mix=mix??""};Split(hint);
        if(address!=""&&title!=""&&!Regex.IsMatch(address,"preview|sample",RegexOptions.IgnoreCase)){
            var media=new Uri(new Uri(url),address);
            if(Lib.Web(media.AbsoluteUri)&&media.Host==new Uri(url).Host&&IsMedia(media.AbsoluteUri)){
                DirectUrl(media.AbsoluteUri,mix,title,hint);return result;
            }
        }
        if(!playlist&&hint.Title!=""&&(hint.Artist!=""||Meta(html,"og:type")=="music.song")){
            double ms;
            if(double.TryParse(Meta(html,"music:duration"),out ms))hint.Seconds=ms;
            result.Add(hint);
        }
        return result;
    }
}
