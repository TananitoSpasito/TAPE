package app.tape.mobile;
import android.app.*;
import android.os.*;import java.lang.Process;
import android.content.*;
import android.net.Uri;
import java.util.*;
import java.io.*;
import java.net.*;
import org.json.*;

public class Downloads extends Service {
 static volatile boolean active;
 static volatile String status="",choice="";
 volatile Process process; volatile boolean cancelled;
 volatile HttpURLConnection current;
 Notification notice(String text){
  Intent open=new Intent(this,Home.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP);
  PendingIntent stop=PendingIntent.getService(this,9,new Intent(this,Downloads.class).setAction("stop"),PendingIntent.FLAG_IMMUTABLE);
  return new Notification.Builder(this,"imports").setSmallIcon(R.drawable.play).setContentTitle("TAPE • Загрузка").setContentText(text)
    .setContentIntent(PendingIntent.getActivity(this,7,open,PendingIntent.FLAG_IMMUTABLE)).setOngoing(true)
    .addAction(android.R.drawable.ic_delete,"Отмена",stop).build();
 }
 public IBinder onBind(Intent i){return null;}
 public int onStartCommand(Intent i,int flags,int id){
  if(i==null||"stop".equals(i.getAction())){cancelled=true;Process child=process;if(child!=null)child.destroyForcibly();if(!active)stopSelf();return START_NOT_STICKY;}
  if(active)return START_NOT_STICKY;
  getSystemService(NotificationManager.class).createNotificationChannel(new NotificationChannel("imports","Загрузки",NotificationManager.IMPORTANCE_LOW));
  active=true;cancelled=false;startForeground(21,notice("Подключение…"));
  new Thread(()->run(i.getStringArrayListExtra("urls"),i.getStringExtra("name"),i.getBooleanExtra("alt",false),i.getStringExtra("picked"))).start();
  return START_NOT_STICKY;
 }
 public void onTimeout(int id,int type){cancelled=true;Process child=process;if(child!=null)child.destroyForcibly();stopSelf();}
 String existing(String url)throws Exception{
  synchronized(Store.class){
   JSONArray songs=Store.db.getJSONArray("Songs");
   for(int j=0;j<songs.length();j++){JSONObject t=songs.getJSONObject(j);if(url.equals(t.optString("Url")))return t.getString("Id");}
  }
  return null;
 }
 void report(String msg){status=msg;getSystemService(NotificationManager.class).notify(21,notice(msg));}
 void run(ArrayList<String> urls,String name,boolean alt,String picked){
  urls=new ArrayList<>(new LinkedHashSet<>(urls));TransferMeter.reset(urls.size());
  int n=0,added=0,skipped=0;String reason="";
  JSONArray ids=new JSONArray();PlatformImport sites=new PlatformImport(this,ids,alt);
  try{
   for(String url:new LinkedHashSet<>(urls)){
    if(cancelled)break;
    TransferMeter.begin(++n,urls.size());status="Загрузка "+n+" / "+urls.size();
    getSystemService(NotificationManager.class).notify(21,notice(status));
    try{
     if(picked!=null){
      JSONObject w=new JSONObject(picked);
      sites.extract(url,w);if(sites.added+sites.known>0)sites.resolved(w.getString("url"));continue;
     }
     String known=existing(url);
     if(known!=null){ids.put(known);skipped++;continue;}
     String svc=PlatformImport.service(url);
     if(!svc.isEmpty()){
      try{if(svc.equals("Spotify"))sites.spotify(url);else sites.extract(url,null);}
      catch(Exception ex){String msg=ex.getMessage();reason=msg!=null&&msg.matches("[а-яА-ЯёЁa-zA-Z ,·]{1,90}")?msg:svc+" · Не удалось получить запись";}
      continue;
     }
     current=Store.connect(url);
     String type=current.getContentType();
     if(type!=null&&type.toLowerCase(Locale.ROOT).startsWith("text/"))throw new IOException("Нужна ссылка на аудиофайл");
     if(current.getContentLengthLong()>536870912L)throw new IOException("Лимит 512 МБ");
     String filename=Uri.parse(url).getLastPathSegment();
     final long max=current.getContentLengthLong();
     try(InputStream in=new FilterInputStream(current.getInputStream()){
       long received;
       public int read(byte[] b,int off,int len)throws IOException{if(cancelled)throw new IOException();int read=super.read(b,off,len);if(read>0)TransferMeter.direct(received+=read,max);return read;}
     }){Store.add(in,filename==null?"Audio":filename,url);}
     ids.put(existing(url));added++;
    }catch(Exception e){reason=e instanceof IOException&&e.getMessage()!=null&&e.getMessage().matches("HTTP [0-9]+|Нужна ссылка на аудиофайл|Лимит 512 МБ")?e.getMessage():"Проверьте сеть и формат файла";}
    finally{if(current!=null)current.disconnect();current=null;}
   }
   if(name.isEmpty()&&urls.size()==1)name=sites.list;
   if(!name.isEmpty()&&ids.length()>0)synchronized(Store.class){
    JSONArray lists=Store.db.getJSONArray("Lists");
    String base=name;int suffix=1;
    for(int index=0;index<lists.length();index++){
     if(name.equals(lists.getJSONObject(index).optString("Name"))){name=base+" ("+(++suffix)+")";index=-1;}
    }
    lists.put(new JSONObject().put("Name",name).put("Ids",ids));Store.save();Store.rev++;
   }
  }catch(Exception e){reason="Не удалось создать плейлист";}
  finally{
   added+=sites.added;skipped+=sites.known;
   synchronized(Store.class){Store.rev++;Store.message=!sites.choice.isEmpty()?"Выбери запись для скачивания":(sites.missing>0?"Не найдено: "+sites.missing+" · ":"")+(cancelled?"Отменено. ":"")+"Добавлено: "+added+(skipped>0?" · Уже есть: "+skipped:"")+(reason.isEmpty()||cancelled?"":" · "+reason);}
   status="";stopForeground(true);stopSelf();active=false;if(!cancelled)choice=sites.choice;
  }
 }
}


