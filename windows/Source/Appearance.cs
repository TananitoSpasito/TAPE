using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Globalization;

public partial class Tape {
    public static string Hue,Ink,Dim;
    System.Windows.Shapes.Path playShape;
    Dictionary<string,object> originals=new Dictionary<string,object>();
    Dictionary<string,string> asciiButtons=new Dictionary<string,string>{
        {"Shuffle","><"},{"Prev","|<<"},{"Play","|>"},{"Next",">>|"},{"Repeat","@1"},{"Help","[?]"},
        {"Fx","[FX]"},{"Settings","[ ТЕМА ]"},{"Stats","[ СТАТИСТИКА ]"},{"Export","[v] ЭКСПОРТ"},{"Files","[^] ФАЙЛЫ"}
    };
    static Color ParseColor(string s){return (Color)ColorConverter.ConvertFromString(s);}
    static string Hex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
    static Color Blend(Color a,Color b,double q){
        return Color.FromRgb((byte)(a.R+(b.R-a.R)*q),(byte)(a.G+(b.G-a.G)*q),(byte)(a.B+(b.B-a.B)*q));
    }
    static double Bright(Color c){return .2126*c.R+.7152*c.G+.0722*c.B;}
    void InitFeatures(){
        playShape=UI<System.Windows.Shapes.Path>("PlayIcon");
        foreach(string id in asciiButtons.Keys)originals[id]=Btn(id).Content;
        Wire("Pending",PendingDialog);PendingStatus();
        Wire("Browse",()=>Choose("Музыка в интернете",new[]{"SoundCloud  /  Discover","Spotify  /  Поиск","YouTube  /  Музыка"},i=>PickFeed(new[]{"https://soundcloud.com/discover","https://open.spotify.com/search","https://music.youtube.com/"}[i])));
        Wire("Fx",Effects);Wire("Settings",Settings);Wire("Filter",FilterDialog);Wire("Kind",ChooseKind);
        foreach(string id in new[]{"Seek","Vol"}){
            var s=UI<Slider>(id);
            s.SizeChanged+=(sender,e)=>Meter(s,id);
            s.ValueChanged+=(sender,e)=>Meter(s,id);
        }
        db.Marked.RemoveAll(x=>!db.Lists.Any(p=>p.Name==x));
        if(db.Marked.Count==0)db.FilterOn=false;
        if(db.Ascii){db.StyleMode=2;db.Ascii=false;}
    }
    void Meter(Slider s,string id){
        bool full=db.StyleMode==2;
        var label=Txt(id+"Ascii");
        label.Visibility=full?Visibility.Visible:Visibility.Collapsed;
        s.Opacity=full?0:1;
        if(!full)return;
        int total=Math.Max(4,(int)(s.ActualWidth/8.4)-3);
        int set=(int)Math.Round(total*s.Value/Math.Max(.1,s.Maximum));
        label.Text="["+new string('#',set)+new string('-',total-set)+"]";
    }
    void ApplyTheme(){
        var bg=ParseColor(db.Background);var accent=ParseColor(db.Accent);var fg=ParseColor(db.Text);
        Hue=db.Accent;Ink=db.Text;Dim=Hex(Blend(bg,fg,.62));
        bool full=db.StyleMode==2,none=db.StyleMode==0;
        var names=w.Resources.Keys.OfType<string>().Where(k=>k.Length==7&&k[0]=='t'&&k.Skip(1).All(c=>Uri.IsHexDigit(c))).ToList();
        foreach(var key in names){
            var hex=key.Substring(1);
            var tone=ParseColor("#"+hex);
            double n=Bright(tone);
            Color c;
            switch(hex){
                case "0B0B0C":case "0A0A0B":c=bg;break;
                case "100D0B":c=Bright(accent)>128?Colors.Black:Colors.White;break;
                case "86513D":case "96442C":case "CC623A":c=Blend(bg,accent,.76);break;
                case "281B16":c=Blend(bg,accent,.16);break;
                case "553023":c=Blend(bg,accent,.35);break;
                default:c=n>225?fg:n>110?Blend(bg,fg,n/243):Blend(bg,Blend(accent,fg,.76),Math.Max(.023,(n-9)/213));break;
            }
            w.Resources[key]=new SolidColorBrush(c);
        }
        hot=new SolidColorBrush(accent);w.Resources["hot"]=hot;
        w.Resources["line"]=new SolidColorBrush(Blend(bg,fg,.18));w.Resources["muted"]=new SolidColorBrush(Blend(bg,fg,.67));
        w.Resources["titleFont"]=new FontFamily(full?"Consolas":"Segoe UI");
        w.Resources["corner"]=new CornerRadius(full?0:none?8:4);
        w.FontFamily=new FontFamily(none?"Segoe UI":"Consolas");
        w.Background=new SolidColorBrush(bg);w.Foreground=new SolidColorBrush(fg);
        ((Border)w.Content).Background=w.Background;
        Meter(seek,"Seek");Meter(vol,"Vol");
        foreach(var p in asciiButtons)Btn(p.Key).Content=full?(object)p.Value:originals[p.Key];
        Txt("Brand").Text=full?"[ T A P E ]":"TAPE";
        Txt("Brand").FontSize=full?19:28;
        UI<System.Windows.Shapes.Path>("Logo").Visibility=full?Visibility.Collapsed:Visibility.Visible;
        Txt("Slashes").Text=none?"":full?"  =//=":" //";
        Txt("Prompt").Text=none?"+":">_";Txt("Slash").Text=none?"⌕":"/";
        Btn("Help").Content=none?"?":"[ ? ]";
        if(importer==null)Btn("Import").Content=full?"[+] ДОБАВИТЬ":"+  Добавить";
        Btn("Play").FontSize=full?20:14;
        ModeButtons();SoundUpdate();Icons();Wallpaper();ShowArt();Refresh();
    }
    BitmapSource CoverView(Song t,BitmapSource img){
        var accent=ParseColor(db.Accent);var bg=ParseColor(db.Background);
        int seed=t!=null&&t.Id.StartsWith("demo")?t.Id.Last()-'0':0;
        bool demo=t!=null&&!t.CustomImage&&t.FileName.StartsWith("Demo/")&&t.Image==t.Id+".jpg"&&t.Id.StartsWith("demo");
        if(db.StyleMode==0&&(img==null||demo))return Artwork.Scene(accent,bg,seed);
        if(img==null||demo&&db.StyleMode==2)return Artwork.Create(seed,null,accent,bg);
        if(db.StyleMode==2)return Artwork.Create(0,img,accent,bg);
        return img;
    }
    void Settings(){
        StackPanel box;var d=Dialog("Оформление и автоматизация",out box,588);
        box.Children.Add(Label("Степень ASCII"));
        var modes=new UniformGrid{Columns=3,Rows=1};box.Children.Add(modes);
        var buttons=new List<Button>();int level=db.StyleMode;
        for(int i=0;i<3;i++){
            int id=i;var b=ActionBtn(new[]{"0%   Обычный","50%   Смешанный","100%   Терминал"}[i]);
            buttons.Add(b);modes.Children.Add(b);b.Margin=new Thickness(2);
            b.Click+=(s,e)=>{level=id;wallUpdate(box);for(int j=0;j<3;j++)buttons[j].Foreground=j==level?hot:w.Foreground;};
            if(id==level)b.Foreground=hot;
        }
        var applyWall=WallSettings(box,()=>level);
        box.Children.Add(Label("Палитра"));
        var choices=new UniformGrid{Columns=3,Rows=2};box.Children.Add(choices);
        var fields=new UniformGrid{Columns=3,Rows=1};box.Children.Add(fields);
        var input=new List<TextBox>();
        foreach(string name in new[]{"Фон","Текст","Акцент"}){
            var col=new StackPanel{Margin=new Thickness(3)};fields.Children.Add(col);
            col.Children.Add(Label(name));var field=new TextBox{MaxLength=7,Height=35};input.Add(field);col.Children.Add(field);
        }
        Action<string,string,string> set=(a,b,c)=>{input[0].Text=a;input[1].Text=b;input[2].Text=c;};
        foreach(var line in new[]{"Уголь #0B0B0C #F5F2EB #FF713C","Матрица #03120C #C6F5D6 #54EC89","Лёд #08111D #E2F4FD #69CFFF","Лаванда #130F20 #F2E8FF #C6A0FF","Вишня #1B0A13 #FFF1F4 #FF5686","Бумага #F6F3EB #222426 #284CC4"}){
            var a=line.Split(' ');var b=ActionBtn(a[0]);b.Margin=new Thickness(3);
            b.Background=new SolidColorBrush(ParseColor(a[1]));b.Foreground=new SolidColorBrush(ParseColor(a[3]));
            b.Click+=(s,e)=>set(a[1],a[2],a[3]);choices.Children.Add(b);
        }
        var preview=new Border{Margin=new Thickness(3,7,3,7),Padding=new Thickness(12)};
        var ex=new TextBlock{FontWeight=FontWeights.Bold,Text="TAPE   /   01   ━━━━━━━   03:24",TextAlignment=TextAlignment.Center};
        preview.Child=ex;box.Children.Add(preview);
        var auto=ActionBtn("");box.Children.Add(auto);bool enabled=db.AutoPaste;
        Action show=()=>auto.Content="Автозагрузка при вставке   "+(enabled?"ВКЛ":"ВЫКЛ");
        auto.Click+=(s,e)=>{enabled=!enabled;show();};show();
        var alt=ActionBtn("");box.Children.Add(alt);bool alternatives=db.Alternatives;
        Action showAlt=()=>alt.Content="Искать аудио на других площадках   "+(alternatives?"ВКЛ":"ВЫКЛ");
        alt.ToolTip="При неудаче отправлять в поиск YouTube и SoundCloud название и исполнителя";
        alt.Click+=(s,e)=>{alternatives=!alternatives;showAlt();};showAlt();
        var words=ActionBtn("");box.Children.Add(words);bool autoWords=db.AutoLyrics;
        Action wordsLabel=()=>words.Content="Искать слова при открытии текста   "+(autoWords?"ВКЛ":"ВЫКЛ");
        words.ToolTip="Если текста нет, отправить в LRCLIB название песни и исполнителя";
        words.Click+=(s,e)=>{autoWords=!autoWords;wordsLabel();};wordsLabel();
        var note=Label("Введите цвет в формате #RRGGBB или выберите палитру.");note.FontSize=12;box.Children.Add(note);
        var done=ActionBtn("Применить",true);box.Children.Add(done);
        Action validate=()=>{
            done.IsEnabled=false;
            if(input.Any(t=>!System.Text.RegularExpressions.Regex.IsMatch(t.Text,"^#[0-9A-Fa-f]{6}$"))){note.Text="Введите три цвета в формате #RRGGBB.";return;}
            var colors=input.Select(t=>ParseColor(t.Text)).ToArray();
            preview.Background=new SolidColorBrush(colors[0]);ex.Foreground=new SolidColorBrush(colors[2]);
            if(Math.Abs(Bright(colors[1])-Bright(colors[0]))<75||Math.Abs(Bright(colors[2])-Bright(colors[0]))<38){note.Text="Увеличьте контраст текста или акцента относительно фона.";return;}
            note.Text="Собственные цвета можно ввести в формате #RRGGBB.";done.IsEnabled=true;
        };
        foreach(var t in input)t.TextChanged+=(s,e)=>validate();
        set(db.Background,db.Text,db.Accent);
        done.Click+=(s,e)=>d.DialogResult=true;
        bool accepted=d.ShowDialog()==true;wallUpdate=null;
        if(accepted){
            applyWall();
            db.StyleMode=level;db.AutoPaste=enabled;db.Alternatives=alternatives;db.AutoLyrics=autoWords;
            db.Background=input[0].Text;db.Text=input[1].Text;db.Accent=input[2].Text;
            ApplyTheme();Save();
        }
    }
}
