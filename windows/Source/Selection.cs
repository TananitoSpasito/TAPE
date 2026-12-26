using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

public partial class Tape {
    IEnumerable<Song> FilteredSongs(){
        var seen=new HashSet<string>();
        var map=db.Songs.ToDictionary(t=>t.Id);
        foreach(var p in db.Lists.Where(p=>db.Marked.Contains(p.Name)))
            foreach(string id in p.Ids)if(seen.Add(id)&&map.ContainsKey(id))yield return map[id];
    }
    void UpdateFilter(){
        bool on=db.FilterOn&&list==null;
        Btn("Filter").Content=on?"Фильтр  "+db.Marked.Count:"Фильтр";
        Btn("Filter").Foreground=on?hot:w.Foreground;
        Btn("Kind").Content=(db.PlaylistMode?"Плейлист":"Трек")+(db.StyleMode==2?" [v]":"  ▾");
        Btn("Kind").Foreground=db.PlaylistMode?hot:w.Foreground;
        Txt("LinkHint").Text=db.PlaylistMode?"Ссылка на плейлист или альбом":"Вставьте ссылку на трек";
    }
    void ChooseKind(){
        Choose("Что добавить?",new[]{"Отдельный трек","Плейлист или альбом"},i=>{
            db.PlaylistMode=i==1;UpdateFilter();Save();link.Focus();link.SelectAll();
        });
    }
    void ApplySelection(IEnumerable<string> names,bool play){
        db.Marked=names.Distinct().ToList();db.FilterOn=db.Marked.Count>0;
        list=null;sort=0;search.Clear();Refresh();
        order=view.Select(x=>x.Id).ToList();bag.Clear();history.Clear();
        bool inSet=view.Contains(current);
        if(!inSet&&player!=null)StopPlayer();
        if(!inSet||play){current=view.FirstOrDefault();ShowArt();Refresh(current);}
        if(current!=null&&play)SelectPlay(current);
        Save();tracks.Focus();
        if(view.Count==0)Status("В выбранных плейлистах пока нет треков");
        else if(!play)Status(db.FilterOn?"Включены только отмеченные плейлисты":"Фильтр выключен");
    }
    void DisableFilter(){
        var marked=db.Marked.ToList();
        ApplySelection(new string[0],false);db.Marked=marked;Save();
    }
    void FilterDialog(){
        if(db.Lists.Count==0){Info("Фильтр плейлистов","Сначала создайте плейлист кнопкой + или выберите «Плейлист» в поле импорта. Здесь можно отметить несколько списков и слушать только их.");return;}
        StackPanel box;var dialog=Dialog("Выбор плейлистов",out box,540);
        box.Children.Add(Label("Отметьте один или несколько списков. Общие треки прозвучат один раз за цикл."));
        var check=new HashSet<string>(db.Marked);
        var options=new StackPanel();
        box.Children.Add(new ScrollViewer{MaxHeight=282,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=options});
        var rows=new List<Action>();
        var stat=Label("");box.Children.Add(stat);
        var controls=new UniformGrid{Rows=1,Columns=3};box.Children.Add(controls);
        var disable=ActionBtn("Выключить");var apply=ActionBtn("Применить");var play=ActionBtn("Играть",true);
        foreach(var b in new[]{disable,apply,play}){b.Margin=new Thickness(3);controls.Children.Add(b);}
        Action render=()=>{
            foreach(var update in rows)update();
            int total=db.Lists.Where(x=>check.Contains(x.Name)).SelectMany(x=>x.Ids).Distinct().Count();
            stat.Text="Плейлистов  "+check.Count+"     Треков  "+total;
            apply.IsEnabled=check.Count>0;play.IsEnabled=total>0;
        };
        foreach(var p in db.Lists){
            var row=ActionBtn(p.Name);options.Children.Add(row);row.ToolTip=p.Name;
            rows.Add(()=>{
                var on=check.Contains(p.Name);
                row.Content=new TextBlock{Text=(on?"[x]   ":"[ ]   ")+p.Name+"    /    "+p.Ids.Count,TextTrimming=TextTrimming.CharacterEllipsis};
                row.Foreground=on?hot:w.Foreground;
            });
            row.Click+=(s,e)=>{if(!check.Remove(p.Name))check.Add(p.Name);render();};
        }
        int choice=0;
        disable.Click+=(s,e)=>{choice=1;dialog.Close();};
        apply.Click+=(s,e)=>{choice=2;dialog.Close();};
        play.Click+=(s,e)=>{choice=3;dialog.Close();};
        render();dialog.ShowDialog();
        if(choice==1)DisableFilter();
        else if(choice>1)ApplySelection(check,choice==3);
    }
}
