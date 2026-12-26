using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class Tape {
    string day;
    Dictionary<string,Stat> today;
    double unsaved;
    void Flush(){
        if(unsaved>0&&today!=null){Lib.Save(Path.Combine(statsDir,day+".json"),today);unsaved=0;}
    }
    void Tick(){
        if(!playing||!opened||player==null||current==null)return;
        double pos=player.Position.TotalSeconds,delta=pos-lastPosition;lastPosition=pos;
        internalChange=true;seek.Value=pos;internalChange=false;Txt("Elapsed").Text=Lib.Time(pos);
        if(delta<=0||delta>4)return;
        if(!db.Fx.Bypass&&!db.Fx.Off(0))delta/=db.Fx.Speed;
        string d=DateTime.Today.ToString("yyyy-MM-dd");
        if(day!=d){Flush();day=d;today=Lib.Read<Dictionary<string,Stat>>(Path.Combine(statsDir,day+".json"));}
        Stat s;
        if(!today.TryGetValue(current.Id,out s)){
            s=new Stat{Id=current.Id,Title=current.Title,Artist=current.Artist,Source=current.Source,Genre=current.Genre};today.Add(current.Id,s);
        }
        s.Seconds+=delta;audible+=delta;
        if(!counted&&audible>=Math.Min(5,current.Length>0?current.Length*.5:5)){s.Plays++;counted=true;}
        unsaved+=delta;if(unsaved>12)Flush();
    }
    List<Stat> Totals(DateTime start,DateTime end){
        Flush();var result=new Dictionary<string,Stat>();
        foreach(string path in Directory.EnumerateFiles(statsDir,"*.json")){
            DateTime d;
            if(!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)||d<start||d>end)continue;
            foreach(var entry in Lib.Read<Dictionary<string,Stat>>(path).Values){
                Stat agg;
                if(!result.TryGetValue(entry.Id,out agg))result.Add(entry.Id,entry);
                else{agg.Seconds+=entry.Seconds;agg.Plays+=entry.Plays;}
            }
        }
        return result.Values.OrderByDescending(x=>x.Seconds).ToList();
    }
    void Statistics(){
        StackPanel box;var win=Dialog("Статистика",out box,584);
        var quick=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=4};box.Children.Add(quick);
        var dates=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,12)};
        var from=new TextBox{Width=137,Height=37,ToolTip="Начало периода  ДД.ММ.ГГГГ"};
        var to=new TextBox{Width=137,Height=37,ToolTip="Конец периода  ДД.ММ.ГГГГ"};
        dates.Children.Add(from);dates.Children.Add(Label("  —  "));dates.Children.Add(to);
        var apply=ActionBtn("Показать");apply.Margin=new Thickness(12,0,0,0);apply.IsDefault=true;dates.Children.Add(apply);box.Children.Add(dates);
        var report=new StackPanel();box.Children.Add(report);
        Action<DateTime,DateTime> update=(a,b)=>{
            from.Text=a==DateTime.MinValue?"":a.ToString("dd.MM.yyyy");to.Text=b.ToString("dd.MM.yyyy");
            var totals=Totals(a,b);double sum=totals.Sum(t=>t.Seconds);
            report.Children.Clear();
            var caption=Label((a==DateTime.MinValue?"ВСЁ ВРЕМЯ":"ПЕРИОД")+"   /   "+Lib.Time(sum)+"   /   запусков "+totals.Sum(t=>t.Plays)+"   /   треков "+totals.Count);
            caption.Foreground=hot;report.Children.Add(caption);
            if(totals.Count==0)report.Children.Add(Label("За это время ещё нет прослушиваний."));
            else{
                report.Children.Add(Label("ЧАЩЕ ВСЕГО  /  по времени"));
                foreach(var s in totals.Take(5)){
                    var row=new DockPanel{Margin=new Thickness(0,4,0,2)};
                    var seconds=new TextBlock{Text=Lib.Time(s.Seconds)+"   ×"+s.Plays,Foreground=w.Foreground};
                    DockPanel.SetDock(seconds,Dock.Right);row.Children.Add(seconds);
                    row.Children.Add(new TextBlock{Text=s.Title+"  /  "+s.Artist,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,10,0)});
                    report.Children.Add(row);
                    report.Children.Add(new Border{Height=3,Background=hot,Width=450*s.Seconds/totals.First().Seconds,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,3,0,6)});
                }
                report.Children.Add(Label("ПЛАТФОРМЫ  /  "+string.Join("   ",totals.GroupBy(s=>s.Source).OrderByDescending(g=>g.Sum(t=>t.Seconds)).Take(4).Select(g=>g.Key+" "+Math.Round(100*g.Sum(t=>t.Seconds)/sum)+"%"))));
                report.Children.Add(Label("ЖАНРЫ  /  "+string.Join("   ",totals.GroupBy(s=>s.Genre==""?"Без жанра":s.Genre).OrderByDescending(g=>g.Sum(t=>t.Seconds)).Take(4).Select(g=>g.Key+" "+Lib.Time(g.Sum(t=>t.Seconds))))));
            }
            var note=Label("Запуск засчитывается через 5 секунд или после половины короткого трека. Даты включены в период.");
            note.FontSize=12;note.Foreground=(Brush)w.Resources["muted"];report.Children.Add(note);
        };
        foreach(int n in new[]{1,7,30,0}){
            var b=ActionBtn(n==1?"Сегодня":n==0?"Всё время":n+" дней");b.Margin=new Thickness(0,2,5,2);
            b.Click+=(s,e)=>update(n==0?DateTime.MinValue:DateTime.Today.AddDays(1-n),DateTime.Today);
            quick.Children.Add(b);
        }
        apply.Click+=(s,e)=>{
            DateTime a=DateTime.MinValue,b;
            if((from.Text!=""&&!DateTime.TryParseExact(from.Text,"dd.MM.yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out a))||!DateTime.TryParseExact(to.Text,"dd.MM.yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out b)||b<a){
                report.Children.Clear();report.Children.Add(Label("Проверьте даты. Формат ДД.ММ.ГГГГ."));return;
            }
            update(a,b);
        };
        update(DateTime.MinValue,DateTime.Today);win.ShowDialog();
    }
}
