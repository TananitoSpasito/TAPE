'use strict';
const $=q=>document.querySelector(q),$$=q=>Array.from(document.querySelectorAll(q)),main=$('main'),modal=$('#modal'),A=$('aside');
const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const paths={
music:"M9 18V5l12-2v13M9 18a3 3 0 1 1-3-3h3M21 16a3 3 0 1 1-3-3h3",disc:"M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0M5 12a7 7 0 0 1 7-7",now:"M3 10v4M7 6v12M12 2v20M17 7v10M21 10v4",text:"M4 5h16M4 10h13M4 15h16M4 20h9",more:"M4 6h4m5 0h7M4 12h9m5 0h2M4 18h2m5 0h9M8 4v4h5V4zM13 10v4h5v-4zM6 16v4h5v-4z",
queue:"M3 6h16M3 11h12M3 16h8M18 14v8M14 18h8",play:"M6 3v18l14-9z",pause:"M6 4v16h4V4zM15 4v16h4V4z",next:"M4 5l12 7-12 7zM19 5v14",back:"M20 5L8 12l12 7zM5 5v14",shuffle:"M3 5h3c5 0 7 14 12 14h3l-3-3M21 19l-3 3M3 19h3c2 0 3-2 4-4M14 9c1-2 3-4 5-4h2l-3-3M21 5l-3 3",repeat:"M3 10V7q0-2 3-2h14l-3-3M20 5l-3 3M21 14v3q0 2-3 2H4l3-3M4 19l3 3M11 11l2-1v5",
folder:"M2 6q0-2 2-2h6l2 3h10v11q0 2-2 2H4q-2 0-2-2z",link:"M10 7l3-3a5 5 0 0 1 7 7l-3 3M14 17l-3 3a5 5 0 0 1-7-7l3-3M8 16l8-8",zip:"M3 3h18v5H3zM5 8v13h14V8M10 12h4",stats:"M4 20v-8M11 20V4M18 20V9",trash:"M3 6h18M6 6l1 15h10l1-15M9 6V3h6v3M10 10v7M14 10v7",edit:"M4 16L17 3l4 4-13 13-5 1zM14 6l4 4",save:"M12 3v13l-5-5M12 16l5-5M3 17v4h18v-4",close:"M5 5l14 14M19 5L5 19",check:"M3 12l6 6L21 5",image:"M3 3h18v18H3zM3 17l6-7 5 6 3-4 4 5M16 7h.1"};
const signs={music:'[♫]',disc:'(o)',now:'|:|',text:'Aa',more:'=:=',queue:'+≡',play:'|>',pause:'||',next:'>>|',back:'|<<',shuffle:'><',repeat:'@1',folder:'[/]',link:'://',zip:'[Z]',stats:'|||',trash:'[-]',edit:'/_',save:'[+]',close:'[x]',check:'[v]',image:'[#]'};
const icon=k=>db&&db.StyleMode===2?'<span class=glyph>'+esc(signs[k]||k)+'</span>':'<svg viewBox="0 0 24 24" fill="'+(['play','pause','next','back'].includes(k)?'currentColor':'none')+'" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" stroke-linecap="round"><path d="'+paths[k]+'"/></svg>';
const btn=(a,txt,cl='')=>'<button data-a="'+esc(a)+'" class="'+cl+'">'+txt+'</button>',act=(a,i,t)=>btn(a,icon(i)+esc(t),'action');
const cmd=(a,x='')=>Tape.cmd(a,String(x)),time=t=>{t=Math.floor(+t||0);return Math.floor(t/60)+':'+String(t%60).padStart(2,'0')};
let db,st={},rev=-1,page='songs',list=-1,queue=[],filter=[],search='',sort=0,rows=[],sel,lyId,lyLines=[],highlight=-2,follow=true,plain=false,tm,editor=null,editing=false,lastId='',cache={},stale=false;
const song=id=>db.Songs.find(x=>x.Id===id),current=()=>song(st.id)||song(db.Last)||db.Songs[0];
function patch(keys){let d={};for(let k of keys.split(' '))d[k]=db[k];Tape.save(JSON.stringify(d))}
function toast(t){$('#toast').textContent=t;$('#toast').hidden=false;clearTimeout(tm);tm=setTimeout(()=>$('#toast').hidden=true,3000)}
function theme(){
 let r=document.documentElement.style,b=db.Background||'#0b0b0c',a=db.Accent||'#ff713c';
 r.setProperty('--bg',b);r.setProperty('--fg',db.Text||'#f5f2eb');r.setProperty('--ac',a);r.setProperty('--ink',parseInt(a.slice(3,5),16)>98?'#0a0b0c':'white');
 document.body.className='type'+db.StyleMode;
 $('#wall').style.opacity=1-(db.WallTransparency==null?76:db.WallTransparency)/100;
 $('#wall').style.backgroundImage=db.HasWallpaper&&db.StyleMode===0?'url(/wallpaper.jpg?r='+rev+')':'none';
}
function load(){
 db=JSON.parse(Tape.load());db.Fx=db.Fx||{};db.Kits=db.Kits||[null,null,null,null,null];db.Lyrics=db.Lyrics||{};db.StyleMode=db.StyleMode==null?1:db.StyleMode;
 db.Lists=db.Lists||[];db.Songs=db.Songs||[];cache={};theme();
}
function art(t,big=false){
 let path=t&&t.Image?'/'+encodeURIComponent(t.Image)+'?r='+rev:'';
 if(!big&&path)return path;
 if(!path&&db.StyleMode===0)return '/plain.svg';
 if(path&&db.StyleMode===0)return path;
 let key=path||'default';if(cache[key])return cache[key];
 let c=document.createElement('canvas');c.width=c.height=560;let g=c.getContext('2d');
 g.fillStyle='#0b0b0c';g.fillRect(0,0,560,560);g.fillStyle=db.Accent||'#ff713c';g.font='bold 13px monospace';
 for(let i=0;i<70;i++)for(let j=0;j<44;j++){
  let y=j*13,x=i*8,n=Math.sin(x*3+y*9)*.5+.5,h=291+55*Math.sin(i*.133)+37*Math.cos(i*.34)+19*n;
  let char=(x-286)**2+(y-217)**2<154**2?'█':n>.99?'+':'';
  if(y>=h)char='@%#*=:.  '[Math.min(8,Math.floor((y-h)/21+n*3))];
  if(y>427)char=Math.abs(i-35)<n*16&&n>.4?'-':'';
  g.fillText(char,x,y);
 }
 if(path){
  const generation=cache;let im=new Image();im.onload=()=>{if(cache!==generation)return;let b=document.createElement('canvas');b.width=70;b.height=44;let ctx=b.getContext('2d');ctx.drawImage(im,0,0,70,44);
   let d=ctx.getImageData(0,0,70,44).data;g.fillStyle='#09090a';g.fillRect(0,0,560,560);g.fillStyle=db.Accent||'#ff713c';
   for(let p=0;p<d.length;p+=4)g.fillText('  .:+*!#%@█'[Math.floor((d[p]+2*d[p+1]+d[p+2])/94)],(p/4%70)*8,Math.floor(p/280)*13+12);
   cache[key]=c.toDataURL();if($('.hero')&&current()===t&&db.StyleMode>0)$('.hero').src=cache[key];
  };im.src=path;
 }
 if(Object.keys(cache).length>5)cache={};return cache[key]=c.toDataURL();
}
function cover(t,cl='cover'){return '<img loading="lazy" class="'+cl+'" src="'+art(t,cl==='hero')+'">'}
function popup(name,body){$('article').innerHTML='<div class=bar><h2>'+esc(name)+'</h2>'+btn('close',icon('close'))+'</div>'+body;modal.hidden=false;$('article').scrollTop=0}
function close(){modal.classList.remove('preview');if(editor)saveWords();editor=null;modal.hidden=true;$('article').innerHTML=''}
function route(p){close();page=p;main.scrollTop=0;draw()}
window.goBack=function(){if(!modal.hidden){close();if(page==='lyrics')draw();return true}if(page!=='songs'||list!==-1){list=-1;route('songs');return true}return false};
function draw(){
 $('nav').innerHTML=[['songs','music','Треки'],['lists','disc','Пластинки'],['player','now','Плеер'],['lyrics','text','Текст'],['more','more','Ещё']].map(([k,i,n])=>btn('nav:'+k,icon(i)+n,k===page?'on':'')).join('');
 $('#q').innerHTML=icon('queue');$('#q').className=queue.length?'on':'';
 mini();
 if(page==='more')return more();
 if(!db.Songs.length&&page!=='lists'){
 main.innerHTML='<div class=welcome>'+cover(null)+'<div class=sep>TAPE   //   ANDROID</div><h1>Твоя музыка</h1><p class=sub>YouTube · SoundCloud · Spotify<br>или файлы с телефона.</p></div>'+btn('url',icon('link')+'　Загрузить по ссылке','accent btn')+btn('files',icon('folder')+'　Выбрать музыку','soft btn')+btn('restore','Восстановить из ZIP','btn');return}
 if(page==='lists')return albums();if(page==='lyrics')return lyrics();if(page==='player')return player();
 let title=list===-2?'Очередь':list===-3?'Подборка':list<0?'Медиатека':db.Lists[list].Name;
 main.innerHTML='<div class=bar><h1 class=ellipsis>'+esc(title)+'</h1>'+btn('sort','↕ '+['Порядок','Жанр','Название','Платформа','Новые'][sort],'soft')+'</div><input id=search type=search placeholder="Поиск по песням, жанрам и платформам" value="'+esc(search)+'"><div class=bar style="margin:10px 0 3px"><span class=tiny id=total></span><div>'+btn('filter','Фильтр',list===-3?'on':'')+(list===-2?btn('clearq','Очистить'):list>=0?btn('delList',icon('trash')):btn("newList","＋ Список"))+'</div></div><div id=rows></div>';tracks();
}
function getRows(){
 let all=db.Songs;
 if(list!==-1){
 let ids=list===-2?queue:list===-3?[...new Set(filter.flatMap(i=>db.Lists[i]?db.Lists[i].Ids:[]))]:db.Lists[list].Ids;
 all=ids.map(song).filter(Boolean)}
 let a=all.filter(t=>[t.Title,t.Artist,t.Source,t.Genre,t.AudioUrl].join(' ').toLowerCase().includes(search.trim().toLowerCase()));
 if(sort===4)a.reverse();else if(sort){let f=['','Genre','Title','Source'][sort];a.sort((x,y)=>(x[f]||'яяяя').localeCompare(y[f]||'яяяя'))}return a;
}
function tracks(){
 rows=getRows();$('#total').textContent='ТРЕКОВ  '+rows.length+'  /  '+time(rows.reduce((s,t)=>s+t.Length,0));
 $('#rows').innerHTML=rows.map((t,i)=>'<div class=item data-a="song:'+i+'">'+cover(t)+'<div class=grow><strong class="ellipsis '+(current()===t?'on':'')+'">'+esc(t.Title)+'</strong><small>'+esc([t.Artist,t.Source,t.Genre].filter(Boolean).join(' · '))+'</small></div><span class=index>'+time(t.Length)+'</span>'+btn('info:'+i,'•••')+'</div>').join('')||'<p class=sub>Нет треков. Добавь их через меню ••• в медиатеке.</p>';
}
function mini(){
 let t=current();A.hidden=!t||page==='player';if(A.hidden)return;
 A.innerHTML='<div class=meter></div><div class=mini data-a="nav:player">'+cover(t)+'<div class=grow><strong class=ellipsis>'+esc(t.Title)+'</strong><small>'+esc(t.Artist||t.Source)+'</small></div>'+btn('toggle',icon(st.playing?'pause':'play'),'accent')+btn('next',icon('next'))+'</div>'
}
function albums(){
 main.innerHTML='<div class=bar><h1>Плейлисты</h1>'+btn('newList','＋ Создать','accent')+'</div><div class=bar>'+btn('filter','Выбрать несколько','soft')+btn('queue','Очередь · '+queue.length)+'</div><div class=shelf>'+db.Lists.map((m,i)=>'<div class=tile data-a="album:'+i+'"><div class=sleeve>'+cover(m.Ids.map(song).find(t=>t&&t.Image))+'</div><h3 class=ellipsis>'+esc(m.Name)+'</h3><div class=bar style="margin:0"><small>'+m.Ids.length+' тр.</small>'+btn('albumPlay:'+i,icon('play'),'on')+'</div></div>').join('')+'</div>';
}
function range(id,v,min,max,step=1){return '<input type=range id="'+id+'" min="'+min+'" max="'+max+'" step="'+step+'" value="'+v+'" style="--v:'+100*(v-min)/(max-min)+'%">'}
function player(){
 let t=current();if(!t)return;
 main.innerHTML='<div class=now>'+cover(t,'hero')+'<div class=row><div class=grow><h2 class=ellipsis>'+esc(t.Title)+'</h2><small>'+esc(t.Artist||'Без исполнителя')+'</small></div>'+btn('nowInfo','•••','soft')+'</div><div class="on ellipsis">'+esc(t.Source+(t.Genre?' / '+t.Genre:''))+'</div>'+range('seek',st.pos||0,0,st.duration||t.Length*1000||1)+'<div class=clock><em id=elapsed>'+time(st.pos/1000)+'</em><span>'+time(st.duration/1000||t.Length)+'</span></div><div class=controls>'+['shuffle','back','toggle','next','repeat'].map(k=>btn(k,icon(k==='toggle'?(st.playing?'pause':'play'):k),k==='toggle'?'big accent':st[k]?'on':'')).join('')+'</div><div class=row><small>VOL</small>'+range('vol',Math.round((db.Volume==null?1:db.Volume)*100),0,100)+btn('fx','FX','soft')+'</div></div>'
}
function play(t,arr){if(!t)return;db.Last=t.Id;cmd('play',JSON.stringify({id:t.Id,ids:arr.map(s=>s.Id)}))}
function toggle(){let t=current();if(st.ready)cmd('toggle');else if(t){let a=getRows();play(t,a.includes(t)?a:db.Songs)}}
function more(){
 main.innerHTML='<h1>Настройки</h1><div class=sep>ПЛЕЕР</div>'+act('fx','more','Эффекты и 5 наборов')+act('theme','image','Оформление и ASCII')+act('stats','stats','Статистика')+act('notify','now','Уведомления плеера')+'<div class=sep>МЕДИАТЕКА</div>'+act('files','folder','Добавить с телефона')+act('url','link','Загрузки и ссылки')+act('restore','zip','Импорт архива TAPE')+act('backup','save','Сохранить резервную копию')+'<p class=sub style="margin-top:20px">TAPE 4.3  /  Android<br>Треки и тексты хранятся на устройстве.</p>';
}
function showInfo(t){
 sel=t;popup(t.Title,'<p class=sub>'+esc([t.Artist,t.Genre,t.Source].filter(Boolean).join(' · '))+'</p>'+act('playNow','play','Воспроизвести')+act('enqueue','queue','В очередь')+act('put','disc','В плейлист')+act('edit','edit','Изменить данные')+act('wordSong','text','Текст песни')+(t.Url?act('source','link','Открыть источник'):'')+(t.AudioUrl?act('sourceAudio','link','Источник аудио'):'')+(list>=0||list===-2?act('unlink','trash','Убрать из списка'):'')+act('remove','trash','Убрать из медиатеки'))
}
function form(title,fields,action,label='Сохранить'){
 popup(title,fields.map(([l,v],i)=>'<label>'+esc(l)+'<input maxlength=4000 id="field'+i+'" value="'+esc(v||'')+'"></label>').join('')+btn(action,label,'btn accent'));
}
function confirmBox(action,text){popup('Подтвердить','<p>'+esc(text)+'</p>'+btn(action,'Подтвердить','btn accent')+btn('close','Отмена','btn soft'))}
function themeBox(){
 popup('Оформление','<div class=sep>ASCII</div><div class=row>'+[0,1,2].map(i=>btn('ascii:'+i,i*50+'%','grow '+(db.StyleMode===i?'accent':'soft'))).join('')+'</div><p class=sub>'+['Обычные обложки и обои','Символьная обложка и панели','Терминал · текстовые кнопки и рамки'][db.StyleMode]+'</p><div class=sep>ПАЛИТРА</div><div class=row>'+colors.map((c,i)=>'<button class=swatch data-a="color:'+i+'" style="background:'+c[1]+'"></button>').join('')+'</div><div class=row>'+['Background','Text','Accent'].map((k,i)=>'<label>'+['Фон','Текст','Акцент'][i]+'<input style="height:54px" type=color id="c'+i+'" value="'+esc(db[k]||colors[0][[0,2,1][i]])+'"></label>').join('')+'</div>'+btn('custom','Применить цвета','btn soft')+(db.StyleMode===0?act('wall','image','Выбрать обои')+(db.HasWallpaper?'<div class=bar>Прозрачность обоев <em id=wallVal>'+(db.WallTransparency==null?76:db.WallTransparency)+'%</em></div>'+range('wallOpacity',db.WallTransparency==null?76:db.WallTransparency,0,100)+act('noWall','trash','Убрать обои'):''):'')+btn('close','Готово','btn accent'))
}
const colors=[['#0b0b0c','#ff713c','#f5f2eb'],['#03120c','#54ec89','#c6f5d6'],['#08111d','#69cfff','#e2f4fd'],['#130f20','#c6a0ff','#f2e8ff'],['#1b0a13','#ff5686','#fff1f4'],['#f6f3eb','#284cc4','#222426']];
const knobs=[['Speed','Скорость',.5,2,.05,1],['Compress','Компрессор'],['Reverb','Реверберация'],['Chorus','Хорус'],['Delay','Дилей'],['DelayMs','Задержка, мс',40,950,10,280],['Phone','Телефон'],['Crush','Биткрашер'],['FadeIn','Fade in, с',0,20,.5],['FadeOut','Fade out, с',0,20,.5],['Drive','Сатурация']];
function fx(){
 let f=db.Fx;f.Eq=f.Eq||[0,0,0,0,0];
 let slide=(k,name,min=0,max=1,step=.01,def=0)=>{
 let v=typeof k==='number'?f.Eq[k]:(f[k]==null?def:f[k]);
 return '<div class=eq><label>'+name+'<em id="v'+k+'">'+v+'</em></label>'+range('fx'+k,v,min,max,step)+'</div>'};
 popup('Эффекты','<div class=row>'+btn('bypass',f.Bypass?'Включить FX':'Отключить FX','grow soft')+btn('toggle',icon(st.playing?'pause':'play'),'accent')+btn('resetFx','Сброс','soft')+'</div><div class=sep>НАБОРЫ</div><div class=row>'+[0,1,2,3,4].map(i=>btn('kit:'+i,'0'+(i+1),'grow soft '+(db.Kits[i]?'on':''))).join('')+'</div>'+knobs.map(k=>slide(...k)).join('')+'<div class=sep>ЭКВАЛАЙЗЕР / дБ</div>'+['80 Гц','250 Гц','1 кГц','4 кГц','12 кГц'].map((name,i)=>slide(i,name,-12,12,.5)).join('')+btn('close','Готово','btn accent'))
}
function dateKey(d){return [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-')}
function stats(a='',b=''){
 let h=JSON.parse(Tape.load()).History||{},top={},sec=0,num=0;
 for(let day of Object.keys(h)){if(day<a||b&&day>b)continue;for(let k of Object.keys(h[day])){
 let v=h[day][k];if(!top[k])top[k]={name:v.Title,s:0};top[k].s+=v.Seconds||0;sec+=v.Seconds||0;num+=v.Plays||0;}}
 let ranked=Object.values(top).sort((x,y)=>y.s-x.s);
 popup('Статистика','<div class=row>'+btn('days:0','Всё время','soft grow')+btn('days:7','Неделя','soft grow')+btn('days:30','30 дней','soft grow')+'</div><div class=row><input type=date id=start value="'+a+'"><input type=date id=end value="'+b+'">'+btn('dates','→','soft')+'</div><div class=sep>ВРЕМЯ ПРОСЛУШИВАНИЯ</div><h1>'+Math.floor(sec/3600)+' ч '+Math.floor(sec/60%60)+' мин '+Math.floor(sec%60)+' с</h1><p class=sub>Запусков: '+num+' · Треков: '+ranked.length+'</p><div class=sep>ТОП ПО ВРЕМЕНИ</div>'+ranked.slice(0,10).map(r=>'<div class=bar><div class=ellipsis>'+esc(r.name)+'</div><em>'+time(r.s)+'</em></div><div class=meter style="margin-bottom:14px;width:'+100*r.s/Math.max(1,ranked[0].s)+'%"></div>').join(''));
}
function words(){return db.Lyrics[lyId]||(db.Lyrics[lyId]={Body:'',Offset:0})}
function lyrics(){
 let t=current();if(!t)return;lyId=t.Id;highlight=-2;follow=true;lyLines=[];
 let body=words().Body||'',lines=body.split(/\r?\n/),reg=/\[(\d+):(\d{1,2}(?:[.,]\d+)?)\]/g;
 let delay=Number((body.match(/\[offset:\s*([+-]?\d+)\]/i)||[])[1]||0);
 for(let l of lines){let m;while((m=reg.exec(l)))lyLines.push({at:m[1]*60000+1000*parseFloat(m[2].replace(',','.'))-delay,text:l.replace(reg2(),'').trim()});}
 lyLines.sort((a,b)=>a.at-b.at);
 main.innerHTML='<div class=bar><h2 class=ellipsis>'+esc(t.Title)+'</h2>'+btn('wordEdit',icon('edit'),'soft')+'</div><div class=scroll>'+btn('wordFind','Найти текст','soft')+btn('wordEdit','Редактор','soft')+(lyLines.length?btn('plain',plain?'Караоке':'Статично','soft')+btn('offset:-1','−','soft')+btn('offset:0',(words().Offset||0)+' с','soft')+btn('offset:1','+','soft'):'')+'</div><div class=sep>'+esc(words().Source||t.Artist)+'</div>'+
 (!body?'<p class=sub>Вставь слова песни в редактор или найди их через LRCLIB.</p>'+btn('wordEdit','＋ Добавить текст','btn accent'):lyLines.length&&!plain?lyLines.map((r,i)=>'<div class=line data-a="line:'+i+'">'+esc(r.text||'···')+'</div>').join('')+'<div style="height:25vh"></div>':'<div class=plain>'+esc(body.replace(reg2(),''))+'</div>');
}
function reg2(){return /\[\d+:\d{1,2}(?:[.,]\d+)?\]/g}
function editWords(id){
 lyId=id;editor=id;popup(song(id).Title,'<p class=sub>Вставь слова или текст LRC. Изменения сохраняются автоматически.</p><textarea id=draft placeholder="Текст песни…">'+esc(words().Body)+'</textarea><div class=row>'+btn('stamp','＋ Время строки','grow soft')+btn('toggle',icon(st.playing?'pause':'play'),'soft')+btn('finish','Готово','accent')+'</div>');
}
function saveWords(){
 if(!editor||!$('#draft'))return;
 let body=$('#draft').value;
 if(body.trim()&&body!==db.Lyrics[editor].Body){db.Lyrics[editor]={Body:body,Source:'Вручную',Offset:0};patch('Lyrics')}
}
let offered;
window.offer=(id,text)=>{if(!song(id)||editor)return;offered={id,text};popup('Найдено в LRCLIB','<p class=sub>'+esc(song(id).Title)+'</p><div class=plain style="max-height:34vh;overflow:auto">'+esc(text)+'</div>'+btn('useWords','Сохранить вместо текущего текста','btn accent'))};
function animate(){
 if(page==='lyrics'&&!plain&&lyLines.length&&!editor){
 let i=-1;while(i+1<lyLines.length&&lyLines[i+1].at+(words().Offset||0)*1000<=st.pos)i++;
 if(i!==highlight){let lines=$$('.line');lines.forEach((l,j)=>l.classList.toggle('on',j===i));if(lines[i]&&follow)main.scrollTo({top:main.scrollTop+lines[i].getBoundingClientRect().top-main.getBoundingClientRect().top-main.clientHeight*.33,behavior:'smooth'});highlight=i}
 }
 let total=st.duration||((current()||{}).Length||1)*1000, pct=100*(st.pos||0)/total;
 if($('.meter')&&$('aside .meter'))$('aside .meter').style.width=Math.min(100,pct)+'%';
 if($('#seek')&&!editing){$('#seek').max=total;$('#seek').value=st.pos||0;$('#seek').style.setProperty('--v',pct+'%');$('#elapsed').textContent=time(st.pos/1000)}
}
function links(value=''){
 db.Links=db.Links||[];
 popup('Загрузки', (st.progress?'<p class=on id=dlstate>'+esc(st.progress)+'</p>'+btn('cancelDL','Остановить','soft btn'):'')+
 '<label>Трек, плейлист или список ссылок<textarea id=urls style="height:108px" placeholder="YouTube, SoundCloud, Spotify, HTTPS" maxlength=60000></textarea></label>'+
 '<label>Плейлист · необязательно<input id=group maxlength=70 placeholder="Название нового плейлиста"></label>'+
 '<p class=sub>YouTube и SoundCloud · до 100 доступных записей. Spotify · подбор по названию, исполнителю и длительности. Возможны другие версии. Загружай только записи, которые тебе разрешено сохранять.</p><label class=row><input type=checkbox id=altSource style="width:22px;height:22px;flex:none">Искать аудио для Spotify на YouTube и SoundCloud</label>'+
 btn('download','Загрузить','accent btn')+act('files','folder','Выбрать аудио на телефоне')+
 (db.PendingTracks&&db.PendingTracks.length?'<div class=sep>SPOTIFY · ВЫБРАТЬ ИЛИ ПОВТОРИТЬ</div>':'')+(db.PendingTracks||[]).map((w,i)=>btn('retrySite:'+i,esc('↻ '+w.artist+' — '+w.title),'soft btn ellipsis')).join('')+(db.Links.length?'<div class=sep>ЗАКЛАДКИ</div>':'')+db.Links.map((u,i)=>'<div class=row>'+btn('retryLink:'+i,icon('link'))+btn('openLink:'+i,esc(u.replace(/^https:\/\//,'')),'grow ellipsis soft')+btn('dropLink:'+i,icon('trash'))+'</div>').join(''));
 $('#urls').value=value;
}
function fetchLinks(){
 let data=$('#urls').value.split(/\r?\n/).filter(x=>!x.trim().startsWith('#')).join('\n');
 let urls=[...new Set(data.match(/https:\/\/[^\s<>"']+/g)||[])],files=[];
 if(!urls.length||urls.length>100)return toast('Укажи от 1 до 100 ссылок HTTPS');
 for(let link of urls){
  let u;try{u=new URL(link)}catch(e){return toast('Проверь адрес')}
  if(u.username||u.password)return toast('Ссылки с паролем не поддерживаются');
  files.push(link)
 }

 if(files.length){Tape.download(JSON.stringify(files),$('#group').value.trim(),$('#altSource').checked);close()}else links()
}

let pickedTrack=null;
function pickRecording(w){
 if(!w||!w.options||!w.options.length)return;
 pickedTrack=w;
 popup("Выбери запись","<h3>"+esc(w.title)+"</h3><p class=sub>"+esc(w.artist)+" · "+time(w.seconds)+" · Spotify</p><p class=sub>Источник аудио указан под названием. Нажми на запись для загрузки.</p>"+w.options.map((o,i)=>btn("chooseRecording:"+i,"<span>"+esc(o.title)+"<small>"+esc(o.source+" · "+o.artist)+" · "+time(o.duration)+"</small></span>","recording")).join("")+btn("refreshRecording","Повторить поиск","btn soft"));
}
function showProgress(st){
 let m=st.meter,panel=$('#transfer'),out=$('#transferInfo');
 panel.disabled=!!st.repair;
 if(st.repair){panel.hidden=false;out.textContent='Проверка длительности · '+st.repair+' / '+st.count;panel.classList.remove('waiting');$('#transfer b').style.width=(100*st.repair/st.count)+'%';return}
 panel.hidden=!m;if(!m){out.textContent='';return}
 let total=Math.max(1,m.total),n=Math.max(1,m.item),part=m.part;
 let mb=b=>(b/1048576).toFixed(1)+' МБ';
 let count=total>1?n+' / '+total+' · ':'';
 let amount=m.bytes?mb(m.bytes)+(m.size>0?' из '+mb(m.size):''):st.progress||'Подключение…';
 let eta=m.eta>0?'≈ '+time(m.eta):m.part>=1?'Запись…':'Считаю…';
 out.textContent=count+(part>=0?Math.floor(part*100)+'% · ':'')+amount+' · '+eta;
 panel.classList.toggle('waiting',part<0&&total===1);
 $('#transfer b').style.width=(part<0&&total===1?30:Math.min(100,100*(n-1+Math.max(0,part))/total))+'%';
}

function pulse(){
 let old=st;st=JSON.parse(Tape.status());
 showProgress(st);if(st.msg)toast(st.msg);if(st.busy!==old.busy)$('header strong').innerHTML=st.busy?'TAPE <em>···</em>':'TAPE <em>//</em>';
 if(st.rev!==rev&&!editor){let init=rev<0;rev=st.rev;load();if(!init&&!st.progress){list=-1;queue=[];filter=[];search='';page='songs';close()}draw()}
 else if(old.id!==st.id){if(st.id)db.Last=st.id;mini();if(page==='lyrics'||page==='player')draw();if(page==='songs'&&$('#rows'))tracks()}
 else if(st.playing!==old.playing||st.shuffle!==old.shuffle||st.repeat!==old.repeat){
 $$('[data-a="toggle"]').forEach(b=>b.innerHTML=icon(st.playing?'pause':'play'));for(let k of ['shuffle','repeat'])if($('[data-a="'+k+'"]'))$('[data-a="'+k+'"]').classList.toggle('on',!!st[k]);
 }
 if(st.choice){load();pickRecording((db.PendingTracks||[]).find(w=>w.url===st.choice))}if(st.shared)links(st.shared);if(st.progress){$('header strong').textContent='TAPE ↓';$('header strong').dataset.a='url'}else delete $('header strong').dataset.a;if($('#dlstate'))$('#dlstate').textContent=(st.progress||'')+' '+$('#transferInfo').textContent;
 animate()
}
function go(a){
 let [k,arg]=a.split(':'),i=+arg;
 switch(k){
 case 'nav':if(arg==='songs'){list=-1;search=''}route(arg);break;
 case 'close':close();if(page==='lyrics')lyrics();break;
 case 'add':popup('Добавить',act('files','folder','Выбрать музыку')+act('url','link','Загрузки и ссылки')+act('restore','zip','Импорт ZIP')+act('newList','disc','Создать плейлист'));break;
 case 'url':links();break;
 case 'download':fetchLinks();break;
 case 'cancelDL':Tape.cancelDownload();close();break;
 case 'retryLink':links(db.Links[i]);break;
 case 'chooseRecording':Tape.choose(pickedTrack.url,i);close();break;
 case 'refreshRecording':links(pickedTrack.url);$('#altSource').checked=true;break;
 case 'retrySite':if(db.PendingTracks[i].options){pickRecording(db.PendingTracks[i]);break}links(db.PendingTracks[i].url);$('#altSource').checked=true;break;
 case 'openLink':cmd('open',db.Links[i]);break;
 case 'dropLink':db.Links.splice(i,1);patch('Links');links();break;
 case 'files':case 'restore':case 'wall':case 'backup':close();cmd('pick',({restore:1,files:2,wall:3,backup:4})[k]);break;
 case 'notify':cmd(k);break;
 case 'song':play(rows[i],rows);break;
 case 'info':showInfo(rows[i]);break;
 case 'nowInfo':showInfo(current());break;
 case 'playNow':close();play(sel,getRows().includes(sel)?getRows():db.Songs);break;
 case 'toggle':toggle();break;
 case 'next':case 'back':if(st.ready)cmd(k);else{let a=getRows();play(a[k==='next'?0:a.length-1],a)}break;
 case 'shuffle':case 'repeat':cmd(k);break;
 case 'source':case 'sourceAudio':cmd('open',k==='source'?sel.Url:sel.AudioUrl);break;
 case 'sort':popup('Сортировка',['По порядку','По жанру','По названию','По платформе','Сначала новые'].map((t,i)=>btn('sortBy:'+i,t,'action')).join(''));break;
 case 'sortBy':sort=i;route('songs');break;
 case 'queue':list=-2;sort=0;search='';route('songs');break;
 case 'enqueue':if(!queue.includes(sel.Id))queue.push(sel.Id);close();draw();toast('В очереди: '+queue.length);break;
 case 'clearq':queue=[];draw();break;
 case 'filter':popup('Выбор плейлистов',db.Lists.map((m,i)=>'<label class=action><input type=checkbox style="width:auto;margin-right:12px" value="'+i+'" '+(filter.includes(i)?'checked':'')+'>'+esc(m.Name)+'</label>').join('')+btn('applyFilter','Показать выбранные','btn accent')+btn('unfilter','Выключить фильтр','btn soft'));break;
 case 'applyFilter':filter=$$('article input:checked').map(e=>+e.value);list=filter.length?-3:-1;sort=0;search='';route('songs');break;
 case 'unfilter':list=-1;route('songs');break;
 case 'album':case 'albumPlay':list=i;search='';sort=0;route('songs');if(k==='albumPlay')play(rows[0],rows);break;
 case 'delList':confirmBox('dropList','Удалить плейлист? Все песни останутся в медиатеке.');break;
 case 'dropList':db.Lists.splice(list,1);filter=[];list=-1;patch('Lists');route('lists');break;
 case 'newList':case 'newWith':form('Новый плейлист',[['Название','']],k==='newList'?'make':'makeWith');break;
 case 'make':case 'makeWith':{let name=$('#field0').value.trim();if(!name||db.Lists.some(p=>p.Name===name))return toast('Введите новое название');db.Lists.push({Name:name,Ids:k==='makeWith'?[sel.Id]:[]});patch('Lists');route('lists');break}
 case 'put':popup('В плейлист',btn('newWith','＋ Новый плейлист','btn accent')+db.Lists.map((p,i)=>btn('into:'+i,esc(p.Name),'action')).join(''));break;
 case 'into':if(!db.Lists[i].Ids.includes(sel.Id))db.Lists[i].Ids.push(sel.Id);patch('Lists');close();toast('Добавлено');break;
 case 'unlink':if(list===-2)queue=queue.filter(x=>x!==sel.Id);else if(list>=0)db.Lists[list].Ids=db.Lists[list].Ids.filter(x=>x!==sel.Id);patch('Lists');route('songs');break;
 case 'remove':confirmBox('removeYes','Убрать трек из медиатеки и всех списков?');break;
 case 'removeYes':if(st.ready)cmd('stop');queue=queue.filter(x=>x!==sel.Id);db.Songs=db.Songs.filter(t=>t!==sel);db.Lists.forEach(p=>p.Ids=p.Ids.filter(x=>x!==sel.Id));patch('Songs Lists');route('songs');break;
 case 'edit':form('О треке',[['Название',sel.Title],['Исполнитель',sel.Artist],['Жанр',sel.Genre]],'metadata');break;
 case 'metadata':sel.Title=$('#field0').value.trim()||sel.Title;sel.Artist=$('#field1').value;sel.Genre=$('#field2').value;patch('Songs');close();draw();break;
 case 'theme':themeBox();break;
 case 'color':case 'custom':case 'ascii':case 'noWall':
 if(k==='color')[db.Background,db.Accent,db.Text]=colors[i];
 else if(k==='custom'){db.Background=$('#c0').value;db.Text=$('#c1').value;db.Accent=$('#c2').value;}
 else if(k==='ascii')db.StyleMode=i;else db.HasWallpaper=false;
 patch('Background Accent Text StyleMode HasWallpaper');cache={};theme();draw();themeBox();break;
 case 'fx':fx();break;
 case 'kit':popup('Набор 0'+(i+1),(db.Kits[i]?btn('recall:'+i,'Загрузить','btn accent'):'')+btn('store:'+i,db.Kits[i]?'Перезаписать набор':'Сохранить набор','btn soft'));break;
 case 'store':db.Kits[i]=JSON.parse(JSON.stringify(db.Fx));patch('Kits');fx();break;
 case 'bypass':case 'resetFx':case 'recall':
 if(k==='bypass')db.Fx.Bypass=!db.Fx.Bypass;else db.Fx=k==='recall'?JSON.parse(JSON.stringify(db.Kits[i])):{};patch('Fx');fx();break;
 case 'stats':stats();break;
 case 'dates':stats($('#start').value,$('#end').value);break;
 case 'days':{let d=new Date();d.setDate(d.getDate()-i+1);stats(i?dateKey(d):'',dateKey(new Date()));break}
 case 'wordSong':if(sel!==current())play(sel,db.Songs);route('lyrics');break;
 case 'wordEdit':editWords(current().Id);break;
 case 'finish':close();lyrics();break;
 case 'wordFind':toast('Поиск по названию и исполнителю…');Tape.findWords(lyId);break;
 case 'useWords':db.Lyrics[offered.id]={Body:offered.text,Source:'LRCLIB',Offset:0};patch('Lyrics');close();if(page==='lyrics')lyrics();break;
 case 'stamp':{if(editor!==st.id||!st.ready)return toast('Запусти эту песню');let e=$('#draft'),p=e.value.lastIndexOf('\n',e.selectionStart-1)+1,ms=st.pos;
 let t='['+String(Math.floor(ms/60000)).padStart(2,'0')+':'+((ms%60000)/1000).toFixed(2).padStart(5,'0')+']';
 e.value=e.value.slice(0,p)+t+e.value.slice(p).replace(/^\[\d+:\d+(?:\.\d+)?\]/,'');let n=e.value.indexOf('\n',p);e.selectionStart=e.selectionEnd=n<0?e.value.length:n+1;saveWords();break}
 case 'offset':words().Offset=i?Math.round(((words().Offset||0)+.25*i)*4)/4:0;patch('Lyrics');lyrics();break;
 case 'plain':plain=!plain;lyrics();break;
 case 'line':cmd('seek',Math.round(lyLines[i].at+(words().Offset||0)*1000));follow=true;highlight=-2;break;
 }
}
document.addEventListener('click',e=>{let b=e.target.closest('[data-a]');if(b)go(b.dataset.a);else if(e.target===modal)go('close')});
document.addEventListener('input',e=>{
 let t=e.target,id=t.id;
 if(id==='draft'){clearTimeout(window.draftTimer);window.draftTimer=setTimeout(saveWords,380);return}
 if(id==='search'){search=t.value;tracks();return}
 if(t.type!=='range')return;
 let v=+t.value;t.style.setProperty('--v',100*(v-t.min)/(t.max-t.min)+'%');
 if(id==='wallOpacity'){db.WallTransparency=v;$('#wall').style.opacity=1-v/100;$('#wallVal').textContent=v+'%';modal.classList.add('preview');return}
 if(id==='seek'){editing=true;$('#elapsed').textContent=time(v/1000)}
 else if(id==='vol'){db.Volume=v/100;cmd('volume',String(db.Volume))}
 else if(id.startsWith('fx')){
  let key=id.substring(2);$('#v'+key).textContent=v;
  if(!isNaN(+key)){db.Fx.Eq[+key]=v;db.Fx.Disabled=(db.Fx.Disabled||0)&~2048}
  else{db.Fx[key]=v;db.Fx.Disabled=(db.Fx.Disabled||0)&~(1<<knobs.findIndex(a=>a[0]===key))}
  cmd('fx',JSON.stringify(db.Fx))
 }
});
document.addEventListener('change',e=>{if(e.target.id==='wallOpacity'){modal.classList.remove('preview');patch('WallTransparency')}else if(e.target.id==='seek'){cmd('seek',e.target.value);editing=false}else if(e.target.id==='vol')patch('Volume');else if(e.target.id.startsWith('fx'))patch('Fx')});
document.addEventListener('touchend',()=>setTimeout(()=>editing=false,100));
main.addEventListener('touchmove',()=>{if(page==='lyrics')follow=false},{passive:true});
document.addEventListener('visibilitychange',()=>{if(editor)saveWords()});
pulse();setInterval(()=>{if(!document.hidden)pulse()},320);

