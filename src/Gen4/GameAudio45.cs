using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;

// This object belongs to one child process. No endpoint or master volume
// is ever written. A new child starts silent until its pane takes control.
internal sealed class DsSound45 {
 readonly Process child;
 readonly int id;
 readonly EventWaitHandle gate;
 readonly object io = new object();
 bool manual;
 ISimpleAudioVolume channel;
 bool mutedHere;

 public DsSound45(Process child,bool fast){
  this.child=child;
  id=child.Id;
  if(fast){
   gate=new EventWaitHandle(false,EventResetMode.ManualReset,
    @"Local\ShinyPilotManualAudio_"+id.ToString(System.Globalization.CultureInfo.InvariantCulture));
   gate.Reset();
  }
  var t=new Thread(Watch){IsBackground=true,Name="Shiny Pilot DS sound"};
  t.SetApartmentState(ApartmentState.MTA);t.Start();
 }
 internal void Set(Process current,bool allow){
  lock(io){
   bool play=allow&&current==child;
   if(manual==play)return;
   manual=play;
   if(gate!=null){
    try{if(play)gate.Set();else gate.Reset();}catch(ObjectDisposedException){}
   }else Monitor.Pulse(io);
  }
 }
 void Watch(){
  try{
   if(gate!=null){child.WaitForExit();return;}
   // DirectSound sessions can appear a little after process creation.
   // Core Audio enumeration / device changes never run on the UI thread.
   int delay=10;
   bool applied=false,hasState=false;
   while(!child.HasExited){
    try{
     bool play;
     lock(io)play=manual;
     if(channel!=null){
      int state;((IControl)channel).GetState(out state);
      if(state==2){Release(channel);channel=null;}
     }
     if(channel==null){
      channel=Find(id);
      if(channel!=null){hasState=false;mutedHere=false;}
     }
     if(channel!=null&&!child.HasExited){
      var cfg=UnifiedSettings.Current;
      bool wantSound=play&&cfg.SoundEnabled;
      float wantVol=Math.Max(0f,Math.Min(1f,cfg.Volume/100f));
      if(!hasState||wantSound!=applied){
       Guid g=Guid.Empty;
       channel.SetMute(wantSound?0:1,ref g);
       if(wantSound)channel.SetMasterVolume(wantVol,ref g);
       mutedHere=!wantSound;
       hasState=true;applied=wantSound;
      }else if(wantSound){
       Guid g=Guid.Empty;
       channel.SetMasterVolume(wantVol,ref g);
      }
     }
     lock(io)if(manual==play)Monitor.Wait(io,channel!=null?600:delay);
     delay=Math.Min(400,delay+20);
    }catch(COMException){Release(channel);channel=null;Thread.Sleep(200);}
   }
  }catch(Exception){/* Audio failure must not abort a game or a save. */}
  finally{
   if(gate!=null){lock(io){gate.Reset();gate.Dispose();}}
   Release(channel);
  }
 }
 static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
 // Query capability before writing the isolated ini. Do not let a missing
 // render device (RDP, disabled service) hold up the hidden startup window.
 internal static string Driver(){
  try{Find(0);return "2";}catch(Exception){return "0";}
 }
 static ISimpleAudioVolume Find(int pid){
  IDevices devices=null;IDevice device=null;ISessions sessions=null;IListAudio list=null;
  try{
   devices=(IDevices)new Devices();
   devices.GetDefaultAudioEndpoint(0,0,out device);
   Guid guid=typeof(ISessions).GUID;
   device.Activate(ref guid,23,IntPtr.Zero,out sessions);
   sessions.GetSessionEnumerator(out list);
   if(pid==0)return null;
   int count;list.GetCount(out count);
   for(int i=0;i<count;i++){
    IControl control;list.GetSession(i,out control);
    try{
     var details=(IProcessAudio)control;uint owner;int state;
     // S_FALSE and AUDCLNT_S_NO_SINGLE_PROCESS are not an exclusive owner.
     if(details.GetProcessId(out owner)!=0||owner!=(uint)pid)continue;
     control.GetState(out state);if(state==2)continue;
     var volume=(ISimpleAudioVolume)control;
     control=null;return volume;
    }finally{Release(control);}
   }
   return null;
  }finally{Release(list);Release(sessions);Release(device);Release(devices);}
 }
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDevices{
  void EnumAudioEndpoints();
  void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDevice{void Activate(ref Guid id,int context,IntPtr options,out ISessions ret);}
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISessions{
  void GetAudioSessionControl();void GetSimpleAudioVolume();
  void GetSessionEnumerator(out IListAudio list);
 }
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IListAudio{void GetCount(out int count);void GetSession(int number,out IControl item);}
 [ComImport,Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IControl{void GetState(out int state);}
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IProcessAudio{
  void GetState();void GetDisplayName();void SetDisplayName();void GetIconPath();void SetIconPath();
  void GetGroupingParam();void SetGroupingParam();void RegisterAudioSessionNotification();
  void UnregisterAudioSessionNotification();void GetSessionIdentifier();void GetSessionInstanceIdentifier();
  [PreserveSig]int GetProcessId(out uint pid);
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISimpleAudioVolume{
  void SetMasterVolume(float level,ref Guid context);void GetMasterVolume(out float level);void SetMute(int mute,ref Guid context);void GetMute(out int mute);
 }
}

#if GEN345 && !SIX_DESK
partial class Pilot {
 internal volatile DsSound45 sessionSound;
 internal void ConnectSound45(bool fast){
  sessionSound=null;
  try{sessionSound=new DsSound45(Ds,fast);}catch(Exception){/* Optional device. */}
 }
}
partial class Window {
 DsSound45 lastSound45;
 void RefreshSound45(bool accelerated){
  var owner=p;
  var current=owner==null?null:owner.sessionSound;
  if(current!=lastSound45){
   if(lastSound45!=null)lastSound45.Set(null,false);
   lastSound45=current;
  }
  if(current==null)return;
  // The companion is the actual play window. Keyboard focus may be on
  // the task list while a game is still running in manual mode.
  bool play=!accelerated&&!suiteAway&&!busy&&!sessionSaving&&!confirmingClose&&
   !Disposing&&!IsDisposed&&Enabled&&Visible&&gamePane!=null&&!gamePane.IsDisposed&&
   gamePane.Visible&&gamePane.WindowState!=System.Windows.Forms.FormWindowState.Minimized&&
#if FOURTH
   !closingSession&&!exporting&&!requestingSpeed&&recoveryView==null&&
#else
   !closing&&!boost&&owner.Responsive&&
#endif
   !owner.Held;
  current.Set(owner.Ds,play);
 }
}
#endif
