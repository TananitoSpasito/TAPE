package app.tape.mobile;
import android.media.*;
import android.os.*;
import java.nio.*;
import java.util.*;
import org.json.*;

final class Engine extends Thread {
 interface Callback {void end(Engine e,String error);}
 static final AudioAttributes ATTR=new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build();
 final String path;
 final Callback callback;
 volatile boolean stopped,paused;
 volatile long position,seek=-1,duration;
 volatile JSONObject settings;
 volatile float volume=1,actualSpeed=1;
 Engine(String path,Callback cb,JSONObject fx){this.path=path;callback=cb;settings=fx;}
 public void run(){
  android.os.Process.setThreadPriority(android.os.Process.THREAD_PRIORITY_AUDIO);
  MediaExtractor src=new MediaExtractor();MediaCodec decoder=null;AudioTrack output=null;String error=null;
  try{
   src.setDataSource(path);MediaFormat fm=null;String mime=null;
   for(int i=0;i<src.getTrackCount();i++){MediaFormat f=src.getTrackFormat(i);String m=f.getString(MediaFormat.KEY_MIME);if(m.startsWith("audio/")){fm=f;mime=m;src.selectTrack(i);break;}}
   if(fm==null)throw new Exception("Нет аудио");
   if(fm.containsKey(MediaFormat.KEY_DURATION))duration=fm.getLong(MediaFormat.KEY_DURATION)/1000;
   boolean raw=mime.equals("audio/raw");
   if(!raw){decoder=MediaCodec.createDecoderByType(mime);decoder.configure(fm,null,null,0);decoder.start();}
   ByteBuffer packet=raw?ByteBuffer.allocateDirect(262144):null;
   MediaCodec.BufferInfo info=new MediaCodec.BufferInfo();
   boolean sent=false,hold=false,ended=false;float speed=0,level=-1;
   short[] pcm=new short[16384];Rack rack=null;JSONObject last=null;long skipTo=-1;
   while(!stopped&&!ended){
    if(paused){
     if(output!=null&&!hold){output.pause();hold=true;}
     if(seek>=0)position=seek;Thread.sleep(40);continue;
    }
    if(seek>=0){
     long pos=seek;seek=-1;src.seekTo(pos*1000,MediaExtractor.SEEK_TO_PREVIOUS_SYNC);
     skipTo=pos*1000;position=pos;if(decoder!=null)decoder.flush();sent=false;
     if(output!=null){output.pause();output.flush();hold=true;rack.reset();}
    }
    if(hold&&output!=null){output.play();hold=false;}
    ByteBuffer b;int idx=-1;
    if(raw){
     packet.clear();int size=src.readSampleData(packet,0);if(size<0)break;
     info.set(0,size,src.getSampleTime(),0);src.advance();b=packet;
    }else{
     if(!sent){
      int j=decoder.dequeueInputBuffer(3000);
      if(j>=0){
       ByteBuffer input=decoder.getInputBuffer(j);input.clear();int sz=src.readSampleData(input,0);
       if(sz<0){decoder.queueInputBuffer(j,0,0,0,MediaCodec.BUFFER_FLAG_END_OF_STREAM);sent=true;}
       else{decoder.queueInputBuffer(j,0,sz,src.getSampleTime(),0);src.advance();}
      }
     }
     idx=decoder.dequeueOutputBuffer(info,8000);
     if(idx<0){if(idx==MediaCodec.INFO_OUTPUT_FORMAT_CHANGED)fm=decoder.getOutputFormat();continue;}
     b=decoder.getOutputBuffer(idx);ended=(info.flags&MediaCodec.BUFFER_FLAG_END_OF_STREAM)!=0;
    }
    if(b!=null&&info.size>0&&info.presentationTimeUs>=skipTo){
     if(output==null){
      int rate=fm.getInteger(MediaFormat.KEY_SAMPLE_RATE),ch=fm.getInteger(MediaFormat.KEY_CHANNEL_COUNT);
      if(ch>2||ch<1)throw new Exception("Поддерживаются моно и стерео");
      int mask=ch==2?AudioFormat.CHANNEL_OUT_STEREO:AudioFormat.CHANNEL_OUT_MONO;
      int frame=2*ch, bytes=Math.max(AudioTrack.getMinBufferSize(rate,mask,2)*2,(rate/8)*frame);
      output=new AudioTrack.Builder().setAudioAttributes(ATTR).setAudioFormat(new AudioFormat.Builder().setSampleRate(rate).setEncoding(2).setChannelMask(mask).build()).setBufferSizeInBytes(((bytes+frame-1)/frame)*frame).build();
      rack=new Rack(rate,ch);output.play();
     }
     if(settings!=last){last=settings;rack.set(last);}
     if(speed!=rack.speed){speed=rack.speed;try{output.setPlaybackParams(new PlaybackParams().allowDefaults().setSpeed(speed).setPitch(speed));actualSpeed=speed;}catch(Exception ignored){}}
     if(level!=volume){level=volume;output.setVolume(level);}
     position=info.presentationTimeUs/1000;
     b.limit(info.offset+info.size);b.position(info.offset);b.order(ByteOrder.LITTLE_ENDIAN);
     boolean floats=fm.containsKey("pcm-encoding")&&fm.getInteger("pcm-encoding")==4;
     int len=info.size/(floats?4:2);
     if(pcm.length<len)pcm=new short[len];
     if(floats){FloatBuffer fb=b.asFloatBuffer();for(int z=0;z<len;z++)pcm[z]=(short)(Math.max(-1,Math.min(1,fb.get()))*32767);}
     else b.asShortBuffer().get(pcm,0,len);
     rack.apply(pcm,len,position,duration);
     int done=0;while(done<len&&!stopped){int n=output.write(pcm,done,len-done);if(n<=0)throw new Exception("Ошибка аудиовыхода");done+=n;}
    }
    if(idx>=0)decoder.releaseOutputBuffer(idx,false);
   }
   if(output!=null&&!stopped)Thread.sleep((long)(150/Math.max(.5,speed)));
  }catch(Exception e){error=e.toString();}
  finally{if(output!=null)output.release();if(decoder!=null)decoder.release();src.release();}
  if(!stopped)callback.end(this,error);
 }
 static class Rack {
  int rate,channels,idx,mask;boolean bypass;
  double room,echo,phone,drive,crush,chorus,compress,fadeIn,fadeOut,delay,angle,env;
  float speed=1;
  double[][] taps=new double[2][],wet=new double[2][];
  double[] lo=new double[2],hi=new double[2];double[][] x=new double[2][5],y=new double[2][5];
  double[] a=new double[5],g=new double[5],k=new double[5],l=new double[5];boolean[] enabled=new boolean[5];
  Rack(int r,int c){rate=r;channels=c;for(int j=0;j<c;j++){taps[j]=new double[r];wet[j]=new double[r];}}
  void reset(){for(int j=0;j<channels;j++){Arrays.fill(taps[j],0);Arrays.fill(wet[j],0);Arrays.fill(x[j],0);Arrays.fill(y[j],0);}}
  double knob(JSONObject f,String name,int bit,double def,double max){return bypass||(mask&(1<<bit))!=0?def:Math.min(max,Math.max(0,f.optDouble(name,def)));}
  void set(JSONObject f){
   mask=f.optInt("Disabled");bypass=f.optBoolean("Bypass");speed=(float)Math.max(.5,knob(f,"Speed",0,1,2));compress=knob(f,"Compress",1,0,1);room=knob(f,"Reverb",2,0,1);
   chorus=knob(f,"Chorus",3,0,1);echo=knob(f,"Delay",4,0,1);delay=knob(f,"DelayMs",5,280,950)*rate/1000;
   phone=knob(f,"Phone",6,0,1);double q=knob(f,"Crush",7,0,1);crush=q==0?0:Math.pow(2,15-Math.round(q*12));
   fadeIn=knob(f,"FadeIn",8,0,20)*1000*speed;fadeOut=knob(f,"FadeOut",9,0,20)*1000*speed;drive=knob(f,"Drive",10,0,1);
   JSONArray eq=f.optJSONArray("Eq");int[] hz={80,250,1000,4000,12000};
   for(int n=0;n<5;n++){
    double db=eq==null?0:Math.max(-12,Math.min(12,eq.optDouble(n,0)));
    enabled[n]=db!=0&&hz[n]<rate*.49&&(mask&2048)==0;
    double w=2*Math.PI*hz[n]/rate,b=Math.sin(w)/1.8,v=Math.pow(10,db/40),m=1/(1+b/v);
    a[n]=(1+b*v)*m;g[n]=-2*Math.cos(w)*m;k[n]=(1-b*v)*m;l[n]=(1-b/v)*m;
   }
  }
  void apply(short[] buf,int count,long time,long total){
   if(bypass)return;
   double fade=fadeIn>0?Math.min(1,time/fadeIn):1;
   if(fadeOut>0&&total>0)fade=Math.min(fade,Math.max(0,total-time)/fadeOut);
   for(int i=0;i<count;i+=channels){
    for(int c=0;c<channels&&i+c<count;c++){
     double v=buf[i+c]/32768.0;
     for(int n=0;n<5;n++)if(enabled[n]){
      double o=a[n]*v+x[c][n];x[c][n]=g[n]*(v-o)+y[c][n];y[c][n]=k[n]*v-l[n]*o;v=o;
     }
     if(phone>0){lo[c]+=.045*(v-lo[c]);hi[c]+=.36*(v-lo[c]-hi[c]);v+=phone*(hi[c]*1.38-v);}
     if(compress>0){double p=Math.abs(v);env+=(p-env)*(p>env?.005:.00025);v*=1+compress*((env>.18?(.18+(env-.18)*.22)/env:1)*1.42-1);}
     if(drive>0)v+=(Math.tanh(v*(1+drive*10))-v)*drive;
     if(crush>0)v=Math.rint(v*crush)/crush;
     if(chorus>0||echo>0){
      double e=taps[c][(idx+rate-(int)delay)%rate];
      taps[c][idx]=v+e*.4*echo;
      if(chorus>0)v+=(taps[c][(idx+rate-(int)(rate*(.018+.004*Math.sin(angle+3*c))))%rate]-v)*chorus*.48;
      v+=echo*(e*.75-v*.24);
     }
     if(room>0){
      double[] r=wet[c];double d=r[(idx+rate-(int)(rate*(.031+c*.004)))%rate]*.35+r[(idx+rate-(int)(rate*(.057-c*.005)))%rate]*.36+r[(idx+rate-(int)(rate*.079))%rate]*.29;
      r[idx]=v+d*.74;v+=room*(d*.63-v*.37);
     }
     buf[i+c]=(short)Math.max(-32768,Math.min(32767,v*fade*32767));
    }
    if(++idx==rate)idx=0;angle+=5.0/rate;
   }
  }
 }
}

