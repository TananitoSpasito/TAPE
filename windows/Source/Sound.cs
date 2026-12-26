using System;
using System.IO;
using System.Linq;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

public class Rack {
    public bool Bypass;
    public int Disabled;
    public bool Off(int bit){return (Disabled&(1<<bit))!=0;}
    public double Speed=1, Reverb, Delay, DelayMs=280, Compress, Phone, Chorus, Crush, Drive, FadeIn, FadeOut;
    public double[] Eq=new double[5];
    public Rack Clone(){var x=(Rack)MemberwiseClone();x.Eq=(double[])Eq.Clone();return x;}
    public Rack Active(){
        Rack fx=Clone();
        if(Off(0))fx.Speed=1;if(Off(1))fx.Compress=0;if(Off(2))fx.Reverb=0;
        if(Off(3))fx.Chorus=0;if(Off(4))fx.Delay=0;if(Off(5))fx.DelayMs=280;
        if(Off(6))fx.Phone=0;if(Off(7))fx.Crush=0;if(Off(8))fx.FadeIn=0;
        if(Off(9))fx.FadeOut=0;if(Off(10))fx.Drive=0;if(Off(11))Array.Clear(fx.Eq,0,5);
        return fx;
    }
}

class Peak {
    double b0,b1,b2,a1,a2;
    double l1,l2,r1,r2;
    public void Tune(double hz,double db){
        double w=2*Math.PI*hz/44100, alpha=Math.Sin(w)/1.8, a=Math.Pow(10,db/40), inv=1/(1+alpha/a);
        b0=(1+alpha*a)*inv;b1=a1=-2*Math.Cos(w)*inv;
        b2=(1-alpha*a)*inv;a2=(1-alpha/a)*inv;
    }
    public void Clear(){l1=l2=r1=r2=0;}
    public void Apply(ref double l,ref double r){
        double yl=b0*l+l1,yr=b0*r+r1;
        l1=b1*l-a1*yl+l2;l2=b2*l-a2*yl;
        r1=b1*r-a1*yr+r2;r2=b2*r-a2*yr;
        l=yl;r=yr;
    }
}
class Echo {
    readonly double[] data;
    int i;
    public Echo(int length){data=new double[length];}
    public double Read(int offset){int j=i-offset;return data[j<0?j+data.Length:j];}
    public void Write(double v){data[i]=v;if(++i==data.Length)i=0;}
    public double Room(double input){
        double v=data[i];Write(input+v*.73);return v;
    }
    public void Clear(){Array.Clear(data,0,data.Length);i=0;}
}
public class SoundStream : ISampleProvider,IDisposable {
    const int Rate=44100;
    readonly AudioFileReader reader;
    readonly int channels;
    readonly float[] samples;
    readonly Peak[] eq={new Peak(),new Peak(),new Peak(),new Peak(),new Peak()};
    readonly double[] hz={80,250,1000,4000,12000};
    readonly Echo delayL=new Echo(44101),delayR=new Echo(44101),chorusL=new Echo(2048),chorusR=new Echo(2048);
    readonly Echo[] room={new Echo(1223),new Echo(1597),new Echo(1877),new Echo(2011),new Echo(2281),new Echo(2503),new Echo(2719),new Echo(2971)};
    readonly object sync=new object();
    public volatile Rack Settings;
    public volatile float Gain=1;
    public readonly double Seconds;
    public WaveFormat WaveFormat {get;private set;}
    double phase,cursor,envelope,lowL,lowR,highL,highR,angle;
    double aL,aR,bL,bR;
    int offset,filled;
    bool active,primed,disposed;
    Rack applied;
    public SoundStream(string path,Rack initial){
        reader=new AudioFileReader(path);
        channels=reader.WaveFormat.Channels;
        samples=new float[4096*channels];
        Seconds=reader.TotalTime.TotalSeconds;
        WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(Rate,2);
        Settings=initial.Active();
    }
    public double Position {
        get{lock(sync)return cursor;}
        set{
            lock(sync){
                reader.CurrentTime=TimeSpan.FromSeconds(Math.Max(0,Math.Min(Seconds,value)));
                cursor=reader.CurrentTime.TotalSeconds;phase=0;offset=filled=0;primed=false;Reset();
            }
        }
    }
    void Reset(){
        foreach(var f in eq)f.Clear();
        foreach(var e in room)e.Clear();
        delayL.Clear();delayR.Clear();chorusL.Clear();chorusR.Clear();
        lowL=lowR=highL=highR=angle=envelope=0;
    }
    bool Frame(out double l,out double r){
        if(offset+channels>filled){offset=0;filled=reader.Read(samples,0,samples.Length);}
        if(filled<channels){l=r=0;return false;}
        l=samples[offset];r=channels==1?l:samples[offset+1];offset+=channels;return true;
    }
    static double Clip(double x){return Math.Min(1,Math.Max(-1,x));}
    public int Read(float[] buffer,int start,int count){
        lock(sync){
            if(disposed)return 0;
            var f=Settings;
            if(applied!=f){
                if(applied!=null&&(f.Bypass!=applied.Bypass||f.Delay==0&&applied.Delay>0||f.Reverb==0&&applied.Reverb>0))Reset();
                for(int i=0;i<5;i++)eq[i].Tune(hz[i],f.Eq[i]);
                applied=f;
            }
            double speed=f.Bypass?1:Math.Max(.5,Math.Min(2,f.Speed));
            double step=reader.WaveFormat.SampleRate*speed/Rate;
            double gain=Gain,drive=1+f.Drive*10,norm=Math.Tanh(drive);
            int lag=(int)(Math.Max(40,Math.Min(950,f.DelayMs))*Rate/1000);
            double quant=Math.Pow(2,15-Math.Round(f.Crush*12));
            if(!primed){active=Frame(out aL,out aR);Frame(out bL,out bR);primed=true;}
            int end=start+count-1,at=start;
            while(at<end&&active){
                double l=aL+(bL-aL)*phase,r=aR+(bR-aR)*phase;
                if(!f.Bypass){
                    for(int i=0;i<5;i++)if(f.Eq[i]!=0)eq[i].Apply(ref l,ref r);
                    if(f.Phone>0){
                        lowL+=.045*(l-lowL);lowR+=.045*(r-lowR);
                        highL+=.36*(l-lowL-highL);highR+=.36*(r-lowR-highR);
                        double mid=(highL+highR)*.72;
                        l+=(mid-l)*f.Phone;r+=(mid-r)*f.Phone;
                    }
                    if(f.Compress>0){
                        double peak=Math.Max(Math.Abs(l),Math.Abs(r));
                        envelope+=(peak-envelope)*(peak>envelope?.005:.00025);
                        double comp=(envelope>.18?(.18+(envelope-.18)*.22)/envelope:1)*1.42;
                        l*=1+f.Compress*(comp-1);r*=1+f.Compress*(comp-1);
                    }
                    if(f.Drive>0){
                        l+=(Math.Tanh(l*drive)/norm-l)*f.Drive;
                        r+=(Math.Tanh(r*drive)/norm-r)*f.Drive;
                    }
                    if(f.Crush>0){l=Math.Round(l*quant)/quant;r=Math.Round(r*quant)/quant;}
                    if(f.Chorus>0){
                        angle+=.000114;if(angle>6.283185)angle-=6.283185;
                        double mod=171*Math.Sin(angle);
                        int p=(int)(815+mod),q=(int)(815-mod);
                        double dl=chorusL.Read(p),dr=chorusR.Read(q);
                        dl+=(chorusL.Read(p+1)-dl)*(815+mod-p);dr+=(chorusR.Read(q+1)-dr)*(815-mod-q);
                        chorusL.Write(l);chorusR.Write(r);l+=(dl-l)*.47*f.Chorus;r+=(dr-r)*.47*f.Chorus;
                    }
                    if(f.Delay>0){
                        double x=delayL.Read(lag),y=delayR.Read(lag);
                        delayL.Write(l+y*.41);delayR.Write(r+x*.41);
                        l=l*(1-.24*f.Delay)+x*f.Delay*.74;r=r*(1-.24*f.Delay)+y*f.Delay*.74;
                    }
                    if(f.Reverb>0){
                        double v=(l+r)*.5,wetL=0,wetR=0;
                        for(int j=0;j<8;j+=2){wetL+=room[j].Room(v);wetR+=room[j+1].Room(v);}
                        l+=(wetL*.24-l*.52)*f.Reverb;r+=(wetR*.24-r*.52)*f.Reverb;
                    }
                    double fade=1;
                    if(f.FadeIn>0)fade=Math.Min(fade,cursor/(f.FadeIn*speed));
                    if(f.FadeOut>0)fade=Math.Min(fade,Math.Max(0,Seconds-cursor)/(f.FadeOut*speed));
                    l*=fade;r*=fade;
                }
                buffer[at++]=(float)Clip(gain*l);buffer[at++]=(float)Clip(gain*r);
                cursor+=speed/Rate;phase+=step;
                while(phase>=1&&active){
                    phase-=1;aL=bL;aR=bR;active=Frame(out bL,out bR);
                }
            }
            return at-start;
        }
    }
    public void Dispose(){lock(sync){if(disposed)return;disposed=true;reader.Dispose();}}
}
class Deck {
    SoundStream source;
    WasapiOut device;
    bool closed;
    public event Action<Exception> Ended;
    public double Volume {set{source.Gain=(float)value;}}
    public double Duration {get{return source.Seconds;}}
    public TimeSpan Position {get{return TimeSpan.FromSeconds(source.Position);}set{source.Position=value.TotalSeconds;}}
    public void Set(Rack r){source.Settings=r.Active();}
    public Deck(string path,Rack initial){
        source=new SoundStream(path,initial);
        try{
            device=new WasapiOut(NAudio.CoreAudioApi.AudioClientShareMode.Shared,false,100);
            device.Init(new SampleToWaveProvider16(source));
            device.PlaybackStopped+=(s,e)=>{var cb=Ended;if(!closed&&cb!=null)cb(e.Exception);};
        }catch{Close();throw;}
    }
    public void Play(){device.Play();}
    public void Pause(){device.Pause();}
    public void Close(){
        if(closed)return;closed=true;
        if(device!=null){device.Stop();device.Dispose();}
        source.Dispose();
    }
}
