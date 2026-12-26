const fs=require('fs'),path=require('path'),crypto=require('crypto');
const root=process.argv[2],app=process.argv[3],target=process.argv[4];
const pack=/\.zip$/i.test(target);
const out=pack?fs.mkdtempSync(path.join(path.dirname(target),'tape-transfer-')):target;
if(pack)process.on('exit',()=>{
 for(const f of fs.readdirSync(out))fs.unlinkSync(path.join(out,f));
 fs.rmdirSync(out);
});
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''));
const db=read(path.join(root,'library.json'));
const subdir=dir=>fs.existsSync(path.join(root,dir))?fs.readdirSync(path.join(root,dir)):[];
const lyrics=subdir('Lyrics').filter(x=>x.endsWith('.json'));
db.History={};db.Lyrics={};delete db.Pending;
for(const f of subdir('History'))if(/^\d{4}-\d\d-\d\d\.json$/.test(f))db.History[f.slice(0,-5)]=read(path.join(root,'History',f));
fs.mkdirSync(out,{recursive:true});
function put(dir,file,dest){
 if(path.basename(file)!==file)throw Error("Expected a file");
 fs.copyFileSync(path.join(dir,file),path.join(out,dest));
}
for(let s of db.Songs){
 if(!/^[a-zA-Z0-9_-]+$/.test(s.Id))throw Error("unexpected id");
 let demo=s.FileName.startsWith("Demo/"),name=s.Id+path.extname(s.FileName).toLowerCase();
 put(demo?path.join(app,"Demo"):path.join(root,"Audio"),demo?s.FileName.slice(5):s.FileName,name);
 let identity=demo||!s.Url?s.Id:s.Url;
 if(/^https?:/i.test(identity)){
  let u=new URL(identity);
  if(u.hostname.includes("youtube.com")||u.hostname==="youtu.be")identity="https://www.youtube.com/watch?v="+(u.searchParams.get('v')||u.pathname.split('/').pop());
  else if(u.hostname.includes("soundcloud.com"))identity="https://soundcloud.com"+u.pathname.replace(/\/$/,'');
  else if(u.hostname.includes('spotify.com'))identity="https://open.spotify.com/"+u.pathname.split('/').slice(-2).join('/');
  else if(u.hostname==="music.yandex.ru"&&u.pathname.includes('/track/'))identity="yandex/"+u.pathname.split('/').pop();
 }else if(!demo&&s.Url)identity=identity.toUpperCase();
 let file=crypto.createHash("sha256").update(identity).digest("hex").toUpperCase()+".json";
 if(lyrics.includes(file))db.Lyrics[s.Id]=read(path.join(root,'Lyrics',file));
 s.FileName=name;
 if(s.Image){put(path.join(root,'Covers'),s.Image,s.Id+'.jpg');s.Image=s.Id+'.jpg'}
 if(!/^https?:/.test(s.Url))s.Url="";
 if(!/^https?:/.test(s.AudioUrl))s.AudioUrl="";
}
if(db.HasWallpaper&&fs.existsSync(path.join(root,"wallpaper.jpg")))put(root,"wallpaper.jpg","wallpaper.jpg");
fs.writeFileSync(path.join(out,'library.json'),JSON.stringify(db));
if(pack){
 const dest=path.resolve(target);
 if(fs.existsSync(dest))throw Error("Archive already exists");
 const tmp=out+'.zip';
 require('child_process').execFileSync('powershell.exe',['-NoProfile','-NonInteractive','-Command',
  "$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory($env:TAPE_STAGE,$env:TAPE_ARCHIVE,[IO.Compression.CompressionLevel]::NoCompression,$false)"],
  {env:{...process.env,TAPE_STAGE:path.resolve(out),TAPE_ARCHIVE:path.resolve(tmp)}});
 fs.renameSync(tmp,dest);console.log(dest);
}
console.log('Tracks:',db.Songs.length,'  Playlists:',db.Lists.length,'  Lyrics:',Object.keys(db.Lyrics).length);
