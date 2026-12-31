// First-run content for the unbundled edition. Hosted in the existing desk.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class LocalPicker:Form {
    static readonly Color Ink=Color.FromArgb(36,38,43),Muted=Color.FromArgb(85,94,107),Gold=Color.FromArgb(255,207,66);
    readonly LocalCatalog catalog;
    readonly Dictionary<string,LocalCatalog.Game> available=new Dictionary<string,LocalCatalog.Game>(LocalCatalog.PathComparer);
    readonly Dictionary<string,LocalCatalog.Game> selected=new Dictionary<string,LocalCatalog.Game>();
    readonly List<string> issues=new List<string>();
    readonly ListView list=new ListView();
    readonly TextBox search=new TextBox();
    readonly ComboBox generations=new ComboBox();
    readonly Label count=new Label(),summary=new Label(),empty=new Label(),foot=new Label();
    readonly Button apply=new Button(),skip=new Button(),addFile=new Button(),addFolder=new Button(),selectAll=new Button(),details=new Button();
    readonly Panel heading=new Panel(),bar=new Panel(),bottom=new Panel();
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    bool changing,processing,busySave;
    internal bool IsSaving {get{return busySave;}}
    internal Action<bool> Finish;
    static Font Ui(float size,bool bold=false){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    static Label TextLine(Control parent,string text,int x,int y,int width,int height,int size,bool bold=false){
       var l=new Label{AutoEllipsis=true,Text=text,ForeColor=Ink,Font=Ui(size,bold),TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
       parent.Controls.Add(l);l.SetBounds(x,y,width,height);return l;
    }
    void Style(Button b,Control owner,string title,bool primary=false){
       b.Text=title;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=primary?0:1;
       b.FlatAppearance.BorderColor=Color.FromArgb(214,218,225);
       b.BackColor=primary?Gold:Color.White;b.ForeColor=Ink;b.Font=Ui(14,primary);
       b.EnabledChanged+=(s,e)=>{
          b.BackColor=b.Enabled?(primary?Gold:Color.White):Color.FromArgb(234,236,239);
          b.ForeColor=b.Enabled?Ink:Muted;
       };
       b.Cursor=Cursors.Hand;owner.Controls.Add(b);
    }
    internal LocalPicker(LocalCatalog games){
       catalog=games;
       DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;TopLevel=false;FormBorderStyle=FormBorderStyle.None;
       ShowInTaskbar=false;BackColor=Color.White;ForeColor=Ink;Font=Ui(14);Name="LocalPicker";
       Controls.AddRange(new Control[]{heading,bar,list,count,empty,foot,bottom});
       heading.BackColor=Ink;
       var icon=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};icon.SetBounds(25,18,30,30);heading.Controls.Add(icon);
       using(var brand=Icon.ExtractAssociatedIcon(typeof(ResidentHost).Assembly.Location))if(brand!=null)icon.Image=brand.ToBitmap();
       Disposed+=(s,e)=>{stop.Cancel();stop.Dispose();if(icon.Image!=null)icon.Image.Dispose();};
       TextLine(heading,"Shiny Pilot",65,8,145,48,21,true).ForeColor=Color.White;
       TextLine(heading,"本机游戏",222,8,172,48,17,true).ForeColor=Gold;
       var mark=TextLine(heading,"精简版   /   第三至第七世代",0,8,284,48,13);
       mark.TextAlign=ContentAlignment.MiddleRight;mark.ForeColor=Color.FromArgb(215,219,225);
       bar.BackColor=Color.White;
       TextLine(bar,"选择第三至第七世代游戏",0,5,310,38,21,true);
       summary.ForeColor=Muted;summary.AutoEllipsis=true;summary.TextAlign=ContentAlignment.MiddleLeft;bar.Controls.Add(summary);
       Style(addFile,bar,"选择文件");Style(addFolder,bar,"扫描文件夹",true);
       addFile.Name="selectFiles";addFolder.Name="scanFolder";
       addFile.Click+=(s,e)=>PickFiles();addFolder.Click+=(s,e)=>PickFolder();
       generations.DropDownStyle=ComboBoxStyle.DropDownList;generations.Items.AddRange(new[]{"全部世代","第三世代","第四世代","第五世代","第六世代","第七世代"});
       generations.SelectedIndex=0;generations.SelectedIndexChanged+=(s,e)=>RefreshList();
       search.Name="findGame";search.Font=Ui(15);search.TextChanged+=(s,e)=>RefreshList();
       bar.Controls.Add(generations);bar.Controls.Add(search);
       TextLine(bar,"查找",156,70,47,32,14).ForeColor=Muted;Style(selectAll,bar,"全选当前列表");
       selectAll.Click+=(s,e)=>{
          bool all=list.Items.Count>0&&list.CheckedItems.Count==list.Items.Cast<ListViewItem>().Select(x=>((LocalCatalog.Game)x.Tag).Key).Distinct().Count();
          foreach(var group in list.Items.Cast<ListViewItem>().Select(row=>(LocalCatalog.Game)row.Tag).GroupBy(g=>g.Key)){
             if(all)selected.Remove(group.Key);
             else{
                LocalCatalog.Game chosen;
                if(!selected.TryGetValue(group.Key,out chosen)||!group.Contains(chosen))selected[group.Key]=group.First();
             }
          }
          RefreshList();
       };
       list.Name="localGames";list.CheckBoxes=true;list.FullRowSelect=true;list.GridLines=false;list.View=View.Details;
       list.HideSelection=false;list.MultiSelect=false;list.BorderStyle=BorderStyle.FixedSingle;list.ShowItemToolTips=true;
       list.HeaderStyle=ColumnHeaderStyle.Nonclickable;list.Font=Ui(14);
       list.Columns.Add("  世代",123);list.Columns.Add("游戏",151);list.Columns.Add("版本",85);list.Columns.Add("大小",91);list.Columns.Add("文件名和所在目录",320);
       var heights=new ImageList{ImageSize=new Size(1,33),ColorDepth=ColorDepth.Depth32Bit};
       list.SmallImageList=heights;list.Disposed+=(s,e)=>heights.Dispose();
       list.ItemChecked+=(s,e)=>{
           if(changing||e.Item.Tag==null)return;
           var g=(LocalCatalog.Game)e.Item.Tag;
           changing=true;
           try{
               if(e.Item.Checked){
                  selected[g.Key]=g;
                  foreach(ListViewItem other in list.Items)if(other!=e.Item&&other.Checked&&((LocalCatalog.Game)other.Tag).Key==g.Key)other.Checked=false;
               }else{LocalCatalog.Game picked;if(selected.TryGetValue(g.Key,out picked)&&picked==g)selected.Remove(g.Key);}
           }finally{changing=false;}
           UpdateCount();
       };
       empty.TextAlign=ContentAlignment.MiddleCenter;empty.ForeColor=Muted;empty.Font=Ui(15);
       count.Font=Ui(14,true);count.TextAlign=ContentAlignment.MiddleLeft;
       foot.ForeColor=Muted;foot.AutoEllipsis=true;foot.TextAlign=ContentAlignment.MiddleLeft;
       foot.Text="可用 .gba、.nds 和未加密的 .3ds、.cci、.cxi。另支持 X / Y 的未加密 .cia。压缩包请先解压。";
       bottom.BackColor=Color.FromArgb(247,248,250);
       Style(apply,bottom,"使用选中游戏",true);Style(skip,bottom,"稍后再选");Style(details,this,"查看未识别项");
       skip.Name="skip";apply.Name="apply";details.Visible=false;
       details.Click+=(s,e)=>MessageBox.Show(TopLevelControl,String.Join(Environment.NewLine,issues.Take(12))+(issues.Count>12?"\r\n还有 "+(issues.Count-12)+" 项未显示。":""),"未识别的文件",MessageBoxButtons.OK,MessageBoxIcon.Information);
       var tip=TextLine(bottom,"太阳、月亮目前仅支持离线查找。Ctrl + Shift + R 可管理游戏。",25,9,462,48,13);
       tip.ForeColor=Muted;
       apply.Click+=(s,e)=>Commit();
       skip.Click+=(s,e)=>{if(!busySave){stop.Cancel();Finish(false);}};
       AllowDrop=true;DragEnter+=(s,e)=>{if(!processing&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
       DragDrop+=(s,e)=>{if(!processing)Scan((string[])e.Data.GetData(DataFormats.FileDrop));};
       Action layout=()=>{
          int w=ClientSize.Width,h=ClientSize.Height;if(w<630||h<420)return;
          heading.SetBounds(0,0,w,64);mark.Left=w-mark.Width-26;
          bar.SetBounds(26,76,w-52,113);int bw=bar.Width;
          addFile.SetBounds(bw-248,3,112,36);addFolder.SetBounds(bw-126,3,126,36);
          summary.SetBounds(1,42,bw-6,25);generations.SetBounds(0,74,132,29);
          search.SetBounds(200,74,Math.Min(320,bw-360),30);selectAll.SetBounds(bw-122,71,122,32);
          list.SetBounds(26,191,w-52,h-327);list.Columns[4].Width=Math.Max(128,list.ClientSize.Width-481);
          empty.SetBounds(48,235,w-96,Math.Max(42,h-399));
          count.SetBounds(26,h-130,w-255,29);details.SetBounds(w-173,h-129,147,29);
          foot.SetBounds(26,h-100,w-50,26);
          bottom.SetBounds(0,h-66,w,66);tip.Width=w-360;
          skip.SetBounds(w-303,13,111,40);apply.SetBounds(w-179,13,153,40);
       };
       Resize+=(s,e)=>layout();
       Shown+=(s,e)=>{layout();Scan(null);};
       foreach(string key in catalog.Lost)issues.Add(key+"  文件已移动或不再可用。请重新选择。");
       foreach(var g in catalog.Selected.Values){available[g.File]=g;selected[g.Key]=g;}
       KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape&&skip.Enabled){e.Handled=true;skip.PerformClick();}};
       layout();
    }
    void PickFiles(){
       using(var d=new OpenFileDialog{Title="选择游戏文件",Multiselect=true,CheckFileExists=true,
         Filter="游戏文件|*.gba;*.nds;*.3ds;*.cci;*.cxi;*.cia;*.rom;*.bin|所有文件|*.*"})
          if(d.ShowDialog(TopLevelControl)==DialogResult.OK)Scan(d.FileNames);
    }
    void PickFolder(){
       using(var d=new FolderBrowserDialog{Description="选择存放游戏的文件夹，自动识别其中的版本",ShowNewFolderButton=false})
          if(d.ShowDialog(TopLevelControl)==DialogResult.OK)Scan(new[]{d.SelectedPath});
    }
    void Busy(bool value){
       processing=value;UseWaitCursor=value;
       addFile.Enabled=addFolder.Enabled=generations.Enabled=search.Enabled=list.Enabled=!value;
       skip.Enabled=!busySave;details.Enabled=!value;UpdateCount();
    }
    async void Scan(string[] files){
       if(processing||IsDisposed)return;
       Busy(true);summary.Text="正在识别本机游戏版本…";
       if(list.Items.Count==0){empty.Text="正在查找已解压的游戏文件…";empty.Visible=true;empty.BringToFront();}
       try{
           var token=stop.Token;
           var report=await Task.Run(()=>catalog.Scan(files,token));
           if(IsDisposed||token.IsCancellationRequested)return;
           int found=0;
           var explicitPaths=new HashSet<string>(files??new string[0],LocalCatalog.PathComparer);
           foreach(var group in report.Games.GroupBy(g=>g.Key)){
               foreach(var game in group){
                   if(available.ContainsKey(game.File))continue;
                   available.Add(game.File,game);found++;
               }
               var direct=group.Where(g=>explicitPaths.Contains(g.File)).ToArray();
               if(direct.Length==1)selected[group.Key]=available[direct[0].File];
               else if((catalog.Selected.Count==0||files!=null)&&!selected.ContainsKey(group.Key)&&
                       !catalog.Lost.Contains(group.Key)&&group.Count()==1)
                   selected[group.Key]=available[group.Single().File];
           }
           issues.AddRange(report.Invalid);
           if(report.Truncated)issues.Add("文件较多，请选择更具体的游戏文件夹继续扫描。");
           summary.Text=files!=null&&found==0?"这次没有找到新文件。可拖入解压后的游戏，或换一个文件夹。":
              "将游戏放进程序旁的 ROM 文件夹，启动时自动添加新版本。可拖入文件或文件夹。";
           if(files!=null){generations.SelectedIndex=0;search.Clear();}
           RefreshList();
       }catch(OperationCanceledException){}catch(Exception ex){if(!IsDisposed){summary.Text="未完成识别。"+ex.GetBaseException().Message;RefreshList();}}
       finally{if(!IsDisposed)Busy(false);}
    }
    void RefreshList(){
       string query=search.Text.Trim();int gen=generations.SelectedIndex+2;
       changing=true;list.BeginUpdate();
       try{
           list.Items.Clear();
           foreach(var g in available.Values.OrderBy(x=>x.Gen).ThenBy(x=>LocalCatalog.Index(x)).ThenBy(x=>x.Language).ThenByDescending(x=>x.Saved).ThenBy(x=>x.File)){
               if(gen>2&&g.Gen!=gen||query!=""&&g.Searchable.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
               string folder=Path.GetDirectoryName(g.File);
               string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
               if(!String.IsNullOrEmpty(desktop)&&folder.StartsWith(desktop+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                   folder="桌面"+folder.Substring(desktop.Length);
               string file=Path.GetFileName(g.File)+"     "+folder;
               var item=new ListViewItem(new[]{"第"+"〇一二三四五六七"[g.Gen]+"世代",g.Title,g.Language,Math.Round(g.Size/1048576.0)+" MB",file}){Tag=g,ToolTipText=g.File};
               LocalCatalog.Game picked;item.Checked=selected.TryGetValue(g.Key,out picked)&&picked==g;
               if(list.Items.Count%2==1)item.BackColor=Color.FromArgb(248,249,251);
               list.Items.Add(item);
           }
       }finally{list.EndUpdate();changing=false;}
       empty.Visible=list.Items.Count==0;
       if(empty.Visible){empty.Text=available.Count>0?"没有匹配的游戏，请调整搜索条件。":"还没找到游戏文件\r\n\r\n点击右上角「扫描文件夹」，或把自己的游戏文件拖到这里。";empty.BringToFront();}
       UpdateCount();
    }
    void UpdateCount(){
       count.Text="共找到 "+available.Count+" 个文件     已选 "+selected.Count+" 个版本"+(issues.Count==0?"":"     "+issues.Count+" 项未识别");
       apply.Enabled=!processing&&selected.Count>0;
       selectAll.Enabled=!processing&&list.Items.Count>0;
       selectAll.Text=list.Items.Count>0&&list.CheckedItems.Count==list.Items.Cast<ListViewItem>().Select(i=>((LocalCatalog.Game)i.Tag).Key).Distinct().Count()?"取消全选":"全选当前列表";
       details.Visible=issues.Count>0;
    }
    async void Commit(){
       if(processing||selected.Count==0)return;
       var input=selected.Values.ToArray();busySave=true;Busy(true);summary.Text="正在核对所选文件并保存位置…";
       bool saved=false;
       try{await Task.Run(()=>catalog.Save(input));saved=true;}
       catch(Exception ex){summary.Text=ex.GetBaseException().Message;}
       finally{busySave=false;if(!IsDisposed)Busy(false);}
       if(saved&&!IsDisposed)Finish(true);
    }
}

internal sealed partial class ResidentHost {
    const int OpenRomsCommand=0x1970;
    const int OpenRomsMessage=0x8000+0x0576;
    [DllImport("user32.dll")]static extern IntPtr GetSystemMenu(IntPtr hwnd,bool restore);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool AppendMenu(IntPtr menu,int flags,IntPtr id,string caption);
    [DllImport("user32.dll",EntryPoint="PostMessageW")]static extern bool PostLocalMessage(IntPtr hwnd,int message,IntPtr a,IntPtr b);
    static readonly LocalCatalog localFiles=new LocalCatalog();
    LocalPicker localDialog;
    bool showLocal,readingLocal;
    static void ConfigureLocal(){
       Environment.SetEnvironmentVariable("SHINYPILOT_GAME_LIBRARY",null);
       if(!String.IsNullOrEmpty(QA)){
          Directory.CreateDirectory(QA);
          if(Environment.GetEnvironmentVariable("SP_DRIVER")=="disposable"){
              localFiles.ReadSaved();localFiles.Apply();
          }
       }
       AppDomain.CurrentDomain.SetData("ShinyPilot.RememberLocal",(Action<string,string>)RememberLocal);
    }
    static void RememberLocal(string key,string path){
       try{
           var picked=LocalCatalog.Inspect(path,"已选");
           if(picked.Key!=key)return;
           LocalCatalog.Game current;
           if(localFiles.Selected.TryGetValue(key,out current)&&LocalCatalog.PathComparer.Equals(current.File,picked.File))return;
           localFiles.Register(picked);localFiles.Apply();
       }catch(Exception ex){Trace("local file preference "+ex.GetBaseException().Message);}
    }
    static bool OnLocalArgs(ref string[] args){
       if(args.Length==1&&String.Equals(args[0],"--roms",StringComparison.OrdinalIgnoreCase)){args=new string[0];return true;}
       return false;
    }
    static void PostLocal(IntPtr h){PostLocalMessage(h,OpenRomsMessage,IntPtr.Zero,IntPtr.Zero);}
    string folderImportMessage="";
    void InstallLocal(bool ask){
       showLocal=ask;
       HandleCreated+=(s,e)=>{
          var sys=GetSystemMenu(Handle,false);
          if(sys!=IntPtr.Zero){
             AppendMenu(sys,0x800,IntPtr.Zero,null);
             AppendMenu(sys,0,(IntPtr)OpenRomsCommand,"管理本机游戏\tCtrl+Shift+R");
          }
       };
    }
    protected override void WndProc(ref Message m){
       if(m.Msg==OpenRomsMessage||m.Msg==0x112&&(m.WParam.ToInt64()&0xfff0)==OpenRomsCommand){
          if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(EditLocal));
          return;
       }
       base.WndProc(ref m);
    }
    // Ctrl+Shift+R shares the host's one ProcessCmdKey handler.
    void EditLocal(){
       if(localDialog!=null){localDialog.BringToFront();localDialog.Focus();return;}
       if(readingLocal||closing||moving||IsDisposed)return;
       if(pages.Values.Any(m=>m.Live||m.Busy)){
           MessageBox.Show(this,"请先保存并关闭正在运行的游戏，再管理本机文件。","本机游戏",MessageBoxButtons.OK,MessageBoxIcon.Information);
           return;
       }
       ShowLocal(Current,null,false);
    }
    async void LocalStart(int gen,string save){
       readingLocal=true;
       try{
          await Task.Run(()=>{
              localFiles.ReadSaved();
              folderImportMessage=localFiles.StartupImport();
          });
          if(IsDisposed||Disposing||closing)return;
          localFiles.Apply();
          if(showLocal)ShowLocal(gen,save,true);
          else Navigate(gen,save);
          if(!String.IsNullOrEmpty(folderImportMessage)){
             Trace(folderImportMessage);
             if(!showLocal&&!IsDisposed&&!closing){
                FolderNotice(folderImportMessage);
             }
          }
       }catch(Exception ex){if(!IsDisposed)Report(ex);}
       finally{readingLocal=false;}
    }
    string PreferredNavigation(int n,string nav,string save){
       if(n==7||Page(n)!=null||!String.IsNullOrWhiteSpace(save))return nav;
       string[] p=nav.Split(':');if(p.Length!=3)return nav;
       var games=localFiles.Selected.Values.Where(g=>g.Gen==n).OrderBy(g=>LocalCatalog.Index(g)).ToList();
       if(games.Count==0)return nav;
       int wanted;bool named=Int32.TryParse(p[2],out wanted);
       var byLanguage=games.Where(g=>n==6||(p[0]=="jp")==g.Key.EndsWith("J")).ToList();
       if(byLanguage.Count==0)byLanguage=games;
       var choice=byLanguage.FirstOrDefault(g=>named&&LocalCatalog.Index(g)==wanted)??byLanguage.First();
       if(n!=6)p[0]=choice.Key.EndsWith("J")?"jp":"us";
       p[2]=LocalCatalog.Index(choice).ToString();
       return String.Join(":",p);
    }
    void ShowLocal(int gen,string save,bool opening){
        if(localDialog!=null||closing||IsDisposed)return;
        var dialog=localDialog=new LocalPicker(localFiles);
        dialog.Dock=DockStyle.Fill;
        dialog.Finish=changed=>{
           if(localDialog!=dialog)return;
           localDialog=null;
           view.Controls.Remove(dialog);dialog.Dispose();
           try{
              if(changed){
                  localFiles.Apply();
                  if(!opening)RefreshLocalChoices();
                  if(opening&&save==null&&!localFiles.Selected.Values.Any(g=>g.Gen==gen))
                     gen=localFiles.Selected.Values.Select(g=>g.Gen).DefaultIfEmpty(gen).Max();
              }
              if(opening)Navigate(gen,save);
              else if(Active!=null){Active.Body.BringToFront();Active.Body.Focus();if(bench!=null){bench.RefreshSafe();bench.Raise();}}
           }catch(Exception e){Report(e);}
        };
        view.Controls.Add(dialog);dialog.BringToFront();dialog.Show();dialog.Focus();
    }
    void RefreshLocalChoices(){
       // All running sessions are protected by EditLocal. Keep already visited
       // pages, controls, filters, and player work; update only their local paths.
       foreach(int n in new[]{4,5,6}){
           var page=Page(n);
           if(page==null||page.Body.IsDisposed||page.Live||page.Busy||page.Call("setup")=="1")continue;
           var f=page.Body;
           var t=f.GetType();
           const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
           if(n==6)t.GetField("rom",flags).SetValue(f,null);
           else if(n==4){
              t.GetMethod("LocateGame",flags).Invoke(f,null);
              t.GetMethod("RefreshWorkspace",flags).Invoke(f,null);
           }else{
              var lib=(Dictionary<string,string>)t.GetField("library",flags).GetValue(f);
              lib.Clear();
              foreach(var item in localFiles.Selected.Values.Where(g=>g.Gen==5))lib[item.Key]=item.File;
              t.GetField("rom",flags).SetValue(f,t.GetMethod("ResolveGame",flags).Invoke(f,null));
              t.GetMethod("RefreshWorkspace",flags).Invoke(f,null);
           }
       }
#if HAS_STANDBY
       DisposeUnvisited();
#if SESSION_SETUP
       PrepareControllers();
#endif
#endif
    }
}
