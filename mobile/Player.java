package app.tape.mobile;
import android.app.*;
import android.graphics.*;
import android.os.*;
import android.content.*;
import android.media.*;
import android.media.session.*;
import java.util.*;
import java.security.SecureRandom;
import java.text.SimpleDateFormat;
import org.json.*;

public class Player extends Service {
 static volatile Player live;
 volatile Engine engine;
 Bitmap art;
 String artKey="";
 MediaSession session;
 Handler main=new Handler(Looper.getMainLooper());
 AudioManager audio;AudioFocusRequest focus;
 PowerManager.WakeLock lock;
 volatile String id="",error="";volatile boolean playing,shuffle,repeat,resume;
 ArrayList<String> order=new ArrayList<>(),bag=new ArrayList<>(),prev=new ArrayList<>();
 SecureRandom random=new SecureRandom();
 long mark,played,lastSaved;boolean counted;
 public IBinder onBind(Intent i){return new Binder();}
 public int onStartCommand(Intent i,int flags,int startId){if(i!=null&&i.getAction()!=null)command(i.getAction(),"");return START_NOT_STICKY;}
 void account(){
  long now=SystemClock.elapsedRealtime();if(!playing||engine==null){mark=now;return;}
  long delta=Math.min(3000,now-mark);mark=now;
  if(engine.position<=0||delta<=0)return;
  played+=delta;
  synchronized(Store.class){
   JSONObject t=Store.song(id);if(t==null)return;
   JSONObject v=Store.obj(Store.obj(Store.obj(Store.db,"History"),new SimpleDateFormat("yyyy-MM-dd",Locale.US).format(new Date())),id);
   Store.put(v,"Title",t.optString("Title"));Store.put(v,"Artist",t.optString("Artist"));Store.put(v,"Genre",t.optString("Genre"));Store.put(v,"Source",t.optString("Source"));
   Store.put(v,"Seconds",v.optDouble("Seconds",0)+delta/1000.);
   if(!counted&&played>=Math.min(5000,engine.duration>0?engine.duration/2:5000)){counted=true;Store.put(v,"Plays",v.optInt("Plays")+1);}
   if(now-lastSaved>=15000){lastSaved=now;Store.save();}
  }
 }
 Runnable tick=new Runnable(){public void run(){account();if(playing){state();main.postDelayed(this,1000);}}};
 BroadcastReceiver unplug=new BroadcastReceiver(){public void onReceive(Context c,Intent i){pause();}};
 public void onCreate(){
  super.onCreate();Store.init(this);live=this;
  lock=getSystemService(PowerManager.class).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK,"TAPE:audio");
  getSystemService(NotificationManager.class).createNotificationChannel(new NotificationChannel("play","Музыка",NotificationManager.IMPORTANCE_LOW));
  session=new MediaSession(this,"TAPE");
  session.setCallback(new MediaSession.Callback(){
   public void onPlay(){if(!playing)toggle();}
   public void onPause(){pause();}
   public void onStop(){halt();}
   public void onSkipToNext(){next(false);}
   public void onSkipToPrevious(){back();}
   public void onSeekTo(long pos){if(engine!=null)engine.seek=pos;}
  });
  audio=getSystemService(AudioManager.class);
  focus=new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN).setAudioAttributes(Engine.ATTR).setOnAudioFocusChangeListener(n->{
    if(n<0&&playing){pause();resume=n!=AudioManager.AUDIOFOCUS_LOSS;}
    else if(n==AudioManager.AUDIOFOCUS_GAIN&&resume){resume=false;if(!playing)toggle();}
  }).build();
  IntentFilter f=new IntentFilter(AudioManager.ACTION_AUDIO_BECOMING_NOISY);
  if(Build.VERSION.SDK_INT>=33)registerReceiver(unplug,f,Context.RECEIVER_NOT_EXPORTED);else registerReceiver(unplug,f);
 }
 PendingIntent act(String name){return PendingIntent.getService(this,0,new Intent(this,Player.class).setAction(name),PendingIntent.FLAG_IMMUTABLE);}
 void state(){
  session.setPlaybackState(new PlaybackState.Builder().setActions(PlaybackState.ACTION_PLAY_PAUSE|PlaybackState.ACTION_PLAY|PlaybackState.ACTION_PAUSE|PlaybackState.ACTION_SKIP_TO_NEXT|PlaybackState.ACTION_SKIP_TO_PREVIOUS|PlaybackState.ACTION_SEEK_TO|PlaybackState.ACTION_STOP).setState(playing?3:2,engine==null?0:engine.position,playing&&engine!=null?engine.actualSpeed:0).build());
 }
 void notifySong(){
  JSONObject t=Store.song(id);if(t==null)return;
  String image=t.optString("Image");
  if(!artKey.equals(image)){
   artKey=image;art=null;
   if(Store.valid(image)){
    String path=Store.file(image).getPath();
    BitmapFactory.Options opt=new BitmapFactory.Options();opt.inJustDecodeBounds=true;BitmapFactory.decodeFile(path,opt);
    opt.inSampleSize=1;while(Math.max(opt.outHeight,opt.outWidth)/opt.inSampleSize>512)opt.inSampleSize*=2;
    opt.inJustDecodeBounds=false;art=BitmapFactory.decodeFile(path,opt);
   }
  }
  session.setMetadata(new MediaMetadata.Builder().putBitmap(MediaMetadata.METADATA_KEY_ALBUM_ART,art).putString(MediaMetadata.METADATA_KEY_TITLE,t.optString("Title")).putString(MediaMetadata.METADATA_KEY_ARTIST,t.optString("Artist")).putLong(MediaMetadata.METADATA_KEY_DURATION,(long)(t.optDouble("Length",0)*1000)).build());
  session.setActive(true);state();
  Notification n=new Notification.Builder(this,"play").setSmallIcon(R.drawable.play).setContentTitle(t.optString("Title")).setContentText(t.optString("Artist")).setShowWhen(false)
   .setLargeIcon(art).setContentIntent(PendingIntent.getActivity(this,1,new Intent(this,Home.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),PendingIntent.FLAG_IMMUTABLE))
   .addAction(android.R.drawable.ic_media_previous,"Назад",act("back")).addAction(playing?android.R.drawable.ic_media_pause:android.R.drawable.ic_media_play,playing?"Пауза":"Играть",act("toggle")).addAction(android.R.drawable.ic_media_next,"Далее",act("next"))
   .setStyle(new Notification.MediaStyle().setMediaSession(session.getSessionToken()).setShowActionsInCompactView(0,1,2)).setOngoing(playing).build();
  if(playing){startForegroundService(new Intent(this,Player.class));startForeground(14,n);}
  else{getSystemService(NotificationManager.class).notify(14,n);stopForeground(false);}
 }
 void halt(){
  account();main.removeCallbacks(tick);if(engine!=null)engine.stopped=true;engine=null;playing=false;resume=false;
  if(lock.isHeld())lock.release();session.setActive(false);audio.abandonAudioFocusRequest(focus);stopForeground(true);getSystemService(NotificationManager.class).cancel(14);stopSelf();Store.save();
 }
 void pause(){if(!playing)return;account();playing=false;if(engine!=null)engine.paused=true;main.removeCallbacks(tick);if(lock.isHeld())lock.release();notifySong();Store.save();}
 void start(){
  if(audio.requestAudioFocus(focus)!=AudioManager.AUDIOFOCUS_REQUEST_GRANTED){error="Звук сейчас занят";halt();return;}
  if(!lock.isHeld())lock.acquire();mark=SystemClock.elapsedRealtime();playing=true;engine.paused=false;notifySong();main.removeCallbacks(tick);main.postDelayed(tick,500);
  if(engine.getState()==Thread.State.NEW)engine.start();
 }
 void play(String key){
  JSONObject t=Store.song(key);if(t==null)return;
  account();if(engine!=null)engine.stopped=true;
  played=0;counted=false;id=key;Store.put(Store.db,"Last",id);
  engine=new Engine(Store.file(t.optString("FileName")).getPath(),(e,err)->main.post(()->{
   if(e!=engine)return;
   if(err!=null){error="Не удалось воспроизвести: "+err;halt();}
   else if(repeat)play(id);else next(true);
  }),Store.obj(Store.db,"Fx"));
  apply();start();
 }
 void apply(){
  if(engine!=null){engine.settings=Store.obj(Store.db,"Fx");engine.volume=(float)Math.min(1,Math.max(0,Store.db.optDouble("Volume",1)));}
 }
 void toggle(){if(playing)pause();else if(engine!=null)start();else if(!id.isEmpty())play(id);}
 void next(boolean end){
  if(order.isEmpty()){halt();return;}int pos=order.indexOf(id);
  if(end&&!shuffle&&pos==order.size()-1){halt();return;}
  String n;
  if(shuffle){if(bag.isEmpty()){bag.addAll(order);Collections.shuffle(bag,random);if(bag.size()>1&&bag.get(0).equals(id))Collections.swap(bag,0,1+random.nextInt(bag.size()-1));}n=bag.remove(0);}
  else n=order.get((pos+1)%order.size());
  if(prev.size()>500)prev.remove(0);prev.add(id);play(n);
 }
 void back(){if(!prev.isEmpty())play(prev.remove(prev.size()-1));else if(!order.isEmpty())play(order.get((order.indexOf(id)+order.size()-1)%order.size()));}
 void command(String cmd,String arg){
  try{
   switch(cmd){
    case "play":JSONObject p=new JSONObject(arg);JSONArray keys=p.getJSONArray("ids");order.clear();prev.clear();bag.clear();
     for(int i=0;i<keys.length();i++){String k=keys.getString(i);if(Store.song(k)!=null&&!order.contains(k))order.add(k);}
     String k=p.getString("id");if(shuffle){bag.addAll(order);bag.remove(k);Collections.shuffle(bag,random);}play(k);break;
    case "toggle":toggle();break;case "next":next(false);break;case "back":back();break;case "stop":halt();id="";break;
    case "seek":if(engine!=null)engine.seek=Math.max(0,Long.parseLong(arg));break;
    case "volume":if(engine!=null)engine.volume=Math.max(0,Math.min(1,Float.parseFloat(arg)));break;
    case "shuffle":shuffle=!shuffle;bag.clear();if(shuffle){bag.addAll(order);bag.remove(id);Collections.shuffle(bag,random);}break;
    case "repeat":repeat=!repeat;break;case "fx":engineSettings(arg);break;case "apply":apply();break;
   }
  }catch(Exception e){error=e.toString();}
 }
 void engineSettings(String arg)throws Exception{if(engine!=null)engine.settings=new JSONObject(arg);}
 public void onDestroy(){halt();live=null;unregisterReceiver(unplug);session.release();super.onDestroy();}
}
