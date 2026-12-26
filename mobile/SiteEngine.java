package app.tape.mobile;
import java.io.*;
import java.util.*;
import java.util.zip.*;
import java.util.concurrent.*;
import android.content.Context;
import org.json.*;
import java.net.*;

final class SiteEngine {
 final Downloads job;
 final File nativeDir,home,scratch;
 SiteEngine(Downloads service){
  job=service;
  nativeDir=new File(job.getApplicationInfo().nativeLibraryDir);
  home=new File(job.getNoBackupFilesDir(),"runtime-0181-261212b");
  scratch=new File(job.getCacheDir(),"fetch");
 }
 static void clear(File dir){
  File[] list=dir.listFiles();if(list!=null)for(File f:list)if(f.isFile())f.delete();
 }
 void prepare()throws Exception{
  home.mkdirs();scratch.mkdirs();clear(scratch);
  File ok=new File(home,"ready");if(ok.exists())return;
  try(ZipInputStream in=new ZipInputStream(new BufferedInputStream(new FileInputStream(new File(nativeDir,"libpython.zip.so"))))){
   ZipEntry e;while((e=in.getNextEntry())!=null){
    File dest=new File(home,e.getName());
    if(!dest.getCanonicalPath().startsWith(home.getCanonicalPath()+"/"))throw new IOException();
    if(e.isDirectory()){dest.mkdirs();continue;}
    dest.getParentFile().mkdirs();
    try(FileOutputStream out=new FileOutputStream(dest)){Store.copy(in,out,150000000);}
   }
  }
  try(InputStream in=job.getAssets().open("yt-dlp");FileOutputStream out=new FileOutputStream(new File(home,"yt-dlp"))){Store.copy(in,out,15000000);}
  File[] libs=new File(home,"usr/lib").listFiles();
  if(libs!=null)for(File f:libs)if(f.isFile()&&f.length()<128&&f.getName().contains(".so")){
   String target=new String(java.nio.file.Files.readAllBytes(f.toPath()),"UTF-8");
   if(target.matches("lib[.a-zA-Z0-9_-]+")&&!target.equals(f.getName())&&f.delete())android.system.Os.symlink(target,f.getPath());
  }
  ok.createNewFile();
 }
 interface Result{void accept(JSONObject d)throws Exception;}
 void run(List<String> args,Result sink)throws Exception{
  for(int n=0;n<3&&!job.cancelled;n++){
   try{once(args,sink);return;}catch(IOException failure){
    if(n==2||!"Ошибка соединения с площадкой".equals(failure.getMessage()))throw failure;
    job.report("Повтор "+(n+1)+" / 2");Thread.sleep((n+1)*900);
   }
  }
 }
 private void once(List<String> args,Result sink)throws Exception{
  prepare();if(job.cancelled)return;
  List<String> argv=new ArrayList<>(Arrays.asList(new File(nativeDir,"libpython.so").getPath(),"-B",new File(home,"yt-dlp").getPath(),
   "--ignore-config","--no-plugin-dirs","--no-cache-dir","--progress","--newline","--progress-delta","0.3","--progress-template","download:TAPE|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.eta)s|%(progress.fragment_index)s|%(progress.fragment_count)s|%(info.playlist_index)s|%(info.playlist_count)s|%(info.n_entries)s","--no-warnings","--no-colors","--socket-timeout","15","--retries","1","--fragment-retries","1","--extractor-retries","1","--js-runtimes","quickjs:"+new File(nativeDir,"libqjs.so")));
  argv.addAll(args);
  ProcessBuilder pb=new ProcessBuilder(argv).directory(scratch).redirectErrorStream(true);
  Map<String,String> env=pb.environment();env.put("LD_LIBRARY_PATH",home+"/usr/lib:"+nativeDir);
  env.put("SSL_CERT_FILE",home+"/usr/etc/tls/cert.pem");env.put("PYTHONHOME",home+"/usr");
  env.put("HOME",home.toString());env.put("PYTHONUNBUFFERED","1");env.put("TMPDIR",job.getCacheDir().getPath());
  Process p=pb.start();job.process=p;
  ScheduledExecutorService timer=Executors.newSingleThreadScheduledExecutor();
  timer.schedule(()->p.destroyForcibly(),15,TimeUnit.MINUTES);
  int count=0;String reason="Нет доступного аудио";
  try(BufferedReader in=new BufferedReader(new InputStreamReader(p.getInputStream(),"UTF-8"))){
   String line;
   while(!job.cancelled&&(line=in.readLine())!=null){
    if(line.startsWith("TAPE|")){TransferMeter.parse(line);continue;}
    if(line.startsWith("{")){sink.accept(new JSONObject(line));count++;}
    else if(line.contains("Unable to extract client id")||line.contains("record layer failure")||line.contains("timed out")||line.contains("Unable to download webpage"))reason="Ошибка соединения с площадкой";
    else if(line.contains("Sign in")||line.contains("login"))reason="Площадка требует вход";
    else if(line.contains("not available")||line.contains("Private"))reason="Запись недоступна";
    else if(line.contains("Unsupported URL"))reason="Нужна ссылка на трек или плейлист";
    else if(line.contains("Unable to download")||line.contains("HTTP Error"))reason="Площадка не ответила или ограничила доступ";
   }
   if(!job.cancelled&&count==0&&p.waitFor()!=0)throw new IOException(reason);
  }finally{timer.shutdownNow();job.process=null;p.destroyForcibly();clear(scratch);}
 }
}
