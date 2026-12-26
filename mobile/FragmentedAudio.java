package app.tape.mobile;

import android.media.*;
import java.io.*;
import java.nio.ByteBuffer;
import java.nio.file.*;
import org.json.*;

// Android sometimes reports only the first segment duration for concatenated DASH/HLS fragments.
final class FragmentedAudio {
 static boolean supports(String name){return name.endsWith(".m4a")||name.endsWith(".mp4")||name.endsWith(".bin");}
 static boolean fragmented(File f)throws IOException{
  try(RandomAccessFile r=new RandomAccessFile(f,"r")){
   int indexes=0,fragments=0;long pos=0;
   while(pos+8<=r.length()){
    r.seek(pos);long size=r.readInt()&0xffffffffL;int type=r.readInt();
    if(size==1)size=r.readLong();
    if(size<8||size>r.length()-pos)break;
    if(type==0x73696478&&++indexes>1)return true;
    if(type==0x6d6f6f66&&++fragments>1&&indexes==0)return true;
    pos+=size;
   }
   return false;
  }
 }
 static double repair(File f)throws Exception{
  if(!fragmented(f))return 0;
  File tmp=File.createTempFile("remux",".tmp",f.getParentFile());
  MediaExtractor in=new MediaExtractor();
  try{
   in.setDataSource(f.getPath());if(in.getTrackCount()!=1)return 0;
   MediaFormat fmt=in.getTrackFormat(0);
   if(!"audio/mp4a-latm".equals(fmt.getString(MediaFormat.KEY_MIME)))return 0;
   in.selectTrack(0);
   MediaMuxer out=new MediaMuxer(tmp.getPath(),MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
   long last=-1;
   try{
    int track=out.addTrack(fmt);out.start();
    MediaCodec.BufferInfo info=new MediaCodec.BufferInfo();
    ByteBuffer buf=ByteBuffer.allocateDirect(262144);
    while(true){
     buf.clear();int n=in.readSampleData(buf,0);if(n<0)break;
     long time=in.getSampleTime();
     if(time<=last||n>buf.capacity())throw new IOException("Некорректные фрагменты");
     info.set(0,n,time,MediaCodec.BUFFER_FLAG_KEY_FRAME);
     out.writeSampleData(track,buf,info);last=time;
     if(!in.advance())break;
    }
    out.stop();
   }finally{out.release();}
   if(tmp.length()<f.length()*.85||last<=0)throw new IOException("Неполный файл");
   MediaMetadataRetriever check=new MediaMetadataRetriever();
   double sec;
   try{check.setDataSource(tmp.getPath());sec=Long.parseLong(check.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION))/1000.;}finally{check.release();}
   if(Math.abs(sec-last/1000000.)>1)throw new IOException("Не удалось проверить длительность");
   Files.move(tmp.toPath(),f.toPath(),StandardCopyOption.ATOMIC_MOVE,StandardCopyOption.REPLACE_EXISTING);
   return sec;
  }finally{in.release();tmp.delete();}
 }
static volatile int checking,total;
 static void migrate(){
  JSONObject data;
  synchronized(Store.class){data=Store.db;if(data.optBoolean("FragmentRepair2"))return;}
  scan(data,Store.root,true);
 }
 static synchronized void scan(JSONObject data,File folder,boolean live){
  boolean changed=false,ok=true;
  JSONArray a=data.optJSONArray("Songs");if(a==null)return;
  total=a.length();
  try{
   for(int i=0;i<total;i++)try{
    checking=i+1;
    JSONObject track=a.getJSONObject(i);
    String name=track.optString("FileName");
    if(!Store.valid(name)||!supports(name))continue;
    File f=new File(folder,name);
    double length=repair(f);
    if(length==0&&track.optDouble("Length",0)<=11){
     MediaMetadataRetriever reader=new MediaMetadataRetriever();
     try{reader.setDataSource(f.getPath());length=Long.parseLong(reader.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION))/1000.;}finally{reader.release();}
    }
    if(length>0&&Math.abs(length-track.optDouble("Length",0))>.05)synchronized(Store.class){
     JSONObject row=live?Store.song(track.getString("Id")):track;
     if(row!=null){row.put("Length",length);changed=true;}
    }
   }catch(Exception e){ok=false;}
   synchronized(Store.class){
    if(ok)Store.put(data,"FragmentRepair2",true);
    if(live&&data==Store.db){if(changed)Store.rev++;if(ok||changed)Store.save();}
   }
  }finally{checking=0;}
 }
}
