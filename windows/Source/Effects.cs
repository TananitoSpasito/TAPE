using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

public partial class Tape {
    void SoundUpdate(){
        if(player!=null)player.Set(db.Fx);
        Btn("Fx").Content=db.StyleMode==2?(db.Fx.Bypass?"[FX OFF]":"[FX]"):db.Fx.Bypass?"FX  выкл":"FX  Эффекты";
        Btn("Fx").Foreground=db.Fx.Bypass?w.Foreground:hot;
    }
    void Effects(){
        StackPanel box;var dialog=Dialog("Эффекты",out box,710);
        var tools=new UniformGrid{Rows=1,Columns=3,Margin=new Thickness(0,0,0,8)};
        box.Children.Add(tools);
        var bypass=ActionBtn("");var play=ActionBtn("Пуск / пауза");var reset=ActionBtn("Сбросить");
        foreach(var b in new[]{bypass,play,reset}){b.Margin=new Thickness(3);tools.Children.Add(b);}
        var knobs=new UniformGrid{Columns=2,Margin=new Thickness(0,2,0,4)};
        box.Children.Add(knobs);
        var rows=new List<Action>();
        bool loading=false;
        Action redraw=()=>{
            loading=true;foreach(var a in rows)a();loading=false;
            bypass.Content=db.Fx.Bypass?"Включить FX":"Отключить FX";
            bypass.Foreground=db.Fx.Bypass?hot:w.Foreground;knobs.Opacity=db.Fx.Bypass?.58:1;
            SoundUpdate();
        };
        Action<string,double,double,double,string,Func<double>,Action<double>> knob=(name,min,max,step,suffix,get,set)=>{
            var grid=new DockPanel{Margin=new Thickness(5,0,10,2),Height=35};
            int bit=knobs.Children.Count;
            var label=new Button{Content=name,VerticalAlignment=VerticalAlignment.Center,Width=103,FontSize=13,Padding=new Thickness(1,6,1,6),ToolTip="Нажмите, чтобы отключить или вернуть параметр"};
            label.Click+=(s,e)=>{db.Fx.Disabled^=1<<bit;redraw();};
            grid.Children.Add(label);
            var value=new TextBlock{Width=62,TextAlignment=TextAlignment.Right,Foreground=hot,VerticalAlignment=VerticalAlignment.Center,FontSize=13};
            DockPanel.SetDock(value,Dock.Right);grid.Children.Add(value);
            var slider=new Slider{Minimum=min,Maximum=max,SmallChange=step,LargeChange=step*4,TickFrequency=step,IsSnapToTickEnabled=true,ToolTip="Дважды нажмите, чтобы сбросить параметр"};
            Action display=()=>{value.Text=get().ToString(step<.1?"0.00":step<1?"0.0":"0")+suffix;};
            slider.ValueChanged+=(s,e)=>{if(loading)return;set(slider.Value);display();SoundUpdate();};
            slider.MouseDoubleClick+=(s,e)=>{slider.Value=suffix=="×"?1:suffix==" мс"?280:0;e.Handled=true;};
            grid.Children.Add(slider);knobs.Children.Add(grid);
            rows.Add(()=>{slider.Value=get();display();slider.IsEnabled=!db.Fx.Off(bit);label.Foreground=db.Fx.Off(bit)?hot:w.Foreground;label.Content=db.Fx.Off(bit)?"Выкл · "+name:name;label.FontSize=db.Fx.Off(bit)?11:13;slider.Opacity=db.Fx.Off(bit)?.3:1;});
        };
        knob("Скорость",.5,2,.05,"×",()=>db.Fx.Speed,x=>db.Fx.Speed=x);
        knob("Компрессор",0,100,1,"%",()=>db.Fx.Compress*100,x=>db.Fx.Compress=x/100);
        knob("Реверб",0,100,1,"%",()=>db.Fx.Reverb*100,x=>db.Fx.Reverb=x/100);
        knob("Хорус",0,100,1,"%",()=>db.Fx.Chorus*100,x=>db.Fx.Chorus=x/100);
        knob("Дилей",0,100,1,"%",()=>db.Fx.Delay*100,x=>db.Fx.Delay=x/100);
        knob("Время эха",40,950,10," мс",()=>db.Fx.DelayMs,x=>db.Fx.DelayMs=x);
        knob("Телефон",0,100,1,"%",()=>db.Fx.Phone*100,x=>db.Fx.Phone=x/100);
        knob("Биткрашер",0,100,1,"%",()=>db.Fx.Crush*100,x=>db.Fx.Crush=x/100);
        knob("Fade in",0,20,.5," с",()=>db.Fx.FadeIn,x=>db.Fx.FadeIn=x);
        knob("Fade out",0,20,.5," с",()=>db.Fx.FadeOut,x=>db.Fx.FadeOut=x);
        knob("Сатурация",0,100,1,"%",()=>db.Fx.Drive*100,x=>db.Fx.Drive=x/100);
        var eqText=new Button{Padding=new Thickness(6,3,6,3),Foreground=hot,HorizontalAlignment=HorizontalAlignment.Left};
        eqText.Click+=(s,e)=>{db.Fx.Disabled^=1<<11;redraw();};box.Children.Add(eqText);
        var eqPanel=new UniformGrid{Columns=5,Rows=1};box.Children.Add(eqPanel);
        rows.Add(()=>{eqText.Content="ЭКВАЛАЙЗЕР   ·   "+(db.Fx.Off(11)?"ВЫКЛ":"от −12 до +12 дБ");eqPanel.IsEnabled=!db.Fx.Off(11);});
        foreach(int n in Enumerable.Range(0,5)){
            int index=n;var col=new StackPanel{Margin=new Thickness(5,0,7,4)};
            var desc=new TextBlock{TextAlignment=TextAlignment.Center,FontSize=13};
            var s=new Slider{Minimum=-12,Maximum=12,TickFrequency=.5,IsSnapToTickEnabled=true,SmallChange=.5,LargeChange=2};
            Action display=()=>desc.Text=new[]{"80 Гц","250 Гц","1 кГц","4 кГц","12 кГц"}[index]+"  "+db.Fx.Eq[index].ToString("+0.#;-0.#;0");
            s.ValueChanged+=(sender,e)=>{if(loading)return;db.Fx.Eq[index]=s.Value;display();SoundUpdate();};
            s.MouseDoubleClick+=(sender,e)=>{s.Value=0;e.Handled=true;};
            col.Children.Add(desc);col.Children.Add(s);eqPanel.Children.Add(col);
            rows.Add(()=>{s.Value=db.Fx.Eq[index];display();eqPanel.Opacity=db.Fx.Bypass||db.Fx.Off(11)?.45:1;});
        }
        var note=Label("НАБОРЫ   ·   нажмите номер для загрузки");note.Foreground=hot;box.Children.Add(note);
        var kits=new UniformGrid{Columns=5,Rows=1};box.Children.Add(kits);
        foreach(int n in Enumerable.Range(0,5)){
            int index=n;
            var col=new StackPanel{Margin=new Thickness(3,0,3,0)};
            var load=ActionBtn("");var save=ActionBtn("Сохранить");
            load.Click+=(s,e)=>{db.Fx=db.Kits[index].Clone();redraw();note.Text="Загружен набор "+(index+1);};
            save.Click+=(s,e)=>{
                if(db.Kits[index]!=null&&MessageBox.Show(dialog,"Перезаписать набор "+(index+1)+"?","TAPE",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                db.Kits[index]=db.Fx.Clone();redraw();Save();note.Text="Сохранён набор "+(index+1);
            };
            rows.Add(()=>{load.IsEnabled=db.Kits[index]!=null;load.Content="0"+(index+1)+(load.IsEnabled?"  Загрузить":"  Пусто");load.Foreground=load.IsEnabled?hot:w.Foreground;});
            col.Children.Add(load);col.Children.Add(save);kits.Children.Add(col);
        }
        var hint=Label("Щелчок по названию отключает эффект. Двойной щелчок по ползунку сбрасывает его.");hint.FontSize=12;box.Children.Add(hint);
        var done=ActionBtn("Готово",true);done.Click+=(s,e)=>dialog.Close();box.Children.Add(done);
        play.Click+=(s,e)=>Toggle();
        bypass.Click+=(s,e)=>{db.Fx.Bypass=!db.Fx.Bypass;redraw();};
        reset.Click+=(s,e)=>{db.Fx=new Rack();redraw();};
        redraw();dialog.ShowDialog();Save();
    }
}
