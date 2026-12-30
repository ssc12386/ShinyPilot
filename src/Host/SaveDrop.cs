using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Shared by the picker and both game windows. A drop is always a single copy,
// never a move. The target window validates the complete save before switching.
sealed class SaveDrop : NativeWindow {
 readonly Form owner;
 readonly Action<string> receive;
 const int CopyData=0x004A,Tag=0x53504431;
 const string ParentKey="SHINYPILOT_PICKER";
 [StructLayout(LayoutKind.Sequential)] struct Payload {
  public IntPtr tag;
  public int size;
  public IntPtr text;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr SendMessageTimeout(IntPtr window,int msg,IntPtr sender,ref Payload data,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
 internal static void Attach(Form form,Action<string> receive){
  new SaveDrop(form,receive);
 }
 SaveDrop(Form form,Action<string> action){
  owner=form;receive=action;
  owner.AllowDrop=true;
  owner.DragEnter+=Drag;
  owner.DragOver+=Drag;
  owner.DragDrop+=(s,e)=>{
   e.Effect=DragDropEffects.None;
   var files=Files(e);
   if(files==null)return;
   e.Effect=DragDropEffects.Copy;
   Queue(files[0]);
  };
  owner.HandleCreated+=(s,e)=>AssignHandle(owner.Handle);
  owner.HandleDestroyed+=(s,e)=>{if(Handle!=IntPtr.Zero)ReleaseHandle();};
  if(owner.IsHandleCreated)AssignHandle(owner.Handle);
#if !PILOT_TEST && !RESIDENT
  if(Assembly.GetEntryAssembly()==typeof(SaveDrop).Assembly){
   var args=Environment.GetCommandLineArgs();
   if(args.Length>1)owner.Shown+=(s,e)=>{
    if(args.Length==2)Queue(args[1]);
    else MessageBox.Show(owner,"一次只能打开一个 .sav 或 .dsv 存档。","导入存档");
   };
  }
#endif
 }
 void Queue(string path){
  owner.BeginInvoke((Action)(()=>{
   if(!owner.IsDisposed&&!owner.Disposing&&owner.Enabled)receive(path);
  }));
 }
 static bool Supported(string path){
#if GEN345
  if(Gen34Save.SixthName(path))return true;
#endif
  return !string.IsNullOrWhiteSpace(path)&&(path.EndsWith(".sav",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".dsv",StringComparison.OrdinalIgnoreCase));
 }
 static string[] Files(DragEventArgs e){
  if(e.Data==null||(e.AllowedEffect&DragDropEffects.Copy)==0)return null;
  try{
   var a=e.Data.GetData(DataFormats.FileDrop,false) as string[];
   return a!=null&&a.Length==1&&Supported(a[0])?a:null;
  }catch(ExternalException){return null;}
 }
 static void Drag(object sender,DragEventArgs e){
  e.Effect=Files(e)==null?DragDropEffects.None:DragDropEffects.Copy;
 }
 // Only inspect format markers here. The correct generation's normal reader
 // checks block checksums and cartridge compatibility on every full import.
 internal static int Generation(string path){
  if(!Supported(path))throw new InvalidDataException("请拖入单个 .sav 或 .dsv 游戏存档。");
  if(!File.Exists(path))throw new FileNotFoundException("找不到这个存档，请确认文件仍在原位置。");
  using(var r=new BinaryReader(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))){
   var s=r.BaseStream;
   if(s.Length==524288+122){
    s.Position=s.Length-36;
    bool valid=r.ReadUInt32()==524288;
    s.Position=s.Length-16;
    if(!valid||Encoding.ASCII.GetString(r.ReadBytes(16))!="|-DESMUME SAVE-|")throw new InvalidDataException("DSV 文件尾不完整，请重新导出游戏存档。");
   }else if(s.Length!=524288)throw new InvalidDataException("请使用 512 KB 存档或完整的 DeSmuME 存档。即时存档无法导入。");
   foreach(int len in new[]{0xcf2c,0xf628,0xc100})
    for(int slot=0;slot<=0x40000;slot+=0x40000){
     s.Position=slot+len-12;
     if(r.ReadInt32()==len&&r.ReadUInt32()==0x20060623&&r.ReadUInt16()==0)return 4;
    }
#if !GEN34
   s.Position=0x1941f;
   int version=r.ReadByte();
   if(version>=20&&version<=23)return 5;
#endif
  }
#if GEN345
  throw new InvalidDataException("未识别出第三、第四或第五世代的游戏存档，请在游戏内保存后再导入。");
#elif GEN34
  throw new InvalidDataException("没有识别到三代或四代游戏存档，请检查文件。");
#else
  throw new InvalidDataException("没有识别到四代或五代游戏存档，请检查文件。");
#endif
 }
 internal static string Argument(string path){
  if(path==null)return "";
  path=Path.GetFullPath(path);
  if(!Supported(path)||path.IndexOf('"')>=0)throw new InvalidDataException("请选择 .sav 或 .dsv 存档。");
  return "\""+path+"\"";
 }
 internal static void SetPicker(System.Diagnostics.ProcessStartInfo start,IntPtr picker){
  start.EnvironmentVariables[ParentKey]=System.Diagnostics.Process.GetCurrentProcess().Id+" "+picker.ToInt64();
 }
 internal static bool Forward(IntPtr target,string path){
  string value=Path.GetFullPath(path);
  var data=new Payload{tag=new IntPtr(Tag),size=(value.Length+1)*2,text=Marshal.StringToHGlobalUni(value)};
  try{
   IntPtr accepted;
   return SendMessageTimeout(target,CopyData,IntPtr.Zero,ref data,2,2500,out accepted)!=IntPtr.Zero&&accepted==new IntPtr(1);
  }finally{Marshal.FreeHGlobal(data.text);}
 }
 internal static void OtherGeneration(string path,int generation){
  var pair=(Environment.GetEnvironmentVariable(ParentKey)??"").Split(' ');
  int pid,current;long window;
  if(pair.Length==2&&int.TryParse(pair[0],out pid)&&long.TryParse(pair[1],out window)){
   var target=new IntPtr(window);
   if(GetWindowThreadProcessId(target,out current)!=0&&current==pid&&Forward(target,path))return;
  }
  throw new InvalidDataException("这是第"+(generation==4?"四":"五")+"世代存档，请把它拖到整合版首页。");
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==CopyData&&m.LParam!=IntPtr.Zero){
   var d=(Payload)Marshal.PtrToStructure(m.LParam,typeof(Payload));
   if(d.tag==new IntPtr(Tag)){
    m.Result=IntPtr.Zero;
    if(!owner.Enabled||owner.Disposing||d.text==IntPtr.Zero||d.size<4||d.size>65536||(d.size&1)!=0)return;
    string path=Marshal.PtrToStringUni(d.text,d.size/2);
    if(path[path.Length-1]!=0||path.IndexOf('\0')!=path.Length-1)return;
    path=path.Substring(0,path.Length-1);
    if(!Supported(path))return;
    Queue(path);
    m.Result=new IntPtr(1);return;
   }
  }
  base.WndProc(ref m);
 }
}
