package app.tape.mobile;
import android.content.*;
import android.util.AtomicFile;
import android.media.*;
import android.net.Uri;
import android.provider.OpenableColumns;
import android.database.Cursor;
import android.graphics.*;
import org.json.*;
import java.io.*;
import java.util.*;
import java.util.zip.*;
import java.nio.charset.StandardCharsets;
import java.net.*;

final class Store {
 static File root;
 static JSONObject db;
 static int rev;
 static String message="";
 static synchronized void init(Context c){
  if(db!=null)return;
  root=new File(c.getFilesDir(),"TAPE"); File old=new File(c.getFilesDir(),"previous");
  if(!root.exists()&&old.exists())old.renameTo(root);
  root.mkdirs();
  try{db=new JSONObject(new String(new AtomicFile(new File(root,"library.json")).readFully(),"UTF-8"));}
  catch(Exception e){try{db=new JSONObject("{\"Songs\":[],\"Lists\":[],\"History\":{},\"Lyrics\":{}}");}catch(Exception ignored){}}
 }
 static File file(String n){if(!valid(n))throw new IllegalArgumentException("Имя файла");return new File(root,n);}
 static boolean valid(String n){return n.matches("[a-zA-Z0-9_-]{1,96}\\.(mp3|m4a|ogg|opus|aac|flac|wav|mp4|webm|jpg|bin)");}
 static synchronized void put(JSONObject o,String k,Object x){try{o.put(k,x);}catch(Exception e){throw new RuntimeException(e);}}
 static JSONObject obj(JSONObject o,String k){if(o.optJSONObject(k)==null)put(o,k,new JSONObject());return o.optJSONObject(k);}
 static void write(File dir,JSONObject data)throws Exception{
  AtomicFile f=new AtomicFile(new File(dir,"library.json"));FileOutputStream out=f.startWrite();
  try{out.write(data.toString().getBytes(StandardCharsets.UTF_8));f.finishWrite(out);}catch(Exception e){f.failWrite(out);throw e;}
 }
 static synchronized void save(){try{write(root,db);}catch(Exception e){message="Не удалось сохранить библиотеку";}}
 static synchronized JSONObject song(String key){
  JSONArray a=db.optJSONArray("Songs");for(int i=0;i<a.length();i++){JSONObject t=a.optJSONObject(i);if(t!=null&&key.equals(t.optString("Id")))return t;}return null;
 }
 static synchronized void config(String json)throws Exception{
  JSONObject patch=new JSONObject(json);Iterator<String> keys=patch.keys();
  while(keys.hasNext()){String k=keys.next();if(!k.equals("History"))db.put(k,patch.get(k));}
  save();
 }
 static long copy(InputStream in,OutputStream out,long limit)throws IOException{
  byte[] b=new byte[65536];long size=0;int n;while((n=in.read(b))!=-1){size+=n;if(size>limit)throw new IOException("Файл слишком большой");out.write(b,0,n);}return size;
 }
 static String read(InputStream in)throws IOException{ByteArrayOutputStream b=new ByteArrayOutputStream();copy(in,b,16000000);return b.toString("UTF-8");}
 static void erase(File dir){File[] all=dir.listFiles();if(all!=null)for(File f:all)if(f.isFile())f.delete();dir.delete();}
 static void restore(InputStream raw)throws Exception{
  File stage=new File(root.getParent(),"incoming");erase(stage);if(!stage.mkdir())throw new IOException("Нет места");
  JSONObject fresh=null;long total=0;int count=0;
  try(ZipInputStream zip=new ZipInputStream(new BufferedInputStream(raw))){
   ZipEntry e;while((e=zip.getNextEntry())!=null){
    String n=e.getName();if(++count>18000)throw new IOException("Слишком много файлов");
    if(n.equals("library.json"))fresh=new JSONObject(read(zip));
    else if(valid(n)){try(FileOutputStream f=new FileOutputStream(new File(stage,n))){total+=copy(zip,f,536870912L);}}
    if(total>12000000000L)throw new IOException("Слишком большой архив");
    zip.closeEntry();
   }
   if(fresh==null)throw new IOException("Нужен архив TAPE-Library.zip");
   JSONArray a=fresh.getJSONArray("Songs");fresh.getJSONArray("Lists");
   Set<String> ids=new HashSet<>();
   for(int i=0;i<a.length();i++){
    JSONObject t=a.getJSONObject(i);String id=t.getString("Id"),n=t.getString("FileName");
    if(!id.matches("[a-zA-Z0-9_-]{1,96}")||!ids.add(id)||!valid(n)||!new File(stage,n).isFile())throw new IOException("Повреждён архив");
    if(!(t.optDouble("Length",0)>0)){
     MediaMetadataRetriever tags=new MediaMetadataRetriever();
     try{tags.setDataSource(new File(stage,n).getPath());t.put("Length",Long.parseLong(tags.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION))/1000.0);}
     catch(Exception ignored){}finally{tags.release();}
    }
   }
   fresh.remove("FragmentRepair2");FragmentedAudio.scan(fresh,stage,false);write(stage,fresh);
   synchronized(Store.class){
    File old=new File(root.getParent(),"previous");erase(old);
    if(!root.renameTo(old))throw new IOException("Ошибка записи");
    if(!stage.renameTo(root)){old.renameTo(root);throw new IOException("Ошибка перемещения");}
    db=fresh;rev++;message="Перенесено треков: "+a.length();erase(old);
   }
  }finally{erase(stage);}
 }
 static void backup(OutputStream stream)throws Exception{
  try(ZipOutputStream z=new ZipOutputStream(new BufferedOutputStream(stream))){
   z.setLevel(0);
   JSONObject snapshot; synchronized(Store.class){snapshot=new JSONObject(db.toString());}
   z.putNextEntry(new ZipEntry("library.json"));z.write(snapshot.toString().getBytes("UTF-8"));z.closeEntry();
   HashSet<String> files=new HashSet<>();JSONArray a=snapshot.getJSONArray("Songs");
   for(int i=0;i<a.length();i++){JSONObject t=a.getJSONObject(i);files.add(t.getString("FileName"));files.add(t.optString("Image"));}
   if(snapshot.optBoolean("HasWallpaper"))files.add("wallpaper.jpg");
   for(String n:files)if(valid(n)&&file(n).isFile()){z.putNextEntry(new ZipEntry(n));try(FileInputStream fin=new FileInputStream(file(n))){copy(fin,z,536870912L);}z.closeEntry();}
  }
 }
 static String name(Context c,Uri u){
  try(Cursor row=c.getContentResolver().query(u,new String[]{OpenableColumns.DISPLAY_NAME},null,null,null)){if(row!=null&&row.moveToFirst())return row.getString(0);}catch(Exception ignore){}
  return "Музыка";
 }
 static void picture(InputStream in,String name)throws Exception{
  File temp=new File(root,"pic.tmp");try(FileOutputStream out=new FileOutputStream(temp)){copy(in,out,48000000);}
  BitmapFactory.Options opt=new BitmapFactory.Options();opt.inJustDecodeBounds=true;BitmapFactory.decodeFile(temp.getPath(),opt);
  int width=name.equals("wallpaper.jpg")?1920:800;
  opt.inSampleSize=1;
  while(Math.max(opt.outWidth,opt.outHeight)/opt.inSampleSize>width*1.4)opt.inSampleSize*=2;
  opt.inJustDecodeBounds=false;Bitmap b=BitmapFactory.decodeFile(temp.getPath(),opt);temp.delete();
  if(b==null)throw new IOException("Неверное изображение");
  try(FileOutputStream out=new FileOutputStream(file(name))){b.compress(Bitmap.CompressFormat.JPEG,90,out);}finally{b.recycle();}
 }
 static String tag(MediaMetadataRetriever m,int k,String fallback){String s=m.extractMetadata(k);return s==null||s.trim().isEmpty()?fallback:s;}
 static void add(InputStream in,String filename,String url)throws Exception{
  String id=UUID.randomUUID().toString(),ext=filename.substring(filename.lastIndexOf('.')+1).toLowerCase(Locale.ROOT);
  String name=id+"."+ext;if(!valid(name)||ext.equals("jpg"))name=id+".bin";
  File dst=file(name);MediaMetadataRetriever reader=new MediaMetadataRetriever();boolean ok=false;
  try{
   try(FileOutputStream out=new FileOutputStream(dst)){copy(in,out,536870912);}
   if(FragmentedAudio.supports(name))FragmentedAudio.repair(dst);reader.setDataSource(dst.getPath());
   if(!"yes".equals(reader.extractMetadata(MediaMetadataRetriever.METADATA_KEY_HAS_AUDIO)))throw new IOException("Нет аудиодорожки");
   JSONObject t=new JSONObject();t.put("Id",id);t.put("FileName",name);t.put("Source",url.isEmpty()?"Телефон":new URL(url).getHost());t.put("Url",url);
   t.put("Title",tag(reader,7,filename.replaceFirst("\\.[^.]+$","")));t.put("Artist",tag(reader,2,""));t.put("Genre",tag(reader,6,""));t.put("Length",Double.parseDouble(tag(reader,9,"0"))/1000);
   try{byte[] cover=reader.getEmbeddedPicture();if(cover!=null){picture(new ByteArrayInputStream(cover),id+".jpg");t.put("Image",id+".jpg");}}catch(Exception ignore){}
   synchronized(Store.class){db.getJSONArray("Songs").put(t);save();rev++;ok=true;}
  }finally{reader.release();if(!ok)dst.delete();}
 }
 static HttpURLConnection connect(String url)throws Exception{
  if(!url.startsWith("https://"))throw new IOException("Нужна ссылка HTTPS");
  HttpURLConnection c=(HttpURLConnection)new URL(url).openConnection();c.setRequestProperty("User-Agent","TAPE-Android/1.0");c.setConnectTimeout(12000);c.setReadTimeout(20000);
  if(c.getResponseCode()/100!=2)throw new IOException("HTTP "+c.getResponseCode());return c;
 }
}

