using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Net;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;

public class Cue {
    public double At;
    public string Text;
}
public class Words {
    public string Body="",Source="";
    public double Offset;
    public bool Plain;
    public const int Limit=250000;
    public static readonly Regex TimeTag=new Regex(@"\[(\d{1,4}):([0-5]?\d)(?:[.:,](\d{1,3}))?\]",RegexOptions.Compiled);
    static readonly Regex Header=new Regex(@"^\s*\[(ar|ti|al|by|re|ve|length|offset|au|la|id):[^\]]*\]\s*$",RegexOptions.IgnoreCase);
    public static string Key(Song t){
        string id=t.Id;
        if(!t.FileName.StartsWith("Demo/")&&!string.IsNullOrWhiteSpace(t.Url)){
            id=t.Url;
            if(Lib.Web(id)){
                var url=new Uri(id);
                var platform=Importer.Platform(id);
                string canonical=platform==""?"":Importer.PlayableLink(id);
                if(canonical!="")id=canonical;
                else if(url.Host=="music.yandex.ru"&&url.AbsolutePath.Contains("/track/"))id="yandex/"+url.AbsolutePath.Split('/').Last();
            }else id=id.ToUpperInvariant();
        }
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-","");
    }
    static string FileFor(Song t){return Path.Combine(Lib.Root,"Lyrics",Key(t)+".json");}
    public static Words Load(Song t){return Lib.Read<Words>(FileFor(t));}
    public static Words Previous(Song t){
        string path=FileFor(t)+".bak";
        return File.Exists(path)?Lib.Read<Words>(path):null;
    }
    public void Store(Song t){
        if(Body.Length>Limit)throw new Exception("Текст длиннее 250 000 символов.");
        Directory.CreateDirectory(Path.Combine(Lib.Root,"Lyrics"));
        Lib.Save(FileFor(t),this);
    }
    public static string Clock(double pos){
        long n=(long)Math.Round(Math.Max(0,pos)*100);
        return "["+(n/6000).ToString("00")+":"+((n/100)%60).ToString("00")+"."+(n%100).ToString("00")+"]";
    }
    public static string Normalize(string text){return (text??"").TrimStart('\uFEFF').Replace("\r\n","\n").Replace("\r","\n");}
    public List<Cue> Parse(){
        var result=new List<Cue>();double offset=0;
        var header=Regex.Match(Body,@"\[offset:\s*([+-]?\d{1,8})\s*\]",RegexOptions.IgnoreCase);
        if(header.Success)offset=double.Parse(header.Groups[1].Value,CultureInfo.InvariantCulture)/1000;
        foreach(var line in Normalize(Body).Split('\n')){
            var stamps=TimeTag.Matches(line);
            if(stamps.Count==0){
                if(result.Count>0&&!Header.IsMatch(line)&&!string.IsNullOrWhiteSpace(line))result[result.Count-1].Text+="\n"+line;
                continue;
            }
            string text=TimeTag.Replace(line,"").Trim();
            foreach(Match m in stamps){
                double seconds=int.Parse(m.Groups[1].Value)*60+int.Parse(m.Groups[2].Value);
                if(m.Groups[3].Success)seconds+=int.Parse(m.Groups[3].Value.PadRight(3,'0'))/1000.0;
                result.Add(new Cue{Text=text,At=Math.Max(0,seconds-offset)});
            }
        }
        return result.OrderBy(x=>x.At).GroupBy(x=>x.At).Select(g=>new Cue{At=g.Key,Text=string.Join("\n",g.Select(x=>x.Text).Where(x=>x!=""))}).ToList();
    }
    public string StaticText(){
        return string.Join("\n",Normalize(Body).Split('\n').Where(s=>!Header.IsMatch(s)).Select(s=>TimeTag.Replace(s,"").TrimEnd())).Trim();
    }
    public static int Active(List<Cue> lines,double time){
        int start=0,end=lines.Count;
        while(start<end){int mid=(start+end)/2;if(lines[mid].At<=time)start=mid+1;else end=mid;}
        return start-1;
    }
    public static void Export(Song t,string stem){
        var words=Load(t);if(string.IsNullOrWhiteSpace(words.Body))return;
        bool timed=TimeTag.IsMatch(words.Body);
        string body=words.Body;
        if(timed&&words.Offset!=0){
            body=string.Join("\r\n",words.Parse().Select(x=>Clock(x.At+words.Offset)+x.Text.Replace("\n"," / ")));
        }
        File.WriteAllText(stem+(timed?".lrc":".txt"),body,new UTF8Encoding(false));
    }
    public static void Restore(Song t,string file){
        if(!string.IsNullOrWhiteSpace(Load(t).Body))return;
        foreach(var ext in new[]{".lrc",".txt"}){
            var path=Path.ChangeExtension(file,ext);var info=new FileInfo(path);
            if(!info.Exists||info.Length>Limit*4||info.Length==0)continue;
            string text=Normalize(File.ReadAllText(path));
            if(text.Length>Limit||string.IsNullOrWhiteSpace(text))continue;
            new Words{Body=text,Source="Импорт"}.Store(t);break;
        }
    }
    static string Norm(string s){return Regex.Replace((s??"").ToLowerInvariant().Replace('ё','е'),@"[^\p{L}\p{N}]+"," ").Trim();}
    public class Hit {
        public string trackName{get;set;}
        public string artistName{get;set;}
        public string plainLyrics{get;set;}
        public string syncedLyrics{get;set;}
        public double? duration{get;set;}
        public bool instrumental{get;set;}
        public bool Timed(){return !string.IsNullOrWhiteSpace(syncedLyrics)&&TimeTag.IsMatch(syncedLyrics);}
        public string Content(){return Normalize(Timed()?syncedLyrics:plainLyrics).Trim();}
    }
    public static List<Hit> Search(string artist,string title,double duration){
        title=Regex.Replace(title,@"\s*[\[\(](?:official\s+)?(?:music\s+)?(?:audio|video|lyrics?|visualizer|клип|текст песни)[^\]\)]*[\]\)]","",RegexOptions.IgnoreCase).Trim();
        artist=Regex.Replace(artist,@"\s*-\s*Topic$","",RegexOptions.IgnoreCase).Trim();
        if(artist.Length==0){
            var parts=Regex.Split(title,@"\s+[—–-]\s+");
            if(parts.Length==2){artist=parts[0];title=parts[1];}
        }
        if(artist!=""&&title.StartsWith(artist+" - ",StringComparison.OrdinalIgnoreCase))title=title.Substring(artist.Length+3);
        if(title.Length==0)return new List<Hit>();
        string query="track_name="+Uri.EscapeDataString(title);
        if(artist!="")query+="&artist_name="+Uri.EscapeDataString(artist);
        var req=(HttpWebRequest)WebRequest.Create("https://lrclib.net/api/search?"+query);
        req.UserAgent="TAPE-Windows/3.2 (desktop music player)";req.Timeout=11000;req.ReadWriteTimeout=11000;
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        using(var resp=req.GetResponse())using(var stream=resp.GetResponseStream())
        using(var reader=new StreamReader(stream,Encoding.UTF8)){
            var data=new StringBuilder();int n;var buf=new char[8192];
            while((n=reader.Read(buf,0,buf.Length))>0){
                if(data.Length+n>4000000)throw new Exception("Слишком большой ответ сервиса");
                data.Append(buf,0,n);
            }
            var candidates=Lib.Json().Deserialize<Hit[]>(data.ToString())??new Hit[0];
            return candidates.Where(h=>!h.instrumental&&h.Content().Length>0&&h.Content().Length<=Limit)
                .OrderByDescending(h=>Norm(h.trackName)==Norm(title))
                .ThenByDescending(h=>Norm(h.artistName)==Norm(artist))
                .ThenByDescending(h=>duration<=0||Math.Abs((h.duration??0)-duration)<4)
                .ThenByDescending(h=>h.Timed()).ThenBy(h=>Math.Abs((h.duration??0)-duration)).Take(12).ToList();
        }
    }
    public static bool Exact(Hit hit,Song t){
        return Norm(hit.artistName)!=""&&Norm(hit.artistName)==Norm(t.Artist)&&Norm(hit.trackName)==Norm(t.Title)&&
            (t.Length<=0||Math.Abs((hit.duration??0)-t.Length)<=4);
    }
}
