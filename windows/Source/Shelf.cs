using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Windows.Shapes;
using Path=System.IO.Path;

public partial class Tape {
    FrameworkElement Symbol(string code,string label=""){
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=code,FontSize=15,VerticalAlignment=VerticalAlignment.Center});
        if(label!="")row.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0)});
        return row;
    }
    void Icons(){
        bool full=db.StyleMode==2;
        Btn("Lyrics").Content=full?(object)"[T]":Symbol("\uE8D2","Текст");
        Btn("Browse").Content=full?(object)"[WEB]":Symbol("\uE774","Онлайн");
        if(!full){
            Btn("Stats").Content=Symbol("\uE9D9","Статистика");
            Btn("Settings").Content=Symbol("\uE790","Оформление");
            Btn("Files").Content=Symbol("\uE8E5","Файлы");
            Btn("Export").Content=Symbol("\uE896","Экспорт");
            Btn("Help").Content=Symbol("\uE897");
        }
        Btn("DeleteMix").Content=Symbol("\uE74D","Удалить");
        Btn("Albums").Content=full?(object)"[LP]":Symbol("\uE93C","Плейлисты");
        Btn("NewList").Content=full?(object)"[+]":Symbol("\uE710");
        Btn("Actions").Content=full?(object)"[...]":Symbol("\uE712");
    }
    void RowClick(object sender,MouseButtonEventArgs e){
        var element=e.OriginalSource as DependencyObject;
        if(Parent<Button>(element)!=null)return;
        var row=Parent<ListBoxItem>(element);
        var entry=row==null?null:row.DataContext as Entry;
        if(entry==null)return;
        e.Handled=true;
        if(e.ClickCount!=1&&entry.Track==current)return;
        tracks.Focus();tracks.SelectedItem=entry;
        if(entry.Track==current&&opened){if(!playing)Toggle();return;}
        SelectPlay(entry.Track);
    }
    bool DeletePlaylist(Mix target,Window owner){
        if(target==null||target==queue||!db.Lists.Contains(target))return false;
        if(importer!=null){MessageBox.Show(owner,"Дождитесь окончания импорта или остановите его.","TAPE");return false;}
        if(MessageBox.Show(owner,"Удалить плейлист «"+target.Name+"»?\nТреки и тексты останутся в медиатеке.","Удаление плейлиста",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
        RemoveMix(target);return true;
    }
    void RemoveMix(Mix target){
        if(target==null||target==queue||!db.Lists.Remove(target))return;
        bool reset=list==target||db.FilterOn&&list==null&&db.Marked.Contains(target.Name);
        db.Marked.RemoveAll(s=>s==target.Name);
        foreach(var item in db.Pending.Where(h=>h.Mix==target.Name))item.Mix="";
        if(db.Marked.Count==0)db.FilterOn=false;
        if(list==target){list=null;db.FilterOn=false;search.Clear();sort=0;}
        Refresh();
        if(reset){order=view.Select(x=>x.Id).ToList();history.Clear();bag.Clear();}
        Save();Status("Плейлист удалён   /   "+target.Name);
    }
    FrameworkElement Sleeve(Mix mix,int number){
        var layout=new Canvas{Width=200,Height=136,Margin=new Thickness(0,4,0,7)};
        var disc=new Grid{Width=132,Height=132};
        Canvas.SetLeft(disc,65);Canvas.SetTop(disc,2);layout.Children.Add(disc);
        var sheen=new LinearGradientBrush();
        sheen.StartPoint=new Point(0,.2);sheen.EndPoint=new Point(1,.8);
        string[] colors={"#101012","#39393D","#101012","#1E1E22","#09090B","#34343A","#111113"};
        for(int i=0;i<colors.Length;i++)sheen.GradientStops.Add(new GradientStop(ParseColor(colors[i]),i/6.0));
        disc.Children.Add(new Ellipse{Fill=sheen,Stroke=Brushes.DimGray});
        for(int i=48;i<132;i+=6)disc.Children.Add(new Ellipse{Width=i,Height=i,Stroke=Brushes.White,StrokeThickness=.65,Opacity=.14});
        disc.Children.Add(new Ellipse{Width=45,Height=45,Fill=hot});
        disc.Children.Add(new Ellipse{Width=7,Height=7,Fill=Brushes.Black});
        BitmapSource cover=null;
        foreach(var id in mix.Ids.Take(15)){
            var track=ById(id);
            if(track==null||track.Image=="")continue;
            try{using(var f=File.OpenRead(Path.Combine(Lib.Covers,track.Image)))cover=Lib.Bitmap(f,275);break;}catch{}
        }
        var art=new Grid{Width=134,Height=134,ClipToBounds=true};
        art.Background=cover!=null?(Brush)new ImageBrush(cover){Stretch=Stretch.UniformToFill}:new LinearGradientBrush(((SolidColorBrush)hot).Color,ParseColor("#15151C"),35+number*39);
        if(cover==null){
            for(int k=0;k<12;k++){
                var ring=new Ellipse{Width=32+k*12,Height=32+k*12,Stroke=Brushes.White,StrokeThickness=1.4,Opacity=.48,RenderTransform=new TranslateTransform(36,-22)};
                art.Children.Add(ring);
            }
            art.Children.Add(new TextBlock{Text="TAPE\n"+(number+1).ToString("00"),FontSize=21,Foreground=Brushes.White,FontWeight=FontWeights.Bold,Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Bottom});
        }
        layout.Children.Add(new Border{BorderThickness=new Thickness(1),BorderBrush=(Brush)w.Resources["line"],Child=art});
        return layout;
    }
    void Shelf(){
        StackPanel box;var dlg=Dialog("Плейлисты",out box,780);
        var nav=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=3,Margin=new Thickness(0,0,0,12)};
        box.Children.Add(nav);
        var library=ActionBtn("Медиатека");library.Content=Symbol("\uE8F1","Медиатека");
        var temp=ActionBtn("Очередь");temp.Content=Symbol("\uE8FD","Очередь  "+queue.Ids.Count);
        var create=ActionBtn("Новый",true);create.Content=Symbol("\uE710","Новый плейлист");
        foreach(var b in new[]{library,temp,create}){b.Margin=new Thickness(3);nav.Children.Add(b);}
        library.Click+=(s,e)=>{dlg.Close();Switch(null);};
        temp.Click+=(s,e)=>{dlg.Close();Switch(queue);};
        create.Click+=(s,e)=>{dlg.Close();NewMix(null);};
        var shelf=new WrapPanel();box.Children.Add(shelf);
        var empty=Label("Пока нет плейлистов. Создайте первый или добавьте плейлист по ссылке.");
        box.Children.Add(empty);empty.Visibility=db.Lists.Count==0?Visibility.Visible:Visibility.Collapsed;
        int index=0;
        foreach(var mix in db.Lists.ToList()){
            var card=new StackPanel{Width=224,Margin=new Thickness(6,4,6,15)};
            var open=ActionBtn("");open.Padding=new Thickness(3);open.ToolTip="Открыть «"+mix.Name+"»";
            var content=new StackPanel();content.Children.Add(Sleeve(mix,index++));
            content.Children.Add(new TextBlock{Text=mix.Name,TextTrimming=TextTrimming.CharacterEllipsis,Width=193,FontSize=16,FontWeight=FontWeights.Bold,Foreground=mix==list?hot:w.Foreground,Margin=new Thickness(0,4,0,6)});
            open.Content=content;card.Children.Add(open);
            open.Click+=(s,e)=>{dlg.Close();Switch(mix);};
            var foot=new DockPanel();
            var remove=new Button{Content=Symbol("\uE74D"),ToolTip="Удалить плейлист",Padding=new Thickness(10,6,10,6)};
            DockPanel.SetDock(remove,Dock.Right);foot.Children.Add(remove);
            remove.Click+=(s,e)=>{if(DeletePlaylist(mix,dlg)){shelf.Children.Remove(card);if(db.Lists.Count==0)empty.Visibility=Visibility.Visible;}};
            var play=new Button{Content=Symbol("\uE768","Треков  "+mix.Ids.Count),ToolTip="Воспроизвести плейлист",HorizontalAlignment=HorizontalAlignment.Left,Foreground=hot,IsEnabled=mix.Ids.Count!=0};
            play.Click+=(s,e)=>{dlg.Close();Switch(mix);SelectPlay(view.FirstOrDefault());};
            foot.Children.Add(play);card.Children.Add(foot);shelf.Children.Add(card);
        }
        dlg.ShowDialog();
    }
    string WallFile {get{return Path.Combine(Lib.Root,"wallpaper.jpg");}}
    BitmapSource wallpaper;
    void Wallpaper(){
        var backdrop=(Grid)((Border)w.Content).Child;
        backdrop.Background=null;
        if(db.StyleMode!=0||!db.HasWallpaper){wallpaper=null;return;}
        try{
            if(wallpaper==null)using(var f=File.OpenRead(WallFile))wallpaper=Lib.Bitmap(f,1920);
            ((Border)w.Content).Background=new ImageBrush(wallpaper){Stretch=Stretch.UniformToFill};
            backdrop.Background=new SolidColorBrush(((SolidColorBrush)w.Background).Color){Opacity=.72};
        }catch{Status("Не удалось прочитать обои");}
    }
    Action<StackPanel> wallUpdate;
    Action WallSettings(StackPanel box,Func<int> mode){
        var bar=new DockPanel{Margin=new Thickness(3,8,3,5)};
        var choose=ActionBtn("Выбрать фото");choose.Content=Symbol("\uEB9F","Выбрать фото");
        var clear=ActionBtn("Убрать");clear.Content=Symbol("\uE74D","Убрать");
        var preview=new Image{Width=95,Height=52,Stretch=Stretch.UniformToFill,Margin=new Thickness(0,0,10,0)};
        var label=Label("Обои");label.Margin=new Thickness(9,13,10,0);
        bar.Children.Add(preview);bar.Children.Add(choose);bar.Children.Add(clear);bar.Children.Add(label);box.Children.Add(bar);
        BitmapSource pending=null;bool enabled=db.HasWallpaper;
        try{if(enabled)using(var f=File.OpenRead(WallFile))preview.Source=Lib.Bitmap(f,190);}catch{}
        wallUpdate=unused=>{
            bar.Visibility=mode()==0?Visibility.Visible:Visibility.Collapsed;
            clear.IsEnabled=enabled;label.Text=enabled?"Обои включены":"Без обоев";
        };
        wallUpdate(box);
        clear.Click+=(s,e)=>{pending=null;preview.Source=null;enabled=false;wallUpdate(box);};
        choose.Click+=(s,e)=>{
            var picker=new Microsoft.Win32.OpenFileDialog{Title="Фото для обоев",Filter="Фотографии|*.jpg;*.jpeg;*.png;*.bmp;*.tiff;*.tif;*.webp;*.heic;*.gif;*.avif|Все файлы|*.*"};
            if(picker.ShowDialog(Window.GetWindow(box))!=true)return;
            try{
                using(var f=File.OpenRead(picker.FileName))pending=Lib.Bitmap(f,1920);
                preview.Source=pending;enabled=true;wallUpdate(box);
            }catch{MessageBox.Show(Window.GetWindow(box),"Windows не смогла открыть это фото. Попробуйте JPG или PNG.","Обои");}
        };
        return ()=>{
            if(pending!=null){
                var jpg=new JpegBitmapEncoder{QualityLevel=90};jpg.Frames.Add(BitmapFrame.Create(pending));
                using(var f=File.Create(WallFile))jpg.Save(f);
            }
            db.HasWallpaper=enabled;wallpaper=null;
        };
    }
}
