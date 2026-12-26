package app.tape.mobile;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.regex.*;
import org.json.*;

final class PlatformImport {
 final Downloads job;
 final SiteEngine engine;
 final JSONArray ids;
 final boolean alternatives;
 String list="";
 int added,known,missing;
 String choice="";
 PlatformImport(Downloads owner,JSONArray set,boolean alt){job=owner;ids=set;alternatives=alt;engine=new SiteEngine(job);}
 static String service(String u)throws Exception{
  String h=new URL(u).getHost().toLowerCase(Locale.ROOT);
  if(h.matches("(.+\\.)?(youtube\\.com|youtu\\.be|youtube-nocookie\\.com)"))return "YouTube";
  if(h.matches("(.+\\.)?(soundcloud\\.com|snd\\.sc)"))return "SoundCloud";
  if(h.matches("(.+\\.)?(spotify\\.com|spotify\\.link|spoti\\.fi)"))return "Spotify";
  return "";
 }
 static String field(JSONObject d,String... keys){
  for(String k:keys)if(!d.isNull(k)&&!d.optString(k).trim().isEmpty())return d.optString(k).trim();
  return "";
 }
 void include(String id)throws Exception{
  for(int i=0;i<ids.length();i++)if(id.equals(ids.getString(i)))return;
  ids.put(id);
 }
 void extract(String url,JSONObject wanted)throws Exception{
  String provider=service(url);
  if(!(provider.equals("YouTube")||provider.equals("SoundCloud")))throw new IOException("Неподдерживаемый источник");
  String path=new URL(url).getPath();
  if(path.matches("/(discover|feed|results|search|stream|charts)?/?"))throw new IOException("Откройте трек или плейлист, а не ленту");
  boolean many=wanted==null&&(url.contains("list=")||path.contains("/sets/")||path.contains("/playlist")||path.startsWith("/s/")||url.contains("on.soundcloud.com"));
  job.report(provider+" · "+(many?"Плейлист":"Аудио"));
  int before=ids.length();
  engine.run(Arrays.asList(many?"--yes-playlist":"--no-playlist","--playlist-end",many?"100":"1",
   "--no-simulate","--max-filesize","512M","--match-filter","!is_live & !has_drm","--no-part",
   "-f","ba[ext=m4a]/ba[ext=mp3]/ba[ext=webm]/ba[ext=ogg]/ba",
   "-o","%(autonumber)05d.%(ext)s","--print",
   "after_move:%(.{filepath,webpage_url,title,track,artist,uploader,channel,genre,thumbnail,playlist_title})j","--",url),d->{
    File f=new File(field(d,"filepath"));if(!f.isAbsolute())f=new File(engine.scratch,f.getPath());
    if(!engine.scratch.getCanonicalFile().equals(f.getCanonicalFile().getParentFile())||!f.isFile())throw new IOException("Нет аудиофайла");
    try{
     String original=field(d,"webpage_url");if(original.isEmpty())original=url;
     String source=wanted==null?original:field(wanted,"url");
     String title=wanted==null?field(d,"track","title"):field(wanted,"title");
     String artist=wanted==null?field(d,"artist","channel","uploader"):field(wanted,"artist");
     String id=job.existing(source);
     if(many&&list.isEmpty())list=field(d,"playlist_title");
     if(id!=null){include(id);known++;return;}
     job.report(provider+" · "+(added+1));
     try(FileInputStream in=new FileInputStream(f)){Store.add(in,f.getName(),source);}
     id=job.existing(source);if(id==null)throw new IOException("Ошибка сохранения");
     String pic=field(d,"thumbnail");boolean cover=false;
     if(pic.matches("https://([a-zA-Z0-9-]+\\.)*(ytimg\\.com|sndcdn\\.com|ggpht\\.com)/.*")){
      try{HttpURLConnection c=Store.connect(pic);try(InputStream in=c.getInputStream()){Store.picture(in,id+".jpg");cover=true;}finally{c.disconnect();}}catch(Exception ignored){}
     }
     synchronized(Store.class){
      JSONObject t=Store.song(id);
      if(!title.isEmpty())t.put("Title",title);
      if(!artist.isEmpty())t.put("Artist",artist);
      if(cover)t.put("Image",id+".jpg");
      if(!field(d,"genre").isEmpty())t.put("Genre",field(d,"genre"));
      t.put("Source",wanted==null?provider:service(source)+" / "+provider);
      if(wanted!=null)t.put("AudioUrl",original);
      Store.save();Store.rev++;
     }
     include(id);added++;
    }finally{f.delete();}
   });
  if(!job.cancelled&&ids.length()==before)throw new IOException("Нет доступного аудио");
 }
 static String norm(String x){return x.toLowerCase(Locale.ROOT).replaceAll("[^\\p{L}\\p{N}]","");}
 static boolean matches(JSONObject w,String title,String artist,double duration){
  String key=norm(field(w,"title")),who=norm(field(w,"artist").split(",")[0]);
  if(key.isEmpty()||who.isEmpty())return false;
  double sec=w.optDouble("seconds",0);
  if(sec>0&&duration>0&&Math.abs(sec-duration)>Math.max(4,sec*.035))return false;
  String t=norm(title.replaceAll("(?i)\\s*[\\[(](official )?(music )?(video|audio|lyrics?)[\\])]",""));
  return (t.equals(key)||t.equals(who+key)||t.equals(key+who))&&norm(artist+title).contains(who);
 }
 static JSONObject entity(String html)throws Exception{
  Matcher m=Pattern.compile("<script[^>]*\\bid\\s*=\\s*['\"]__NEXT_DATA__['\"][^>]*>(.*?)</script>",Pattern.DOTALL).matcher(html);
  if(!m.find())throw new IOException("Spotify не вернул список");
  JSONObject e=new JSONObject(m.group(1));for(String key:new String[]{"props","pageProps","state","data","entity"})e=e.getJSONObject(key);
  return e;
 }
 void resolved(String url)throws Exception{
  synchronized(Store.class){
   JSONArray pending=Store.db.optJSONArray("PendingTracks");
   if(pending==null)return;
   for(int i=pending.length()-1;i>=0;i--)if(url.equals(pending.getJSONObject(i).optString("url"))){pending.remove(i);Store.save();Store.rev++;}
  }
 }
 void spotify(String url)throws Exception{
  job.report("Spotify · Список");
  URL u=new URL(url);
  if(!u.getHost().equalsIgnoreCase("open.spotify.com")){
   HttpURLConnection redirect=Store.connect(url);u=redirect.getURL();redirect.disconnect();
  }
  Matcher m=Pattern.compile("/(track|album|playlist)/([A-Za-z0-9]{22})(?:/|$)").matcher(u.getPath());
  if(!m.find())throw new IOException("Нужна ссылка Spotify на трек, альбом или плейлист");
  String kind=m.group(1);
  HttpURLConnection c=Store.connect("https://open.spotify.com/embed/"+kind+"/"+m.group(2));
  JSONObject e;
  try(InputStream in=c.getInputStream()){e=entity(Store.read(in));}finally{c.disconnect();}
  JSONArray rows=kind.equals("track")?new JSONArray().put(e):e.optJSONArray("trackList");
  if(rows==null||rows.length()==0)throw new IOException("Нет открытых треков Spotify");
  if(!kind.equals("track"))list=field(e,"name","title");
  for(int i=0;i<Math.min(100,rows.length())&&!job.cancelled;i++){
   JSONObject d=rows.getJSONObject(i);
   String uri=field(d,"uri");if(uri.contains(":episode:"))continue;
   String key=uri.substring(uri.lastIndexOf(':')+1);
   if(!key.matches("[A-Za-z0-9]{22}")){if(!kind.equals("track")){missing++;continue;}key=m.group(2);}
   String artist=field(d,"subtitle");JSONArray a=d.optJSONArray("artists");
   if(a!=null&&a.length()>0&&a.optJSONObject(0)!=null)artist=field(a.getJSONObject(0),"name");
   JSONObject w=new JSONObject().put("title",field(d,"title","name")).put("artist",artist).put("seconds",d.optDouble("duration",0)/1000).put("url","https://open.spotify.com/track/"+key);
   if(rows.length()>1)TransferMeter.begin(i+1,Math.min(100,rows.length()));
   job.report("Spotify · "+(i+1)+" / "+rows.length());
   String local=job.existing(field(w,"url"));
   synchronized(Store.class){
    JSONArray tracks=Store.db.getJSONArray("Songs");
    for(int j=0;local==null&&j<tracks.length();j++){
     JSONObject t=tracks.getJSONObject(j);if(matches(w,field(t,"Title"),field(t,"Artist"),t.optDouble("Length",0)))local=t.getString("Id");
    }
   }
   if(local!=null){known++;include(local);resolved(field(w,"url"));continue;}
   if(alternatives&&find(w,kind.equals("track"))){resolved(field(w,"url"));continue;}
   if(job.cancelled)break;
   if(w.has("options"))choice=field(w,"url");else missing++;
   synchronized(Store.class){
    JSONArray pending=Store.db.optJSONArray("PendingTracks");
    if(pending==null){pending=new JSONArray();Store.db.put("PendingTracks",pending);}
    boolean seen=false;for(int j=0;j<pending.length();j++)if(pending.getJSONObject(j).optString("url").equals(w.optString("url"))){if(w.has("options")){pending.put(j,w.put("list",list));Store.save();Store.rev++;}seen=true;}
    if(!seen){pending.put(w.put("list",list));Store.save();Store.rev++;}
   }
  }
 }
 boolean find(JSONObject w,boolean single){
  JSONArray options=new JSONArray();
  if(field(w,"artist").isEmpty()||field(w,"title").isEmpty())return false;
  for(String prefix:new String[]{"ytsearch4:","scsearch4:"}){
   if(job.cancelled)return false;
   try{
    List<String> hits=new ArrayList<>();
    engine.run(Arrays.asList("--flat-playlist","--skip-download","--print","%(.{title,artist,channel,uploader,url,webpage_url,duration})j","--",prefix+field(w,"artist")+" "+field(w,"title")),d->{
      String url=field(d,"webpage_url","url");
      if(single&&url.startsWith("https://")&&!service(url).isEmpty()){
       options.put(new JSONObject().put("url",url).put("title",field(d,"title")).put("artist",field(d,"artist","channel","uploader")).put("duration",d.optDouble("duration",0)).put("source",service(url)));
      }else if(!single&&url.startsWith("https://")&&matches(w,field(d,"title"),field(d,"artist","channel","uploader"),d.optDouble("duration",0)))hits.add(url);
    });
    if(single&&options.length()>0)Store.put(w,"options",options);
    if(!hits.isEmpty()&&!job.cancelled){int before=added;extract(hits.get(0),w);if(added>before)return true;}
   }catch(Exception ignored){}
  }
  return false;
 }
}
