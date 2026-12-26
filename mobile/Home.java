package app.tape.mobile;
import android.app.*;
import android.os.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.net.Uri;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import android.media.AudioManager;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

public class Home extends Activity {
 WebView web;
 boolean bound;volatile boolean busy;
 ExecutorService jobs=Executors.newSingleThreadExecutor();
 final ServiceConnection connection=new ServiceConnection(){
  public void onServiceConnected(ComponentName c,IBinder b){}
  public void onServiceDisconnected(ComponentName c){}
 };
 public void onCreate(Bundle state){
  super.onCreate(state);Store.init(this);job(FragmentedAudio::migrate);setVolumeControlStream(AudioManager.STREAM_MUSIC);
  bound=bindService(new Intent(this,Player.class),connection,BIND_AUTO_CREATE);
  getWindow().setStatusBarColor(Color.BLACK);getWindow().setNavigationBarColor(Color.BLACK);
  FrameLayout frame=new FrameLayout(this);frame.setBackgroundColor(Color.BLACK);frame.setFitsSystemWindows(true);
  web=new WebView(this);web.setBackgroundColor(Color.BLACK);
  frame.addView(web,new FrameLayout.LayoutParams(-1,-1));setContentView(frame);
  WebSettings s=web.getSettings();s.setJavaScriptEnabled(true);s.setAllowContentAccess(false);s.setAllowFileAccess(false);s.setDomStorageEnabled(true);
  web.addJavascriptInterface(new Bridge(),"Tape");
  web.setWebViewClient(new WebViewClient(){
   public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){return true;}
   public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){
    Uri uri=r.getUrl();String n=uri.getLastPathSegment();
    try{
     if("tape.local".equals(uri.getHost())){
      if("plain.svg".equals(n))return new WebResourceResponse("image/svg+xml","utf-8",getAssets().open(n));if("index.html".equals(n)||"app.js".equals(n)||"app.css".equals(n))return new WebResourceResponse(n.endsWith("js")?"text/javascript":n.endsWith("css")?"text/css":"text/html","utf-8",getAssets().open(n));
      if(n!=null&&n.endsWith(".jpg")&&Store.valid(n))return new WebResourceResponse("image/jpeg",null,new FileInputStream(Store.file(n)));
     }
    }catch(Exception ignored){}
    return new WebResourceResponse("text/plain","utf-8",new ByteArrayInputStream(new byte[0]));
   }
  });
  web.loadUrl("https://tape.local/index.html");if(state==null)receive(getIntent());
 }
 volatile String shared="";
 protected void onNewIntent(Intent i){super.onNewIntent(i);receive(i);}
 void receive(Intent i){
  if(!Intent.ACTION_SEND.equals(i.getAction())&&!Intent.ACTION_SEND_MULTIPLE.equals(i.getAction()))return;
  if("text/plain".equals(i.getType())){String t=i.getStringExtra(Intent.EXTRA_TEXT);if(t!=null)shared=t.substring(0,Math.min(t.length(),50000));return;}
  if(i.getType()==null||!i.getType().startsWith("audio/"))return;
  ClipData clips=i.getClipData();if(clips==null||clips.getItemCount()>200)return;
  ArrayList<Uri> uris=new ArrayList<>();
  for(int j=0;j<clips.getItemCount();j++){Uri u=clips.getItemAt(j).getUri();if(u!=null&&"content".equals(u.getScheme()))uris.add(u);}
  if(!uris.isEmpty())new AlertDialog.Builder(this).setTitle("Добавить аудио в TAPE?").setMessage("Файлов: "+uris.size()).setNegativeButton("Отмена",null).setPositiveButton("Добавить",(d,k)->job(()->{
   int count=0;for(Uri u:uris)try(InputStream in=getContentResolver().openInputStream(u)){Store.add(in,Store.name(this,u),"");count++;}catch(Exception ignored){}toast("Добавлено: "+count);
  })).show();
 }
 public void onBackPressed(){web.evaluateJavascript("window.goBack?goBack():false",x->{if(!"true".equals(x))moveTaskToBack(true);});}
 public void onDestroy(){if(bound)unbindService(connection);web.destroy();jobs.shutdown();super.onDestroy();}
 void toast(String text){runOnUiThread(()->Toast.makeText(this,text,Toast.LENGTH_LONG).show());}
 interface Work{void run() throws Exception;}
 void job(Work work){
  if(busy||Downloads.active){toast("Дождитесь завершения импорта");return;}
  busy=true;jobs.execute(()->{try{work.run();}catch(Exception e){toast("Ошибка: "+e.getMessage());}finally{busy=false;}});
 }
 void pick(int type){
  Intent i=new Intent(type==4?Intent.ACTION_CREATE_DOCUMENT:Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE);
  i.setType(type==2?"audio/*":type==3?"image/*":type==4?"application/zip":"*/*");
  if(type==2)i.putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true);
  if(type==4)i.putExtra(Intent.EXTRA_TITLE,"TAPE-Android.zip");
  startActivityForResult(i,type);
 }
 public void onActivityResult(int code,int result,Intent data){
  super.onActivityResult(code,result,data);if(result!=RESULT_OK||data==null)return;
  ContentResolver cr=getContentResolver();Uri u=data.getData();
  if(code==1){
   new AlertDialog.Builder(this).setTitle("Перенести медиатеку?").setMessage("Архив заменит музыку, списки, настройки и историю TAPE на телефоне. Для сохранения текущей версии сначала сделайте резервную копию.").setNegativeButton("Отмена",null).setPositiveButton("Перенести",(d,k)->{
    if(busy)return;if(Player.live!=null)Player.live.command("stop","");
    job(()->{try(InputStream in=cr.openInputStream(u)){Store.restore(in);}});
   }).show();
  }else if(code==4)job(()->{try(OutputStream out=cr.openOutputStream(u)){Store.backup(out);}toast("Копия сохранена");});
  else if(code==3)job(()->{
   try(InputStream in=cr.openInputStream(u)){Store.picture(in,"wallpaper.jpg");}
   synchronized(Store.class){Store.put(Store.db,"HasWallpaper",true);Store.save();Store.rev++;}
  });
  else if(code==2)job(()->{
   int ok=0;ClipData list=data.getClipData();int total=list==null?1:list.getItemCount();
   for(int n=0;n<total;n++){Uri src=list==null?u:list.getItemAt(n).getUri();
    try(InputStream in=cr.openInputStream(src)){Store.add(in,Store.name(this,src),"");ok++;}catch(Exception ignored){}
   }
   toast("Добавлено: "+ok+" из "+total);
  });
 }
 public final class Bridge {
  @JavascriptInterface public String load(){synchronized(Store.class){return Store.db.toString();}}
  @JavascriptInterface public String status(){
   JSONObject st=new JSONObject();
   synchronized(Store.class){Store.put(st,"rev",Store.rev);Store.put(st,"busy",busy||Downloads.active);Store.put(st,"progress",Downloads.status);if(!Downloads.active&&!Downloads.choice.isEmpty()){Store.put(st,"choice",Downloads.choice);Downloads.choice="";}Store.put(st,"shared",shared);shared="";Store.put(st,"msg",Store.message);Store.message="";}
   if(Downloads.active)Store.put(st,"meter",TransferMeter.snapshot());
   else if(FragmentedAudio.checking>0){Store.put(st,"repair",FragmentedAudio.checking);Store.put(st,"count",FragmentedAudio.total);}
   Player p=Player.live;
   if(p!=null){Engine e=p.engine;Store.put(st,"id",p.id);Store.put(st,"playing",p.playing);Store.put(st,"shuffle",p.shuffle);Store.put(st,"repeat",p.repeat);
    Store.put(st,"pos",e==null?0:e.position);Store.put(st,"duration",e==null?0:e.duration);Store.put(st,"ready",e!=null);
    if(!p.error.isEmpty()){Store.put(st,"msg",p.error);p.error="";}
   }
   return st.toString();
  }
  @JavascriptInterface public void save(String json){
   try{Store.config(json);runOnUiThread(()->{if(Player.live!=null)Player.live.apply();});}catch(Exception e){toast("Ошибка записи");}
  }
  @JavascriptInterface public void cmd(String type,String payload){runOnUiThread(()->{
   if(type.equals("min")){moveTaskToBack(true);return;}
   if(type.equals("open")){if(payload.startsWith("https://"))try{startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse(payload)));}catch(Exception ex){toast("Нет браузера");}return;}
   if(type.equals("pick")){if(!busy)pick(Integer.parseInt(payload));return;}
   if(type.equals("notify")){if(Build.VERSION.SDK_INT>=33&&checkSelfPermission("android.permission.POST_NOTIFICATIONS")!=PackageManager.PERMISSION_GRANTED)requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"},66);return;}
   if(Player.live!=null)Player.live.command(type,payload);
  });}
  @JavascriptInterface public void download(String json,String name,boolean alt){
   runOnUiThread(()->{try{
    if(busy||Downloads.active){toast("Уже идёт импорт");return;}
    JSONArray a=new JSONArray(json);ArrayList<String> urls=new ArrayList<>();
    if(a.length()<1||a.length()>100)throw new Exception();
    for(int j=0;j<a.length();j++){String link=a.getString(j);URL u=new URL(link);if(!link.startsWith("https://")||u.getHost().isEmpty()||u.getUserInfo()!=null||link.length()>4096)throw new Exception();urls.add(link);}
    startForegroundService(new Intent(Home.this,Downloads.class).putStringArrayListExtra("urls",urls).putExtra("name",name).putExtra("alt",alt));
   }catch(Exception e){toast("Проверьте ссылки HTTPS");}});
  }
  @JavascriptInterface public void choose(String spotify,int index){
   runOnUiThread(()->{if(busy||Downloads.active){toast("Дождитесь завершения загрузки");return;}
    try{synchronized(Store.class){
     JSONArray pending=Store.db.getJSONArray("PendingTracks");
     for(int j=0;j<pending.length();j++){JSONObject track=pending.getJSONObject(j);
      if(!spotify.equals(track.getString("url")))continue;
      String url=track.getJSONArray("options").getJSONObject(index).getString("url");
      if(!url.startsWith("https://")||!spotify.startsWith("https://open.spotify.com/track/"))throw new IOException();
      startForegroundService(new Intent(Home.this,Downloads.class).putStringArrayListExtra("urls",new ArrayList<>(Collections.singletonList(url))).putExtra("name","").putExtra("picked",track.toString()));return;
     }
    }}catch(Exception e){toast("Запросите список повторно");}
   });
  }
  @JavascriptInterface public void cancelDownload(){runOnUiThread(()->{if(Downloads.active)startService(new Intent(Home.this,Downloads.class).setAction("stop"));});}
  @JavascriptInterface public void findWords(String id){
   JSONObject t=Store.song(id);if(t==null)return;
   job(()->{
    String u="https://lrclib.net/api/search?track_name="+Uri.encode(t.optString("Title"))+"&artist_name="+Uri.encode(t.optString("Artist"));
    HttpURLConnection c=Store.connect(u);JSONArray hits;
    try(InputStream in=c.getInputStream()){hits=new JSONArray(Store.read(in));}finally{c.disconnect();}
    String best="";double score=Double.MAX_VALUE;
    for(int i=0;i<hits.length();i++){
     JSONObject h=hits.getJSONObject(i);String txt=h.optString("syncedLyrics","");boolean timed=!txt.isEmpty()&&!txt.equals("null");
     if(!timed)txt=h.optString("plainLyrics","");
     if(txt.isEmpty()||txt.equals("null"))continue;
     double d=Math.abs(h.optDouble("duration",0)-t.optDouble("Length",0))+(timed?0:3);
     if(d<score){best=txt;score=d;}
    }
    if(best.isEmpty()){toast("Текст не найден");return;}
    String js="offer("+JSONObject.quote(id)+","+JSONObject.quote(best)+")";
    runOnUiThread(()->{if(!isDestroyed())web.evaluateJavascript(js,null);});
   });
  }
 }
}


