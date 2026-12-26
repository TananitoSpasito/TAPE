using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Globalization;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows;

public class Song {
    public bool CustomImage;
    public string AudioUrl="";
    public string Id=Guid.NewGuid().ToString("N"), Title="", Artist="", Genre="", Source="", Url="", FileName="", Image="";
    public double Length;
    [ScriptIgnore] public string Time {get{return Length>0 ? Lib.Time(Length) : "--:--";}}
    [ScriptIgnore] public string Audio {get{return FileName.StartsWith("Demo/") ? Path.Combine(Lib.Base,FileName) : Path.Combine(Lib.Music,FileName);}}
}
public class Mix {
    public string Name;
    public List<string> Ids=new List<string>();
}
public class CollectionData {
    public List<Song> Songs=new List<Song>();
    public List<Mix> Lists=new List<Mix>();
    public double Volume=0.55;
    public string Last="";
    public bool Ascii;
    public Rack Fx=new Rack();
    public Rack[] Kits=new Rack[5];
    public List<Wanted> Pending=new List<Wanted>();
    public bool HasWallpaper;
    public bool Alternatives=true,AutoLyrics=true;
    public bool AutoPaste=true, PlaylistMode, FilterOn;
    public int StyleMode=1;
    public List<string> Marked=new List<string>();
    public string Accent="#FF713C", Background="#0B0B0C", Text="#F5F2EB";
}
public class Stat {
    public string Id,Title,Artist,Genre,Source;
    public int Plays;
    public double Seconds;
}
public class Lib {
    public static string Base=AppDomain.CurrentDomain.BaseDirectory;
    public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TapePlayer");
    public static string Music {get{return Path.Combine(Root,"Audio");}}
    public static string Covers {get{return Path.Combine(Root,"Covers");}}
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64000000};}
    public static void Save(string path,object data){
        var tmp=path+".tmp";
        File.WriteAllText(tmp,Json().Serialize(data),new UTF8Encoding(false));
        if(File.Exists(path)) File.Replace(tmp,path,path+".bak"); else File.Move(tmp,path);
    }
    public static T Read<T>(string path) where T:new(){
        if(!File.Exists(path))return new T();
        try{return Json().Deserialize<T>(File.ReadAllText(path));}
        catch {return Json().Deserialize<T>(File.ReadAllText(path+".bak"));}
    }
    public static string Time(double seconds){
        var t=TimeSpan.FromSeconds(Math.Max(0,seconds));
        return (t.TotalHours>=1?((int)t.TotalHours)+":"+t.Minutes.ToString("00"):t.Minutes.ToString("00"))+":"+t.Seconds.ToString("00");
    }
    public static string Site(string url){
        var h=new Uri(url).IdnHost.ToLowerInvariant();
        if(h.StartsWith("www."))h=h.Substring(4);
        foreach(string s in new[]{"YouTube","SoundCloud","Bandcamp","Vimeo","Mixcloud","Audiomack","Jamendo","VK","TikTok","Bilibili","HearThis.at"}){
            var dom=s.Contains(".")?s.ToLowerInvariant():s.ToLowerInvariant()+".com";
            if(h==dom||h.EndsWith("."+dom))return s;
        }
        return h=="youtu.be"?"YouTube":h;
    }
    public static string Clean(string s){
        if(s==null)return "";
        return new string(s.Where(c=>!char.IsControl(c)).Take(250).ToArray()).Trim();
    }
    public static bool Web(string s){
        Uri u;
        return Uri.TryCreate(s,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http")&&u.UserInfo==""&&!s.Any(c=>c=='"'||c=='\\'||char.IsControl(c));
    }
    public static BitmapSource Bitmap(Stream stream,int width){
        var img=new BitmapImage();
        img.BeginInit(); img.CacheOption=BitmapCacheOption.OnLoad; img.DecodePixelWidth=width;
        img.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
        img.StreamSource=stream;img.EndInit();img.Freeze();
        return img;
    }
    public static void Cover(Song t,Stream stream){
        var img=Bitmap(stream,700);
        var enc=new JpegBitmapEncoder{QualityLevel=90};
        enc.Frames.Add(BitmapFrame.Create(img));
        using(var f=File.Create(Path.Combine(Covers,t.Id+".jpg")))enc.Save(f);
        t.Image=t.Id+".jpg";
    }
    public static void Tags(Song t){
        try{
            using(var f=TagLib.File.Create(t.Audio)){
                var tag=f.Tag;
                if(!String.IsNullOrWhiteSpace(tag.Title)) t.Title=Clean(tag.Title);
                t.Artist=Clean(tag.FirstPerformer);
                t.Genre=Clean(tag.FirstGenre);
                t.Length=f.Properties.Duration.TotalSeconds;
                var pic=tag.Pictures.FirstOrDefault();
                if(pic!=null && pic.Data.Count<=12582912)using(var mem=new MemoryStream(pic.Data.Data))Cover(t,mem);
            }
        }catch(Exception){}
    }
    public static void Export(string file,List<Song> songs,bool bundle){
        var dir=Path.GetDirectoryName(file);
        var lines=new List<string>{"#EXTM3U"};
        var csv=new List<string>{"Название;Исполнитель;Жанр;Платформа;Источник;Секунды;Файл;Обложка;Источник аудио"};
        var folder="Tape-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,4);
        if(bundle)Directory.CreateDirectory(Path.Combine(dir,folder));
        int i=0;
        foreach(var t in songs){
            string audio=t.Audio, cover=t.Image==""?"":Path.Combine(Covers,t.Image);
            if(bundle){
                string name=new string((t.Artist+" - "+t.Title).Trim(' ','-').Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c).Take(85).ToArray());
                var stem=folder+"/"+(++i).ToString("000")+" "+name;
                audio=stem+Path.GetExtension(t.Audio);
                File.Copy(t.Audio,Path.Combine(dir,audio));
                Words.Export(t,Path.Combine(dir,stem));
                if(File.Exists(cover)){File.Copy(cover,Path.Combine(dir,stem+".jpg"));cover=stem+".jpg";}
                else cover="";
            }
            lines.Add("#EXTINF:"+(int)t.Length+","+ (t.Artist==""?"":t.Artist+" - ")+t.Title);
            lines.Add("#EXTGENRE:"+t.Genre);
            lines.Add("#TAPE:"+Json().Serialize(new[]{t.Title,t.Artist,t.Genre,t.Source,t.Url,cover,t.AudioUrl}));
            lines.Add(audio);
            csv.Add(string.Join(";",new[]{t.Title,t.Artist,t.Genre,t.Source,t.Url,((int)t.Length).ToString(),audio,cover,t.AudioUrl}.Select(x=>"\""+("=+-@".Contains(x.FirstOrDefault())?"'":"")+x.Replace("\"","\"\"")+"\"")));
        }
        File.WriteAllLines(file,lines,Encoding.UTF8);
        if(bundle)File.WriteAllLines(Path.Combine(dir,folder,"sources.csv"),csv,Encoding.UTF8);
    }
}
public class ShuffleBag {
    readonly RandomNumberGenerator rng=RandomNumberGenerator.Create();
    List<string> pool=new List<string>();
    HashSet<string> original=new HashSet<string>();
    public void Clear(){pool.Clear();original.Clear();}
    int Pick(int n){
        uint cap=uint.MaxValue-uint.MaxValue%(uint)n, val;
        var bytes=new byte[4];
        do{rng.GetBytes(bytes);val=BitConverter.ToUInt32(bytes,0);}while(val>=cap);
        return (int)(val%(uint)n);
    }
    public string Next(List<string> ids,string now){
        bool reset=!original.SetEquals(ids);
        if(reset||pool.Count==0){
            original=new HashSet<string>(ids);
            pool=ids.Distinct().ToList();
            if(reset&&pool.Count>1)pool.Remove(now);
            for(int i=pool.Count-1;i>0;i--){int j=Pick(i+1);var a=pool[i];pool[i]=pool[j];pool[j]=a;}
            if(pool.Count>1&&pool[0]==now){int j=1+Pick(pool.Count-1);pool[0]=pool[j];pool[j]=now;}
        }
        string next=pool[0];pool.RemoveAt(0);return next;
    }
}
