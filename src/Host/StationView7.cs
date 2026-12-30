// Compile with the shared window, never inside the game module.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class ResidentHost {
 sealed partial class SeventhOptions {
    Bitmap stationImage;
    string stationResource="";
    string stationSummary="";
    int stationSummaryColor=0x657082;
    static string SiteText(Data d,string key){
        object v;
        string value=d!=null&&d.TryGetValue(key,out v)?v as string??"":"";
        if(key=="stationTrigger7"&&value=="黑框按 A")return "红箭头处停手";
        return value;
    }
    void SetStationPhoto(string name){
        if(stationResource==name)return;
        if(stationImage!=null){stationImage.Dispose();stationImage=null;}
        stationResource=name;
        if(name.Length==0)return;
        using(var input=typeof(ResidentHost).Assembly.GetManifestResourceStream(name)){
            if(input==null)return;
            using(var image=new Bitmap(input)){
                if(image.Width==400&&image.Height==480)stationImage=new Bitmap(image);
                // The US cap receipt was captured by the window test. Display only its game viewport.
                else if(name=="station7.US-25-cap.png"&&image.Width==424&&image.Height==601)
                    stationImage=image.Clone(new Rectangle(12,34,400,480),image.PixelFormat);
            }
        }
    }
    bool CanBrowseSite {
        get {return page==1&&!busy&&Find("species")!=null&&Flag(Find("species"),"enabled");}
    }
    void StationPanel(Data d){
        var source=Find("species");
        Button("lookup7","查找定点",168,190,88,35,0xffffff,CanBrowseSite,"plain");
        Button("guide7",stationImage!=null?"查看站位图":"查看说明",268,190,101,35,0xffffff,!busy,"help");
        if(source!=null)PrimaryChoice("species",(string[])source["options"],(string[])source["values"],(string)source["value"],(bool)source["enabled"]);
        noteBox=R(53,285,316,59);
        RangeRow(356);
        Check("shiny",53,403,113);
        Button("filters",live?"筛选设置":"筛选条件",271,403,98,34,0xffffff,!busy,"link");
        string face=SiteText(d,"stationFace7"),trig=SiteText(d,"stationTrigger7"),reason=SiteText(d,"stationReason7"),steps=SiteText(d,"stationSteps7");
        bool open=Flag(d,"stationAuto7");
        string badge=open?(trig=="红箭头处停手"?"红箭头停手":live?"读取位置 · F8":"可自动刷闪"):reason.Contains("1009")?"同 TSV 锁闪":reason.Contains("锁闪")?"锁闪":"仅查询";
        stationSummary=string.IsNullOrEmpty(face)?badge:(face+"  ·  "+badge);
        stationSummaryColor=reason.Contains("锁闪")?0xb23329:open?0x176651:0x9b4f10;
        labels.Add(new KeyValuePair<string,Rectangle>("站位",R(53,445,72,36)));
        int y=487;
        foreach(string key in new[]{"trigger","direction"}){
            var f=Find(key);
            if(f!=null){Row(f,53,y,316,36);y+=42;}
        }
        Button("note7","查看停手要求",47,y+2,92,29,0xffffff,!busy,"plain");
        if(HasReadInfo(d)&&live)Button("readInfo7",ReadTitle(d),257,y+2,112,29,0xffffff,!busy,"plain");
        if(stationImage!=null){
            string line1=string.IsNullOrEmpty(steps)?(face+" · "+trig):steps;
            string line2=reason.Length>0?reason:(trig=="红箭头处停手"?"等黑框红箭头停手，先别按 A。":"站稳后点「查看站位图」核对画面。");
            note=line1+"\n"+line2;
        }else if(reason.Length>0)note=reason;
    }
    void PaintStation(Graphics g){
        PaintHintBox(g,noteBox,note,noteHover);
        TextOn(g,stationSummary,R(128,445,241,36),14,stationSummaryColor,false,false,TextFormatFlags.Right);
    }
    bool StationLookup(){
        DataState();
        if(!CanBrowseSite)return false;
        var f=Find("species");
        var names=(string[])f["options"];var keys=(string[])f["values"];
        var version=game;
        using(var box=new Form{Text="查找定点  ·  "+titles[Array.IndexOf(games,game)],Name="lookup7",
            StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(426,456),MaximizeBox=false,
            MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=Color.White,ShowInTaskbar=false,Font=Face(15)}){
            var query=new TextBox{AccessibleName="名称、图鉴编号或来源",Bounds=new Rectangle(18,43,390,30)};
            var list=new ListBox{AccessibleName="定点列表",Bounds=new Rectangle(18,83,390,305),IntegralHeight=false};
            var apply=new Button{Text="选择",DialogResult=DialogResult.OK,Bounds=new Rectangle(304,400,104,36)};
            var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(192,400,100,36)};
            int[] indices=null;
            Action filter=()=>{
                string q=query.Text.Trim();
                indices=Enumerable.Range(0,names.Length).Where(i=>names[i].IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||
                   keys[i].Split(':')[0].PadLeft(3,'0').Contains(q)).ToArray();
                list.BeginUpdate();
                try{
                    list.Items.Clear();
                    foreach(int i in indices)list.Items.Add(keys[i].Split(':')[0].PadLeft(3,'0')+"   "+names[i]);
                    if(indices.Length>0)list.SelectedIndex=Math.Max(0,Array.IndexOf(indices,Array.IndexOf(keys,(string)f["value"])));
                    apply.Enabled=indices.Length!=0;
                }finally{list.EndUpdate();}
            };
            query.TextChanged+=(s,e)=>filter();
            query.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down&&apply.Enabled){list.Focus();e.SuppressKeyPress=true;}};
            list.DoubleClick+=(s,e)=>{if(list.SelectedIndex>=0)apply.PerformClick();};
            box.Controls.AddRange(new Control[]{query,list,apply,cancel,new Label{Text="输入宝可梦名称、图鉴编号或来源",Bounds=new Rectangle(18,12,390,26)}});
            box.AcceptButton=apply;box.CancelButton=cancel;filter();
            if(box.ShowDialog(host)!=DialogResult.OK||list.SelectedIndex<0)return false;
            var key=keys[indices[list.SelectedIndex]];
            DataState();
            if(!CanBrowseSite||game!=version)return false;
            Edit("species",key);return true;
        }
    }
    bool ShowStation(){
        DataState();
        if(page!=1||busy)return false;
        bool photo=stationImage!=null;
        var work=Screen.FromControl(host).WorkingArea;
        int imageHeight=960;
        double scale=Math.Max(0.1,Math.Min(1.0,Math.Min((work.Width-452)/800.0,(work.Height-126)/(double)imageHeight)));
        int width=!photo?455:410+(int)(800*scale);
        int height=!photo?390:Math.Max(410,38+(int)(imageHeight*scale));
        string titleText=SiteText(state,"stationTitle7");
        if(string.IsNullOrEmpty(titleText))titleText=titles[Array.IndexOf(games,game)]+" · 定点目标";
        string face=SiteText(state,"stationFace7"),trig=SiteText(state,"stationTrigger7");
        string steps=SiteText(state,"stationSteps7"),reason=SiteText(state,"stationReason7");
        bool open=Flag(state,"stationAuto7"),locked=reason.Contains("锁闪");
        string subtitle=string.IsNullOrEmpty(face)?(open?"可自动刷闪":locked?"锁闪":"仅查询"):face+"   ·   "+trig;
        string body=(string.IsNullOrEmpty(steps)?note:steps);
        if(open){
            body+="\r\n\r\n站好后按 F8 或点「读取当前位置」，再点「查询」。选中一行可刷指定目标，取消选中可按范围寻找。遇到其他闪光也会暂停。";
            if(trig=="红箭头处停手")body+="\r\n\r\n支持简体中文、英文和日文。核对黑框里的宝可梦名称，先别按 A。换目标后请重新读取。";
            else body+="\r\n\r\n如果改过触发方式或方向，开刷前请与图中设置核对。";
        }else if(!string.IsNullOrEmpty(reason)){
            body+="\r\n\r\n"+reason;
        }
        using(var image=photo?new Bitmap(stationImage):null)
        using(var popup=new Form{Name="station7",Text="站位与操作   ·   "+titles[Array.IndexOf(games,game)],
            BackColor=Skin.C(0xf6f6f5),ForeColor=Skin.C(0x20252e),ClientSize=new Size(width,height),
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None})
        using(var titleFont=new Font("Microsoft YaHei UI",23,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var subFont=new Font("Microsoft YaHei UI",15,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var bodyFont=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var btnFont=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel)){
            var title=new Label{Text=titleText+(locked?"  ·  锁闪":""),Font=titleFont,ForeColor=locked?Color.Firebrick:Skin.C(0x20252e),
                BackColor=Color.Transparent,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
                Bounds=new Rectangle(22,18,360,44)};
            var location=new Label{Text=subtitle,Font=subFont,ForeColor=Skin.C(0x30333a),
                BackColor=Color.Transparent,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
                Bounds=new Rectangle(22,66,365,52)};
            var details=new Label{Text=body,Font=bodyFont,ForeColor=Skin.C(0x20252e),
                BackColor=Color.Transparent,UseMnemonic=false,TextAlign=ContentAlignment.TopLeft,
                Bounds=new Rectangle(22,124,photo?353:409,height-193)};
            var back=new Button{Text="返回",DialogResult=DialogResult.OK,Font=btnFont,BackColor=Color.White,ForeColor=Skin.C(0x20252e),
                FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabStop=false,UseMnemonic=false,
                Bounds=new Rectangle(22,height-62,104,38)};
            back.FlatAppearance.BorderColor=Skin.C(0xe5e5e2);back.FlatAppearance.BorderSize=1;
            back.FlatAppearance.MouseOverBackColor=Skin.C(0xfffaeb);
            popup.Controls.AddRange(new Control[]{title,location,details,back});
            if(photo){
                var frame=new Panel{BackColor=Color.White,Bounds=new Rectangle(390,19,width-410,height-38)};
                var pic=new PictureBox{Image=image,SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Fill,BackColor=Color.White,
                    AccessibleName=titleText+"实测站位图"};
                frame.Controls.Add(pic);
                popup.Controls.Add(frame);
            }
            popup.CancelButton=back;popup.AcceptButton=back;
            popup.ShowDialog(host);
        }
        return true;
    }
 }
}
