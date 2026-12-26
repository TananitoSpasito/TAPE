using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Linq;

public partial class Tape {
    void PendingStatus(){
        var b=Btn("Pending");
        b.Content="Не найдено  "+db.Pending.Count;
        b.Visibility=db.Pending.Count>0?Visibility.Visible:Visibility.Collapsed;
        b.IsEnabled=importer==null;
    }
    void KeepPending(Wanted h){
        var prev=db.Pending.FirstOrDefault(t=>t.Url==h.Url&&t.Mix==h.Mix);
        if(prev!=null)prev.Error=h.Error;
        else db.Pending.Add(h);
        PendingStatus();
        if(db.Pending.Count%10==0)Save();
    }
    void PendingDialog(){
        if(importer!=null||db.Pending.Count==0)return;
        var entries=db.Pending.ToArray();
        var names=entries.Select(h=>h.Artist+" — "+h.Title+"   /   "+(h.Mix==""?Importer.NameOf(h.Url):h.Mix));
        Choose("Не найдено  /  "+entries.Length,new[]{"Повторить поиск для всех"}.Concat(names),i=>{
            if(i==0){Begin(new[]{entries[0].Url},entries);return;}
            var h=entries[i-1];
            Choose(h.Title,new[]{"Повторить поиск","Указать другую ссылку на аудио","Копировать исполнителя и название","Показать причину","Убрать из списка"},x=>{
                if(x==0)Begin(new[]{h.Url},new[]{h});
                if(x==1){
                    var form=Form("Другая публикация",new[]{h.Artist+" — "+h.Title},new[]{""});
                    if(form!=null&&Lib.Web(form[0]))Begin(new[]{h.Url},new[]{h},form[0]);
                }
                if(x==2)Clipboard.SetText((h.Artist+" "+h.Title).Trim());
                if(x==3)Info(h.Title,h.Error+"\n\n"+h.Url);
                if(x==4){db.Pending.Remove(h);PendingStatus();Save();}
            });
        });
    }
}
