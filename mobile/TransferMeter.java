package app.tape.mobile;

import android.os.SystemClock;
import org.json.JSONObject;

final class TransferMeter {
 private static int item,total;
 private static long started,partStart,bytes,size;
 private static int remaining;
 private static double ratio;
 static synchronized void reset(int count){
  item=0;total=count;started=SystemClock.elapsedRealtime();begin(1,count);
 }
 static synchronized void begin(int number,int count){
  item=number;total=Math.max(number,count);partStart=SystemClock.elapsedRealtime();
  bytes=size=0;remaining=-1;ratio=-1;
 }
 static synchronized void direct(long n,long max){
  bytes=n;size=max;
  ratio=max>0?Math.min(1,(double)n/max):-1;
  long elapsed=SystemClock.elapsedRealtime()-partStart;
  remaining=elapsed>=350&&ratio>0?(int)Math.ceil(elapsed*(1-ratio)/ratio/1000.0):-1;
 }
 private static long number(String v){
  try{return (long)Double.parseDouble(v);}catch(Exception e){return -1;}
 }
 static synchronized void parse(String row){
  String[] p=row.split("\\|",-1);
  if(p.length<10)return;
  int i=(int)number(p[7]),n=(int)number(p[8]);if(n<1)n=(int)number(p[9]);
  if(i>=1&&n>=1&&(item!=i||total!=Math.min(n,100)))begin(i,Math.min(n,100));
  long max=number(p[2]);if(max<1)max=number(p[3]);
  direct(Math.max(0,number(p[1])),max);
  if(ratio<0&&number(p[6])>0&&number(p[5])>0)ratio=Math.min(1,(double)number(p[5])/number(p[6]));
  if(number(p[4])>=0)remaining=(int)number(p[4]);
 }
 static synchronized JSONObject snapshot(){
  JSONObject out=new JSONObject();
  Store.put(out,"item",item);Store.put(out,"total",total);
  Store.put(out,"bytes",bytes);Store.put(out,"size",size);
  Store.put(out,"part",ratio);
  long elapsed=SystemClock.elapsedRealtime()-started;
  double completed=item-1+Math.max(0,ratio);
  int eta=remaining;
  if(total>1&&completed>0&&elapsed>600)eta=(int)Math.ceil(elapsed*(total-completed)/completed/1000.);
  if(elapsed<500||eta<0||eta>86400)eta=-1;
  Store.put(out,"eta",eta);return out;
 }
}
