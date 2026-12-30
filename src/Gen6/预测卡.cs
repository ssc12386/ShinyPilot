using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Pilot {
 sealed partial class PilotWorkspace {
   void Forecast(){
     int right=w-51;
     Box(413,173,w-442,h-228,White,11,Edge);
     TextAt("预测目标",435,190,83,35,18,Ink,true);
     var ids=app.rows as IdResults;
     string count=(ids==null?(app.SingleIdHit?1:app.rows.Count):ids.Total).ToString("N0");
     int size=Math.Max(34,count.Length*9+14);
     Box(521,196,size,23,Paper,4);TextAt(count,521,195,size,25,13,Dim,true,1);
     if(app.opened){
        if(!app.busy){
           if(app.seedButton.Visible&&app.seedButton.Text=="记录目标帧"&&right-386>528+size)
             Link("记录目标帧",right-386,190,81,app.seedButton.PerformClick,app.seedButton.Enabled);
           ActionBox("重新读档",right-292,190,90,35,White,app.ReloadSave,app.reloadSave.Enabled);
           ActionBox("一键导出",right-192,190,96,35,White,app.SaveAndExport,app.exportNow.Enabled);
        }
        ActionBox("游戏窗口",right-87,190,87,35,White,()=>app.SyncScreen(true));
     }
     int setup=right-92;
     bool cols=Hit("表格设置",setup,229,92,33,app.table.ChooseColumns);
     Box(setup,229,92,32,cols?Selected:White,6,cols?Amber:Line);
     TextAt("表格设置",setup,228,92,33,13,Ink,false,1);
     string context="";
     if(app.busy)context=app.runCaption;
     else if(Page==3&&app.IdConfirmed)context=app.idOutput==null?"已核对编号 · 等待游戏内保存":"已导出 · 已核对存档";
     else if(app.dirty&&app.ready)context="条件已更改，请重新筛选";
     else if(Page==3&&app.idPages.Visible)context=app.idPages.Text;
     if(Page==3&&app.idPages.Visible&&Hit("切换分页",435,229,setup-446,33,PageMenu))context+="  ▾";
     if(context.Length>0)TextAt(context,435,229,setup-446,33,14,Dim);
     int line=h-155;
     string status=Status;
     bool bad=ActionNotice30.Problem(status);
     if(app.busy||bad||ActionNotice30.Prompt(status)){
        bool open=Hit("查看完整提示",435,line,right-435,38,()=>ShowNote("运行提示",DeskText(app.message.Text)));
        OperationLine(app.busy&&String.IsNullOrEmpty(status)?app.runCaption:status,435,line,right-435,38,bad?0xb23329:open||app.busy?Ink:Dim);
     }
     if(app.busy){
        int span=right-435;
        Box(435,line+36,span,4,Edge,2);
        if(app.runTrack.Visible&&app.runTrack.Width>0)
           Box(435,line+36,Math.Max(3,Math.Min(span,(int)(span*(double)app.runFill.Width/app.runTrack.Width))),4,Gold,2);
     }
     Box(435,h-112,right-435,1,Edge);
     bool chosen=app.Current!=null&&app.rows.Count>0;
     string info=chosen?Clean(DeskText(app.detail.Text)):"";
     int available=right-647;
     bool inspect=Hit("查看目标详情",435,h-106,available,45,app.Details,chosen);
     if(app.busy){
        if(app.useMeasured.Visible&&app.useMeasured.Enabled)
           ActionBox("用已测种类",435,h-106,116,39,White,()=>{if(app.hunt!=null)app.hunt.UseMeasured=true;});
        ActionBox(Page==3?"刷选中 ID":"刷选中目标",right-132,h-106,132,39,Dark,app.start.PerformClick,false);
        return;
     }
     if(chosen&&app.Current.P!=null){
        var val=app.DeskCells(app.Current);
        string title=val[14]+"    "+val[5]+"     PID  "+val[2]+"     PSV  "+val[12];
        string[] stat={"HP","攻击","防御","特攻","特防","速度"};
        string values=String.Join("   ",Enumerable.Range(0,6).Select(i=>stat[i]+" "+val[6+i]));
        TextAt(title,435,h-109,available,24,14,inspect?0x906500:Ink,true);
        TextAt(values,435,h-86,available,24,13,Dim);
     }else if(chosen){
        var id=app.Current.Id;
        TextAt("表 "+(id&65535).ToString("D5")+"     里 "+(id>>16).ToString("D5")+"     TSV "+(((id>>16)^(id&65535))>>4).ToString("D4"),435,h-109,available,24,14,inspect?0x906500:Ink,true);
        TextAt(info,435,h-86,available,24,13,Dim);
     }else if(Page==3&&app.IdConfirmed&&Player!=null){
        TextAt(Player.ToString(),435,h-106,available,42,13,Ink,true);
     }
     bool opts=Hit("选项",right-204,h-106,66,42,app.CompactMenu);
     Art("SlidersHorizontalmuted",right-201,h-93,16,16);TextAt("选项",right-179,h-106,37,42,13,opts?Ink:Dim);
     bool finished=app.opened&&app.paused&&!app.ready;
     if(finished)ActionBox(app.IdConfirmed?"继续游戏":"恢复手动",right-132,h-106,132,39,Dark,app.Toggle);
     else ActionBox(Page==3?"刷选中 ID":"刷选中目标",right-132,h-106,132,39,Dark,app.start.PerformClick,
       chosen&&app.ready&&app.start.Enabled&&app.start.Visible&&!app.dirty);
   }
   void Footer(){
     int cy=h-28;
     Box(31,cy-3,7,7,0x45a37a,4);
     var origin=Live?app.newPlace:app.SelectedPlace;
     bool preset=Player!=null?Player.LocaleTag=="JP"||Player.LocaleTag=="US":
        origin!=null&&(Jp&&origin.Country==1||Language==2&&origin.Country==49);
     string label=titles[GameIndex]+" · "+(preset?(Jp?"日版":"美版"):Lang);
     int cut=GameIndex<2?139:197;
     TextAt(label,47,cy-18,cut-49,36,13,Dim);TextAt("/",cut,cy-18,14,36,13,0xb6b9be);
     bool hot=Hit("模拟器设置",cut+18,cy-19,151,38,SettingsMenu);
     TextAt("3DS    Azahar",cut+22,cy-18,108,36,13,hot?Ink:Dim);
     Art("ChevronDownmuted",cut+139,cy-7,15,15);
     CatchFooter6();
   }
 }
}

internal static class ActionNotice30 {
    static readonly string[] stopWords={"失败","无法","不符","不能","未导出","未能","异常","出错","锁闪","未响应","没有读到","未读到","未识别","读数已","有变化","发生变化","已停下","已中断","已失效","已过期","暂不支持","不足","超时","暂勿","未核实","不一致","未确认","未命中","没有命中","未找到","无法确定"};
    static readonly string[] attention={"已保留","已暂停自动","手动检查","请手动","需手动","恢复手动后","保存游戏","请先保存","请在游戏内保存","请决定昵称","请确认","请重新","请先恢复","暂时不要","其他闪光","另一只闪光","请保留","请勿","上次存档未","请检查"};
    static bool Has(string s,string[] words){
        if(string.IsNullOrWhiteSpace(s))return false;
        foreach(string k in words)if(s.IndexOf(k,System.StringComparison.Ordinal)>=0)return true;
        return false;
    }
    internal static bool Problem(string text){
        return Has(text,stopWords)||(!string.IsNullOrEmpty(text)&&
            (text.Contains("预期栏位以外")||text.Contains("的原队伍已变")||text.Contains("尚未核实")));
    }
    internal static bool Prompt(string text){
        return Has(text,attention)||(!string.IsNullOrEmpty(text)&&
            (text.Contains("查看捕获结果")||text.Contains("请点「恢复手动」")||text.Contains("请点手动操作")||
             text.Contains("保留当前画面")||text.Contains("确认后再读取")||text.Contains("请在游戏中保存")));
    }
}
