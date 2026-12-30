// One constructor sequence for a direct open and the resident workbench.
// All calls, including disposing an unfinished sequence, stay on the form's STA.
using System;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Window {
    IEnumerator<int> startupSteps;
    internal Window(bool hiddenEmulator):this(hiddenEmulator,false){}
    Window(bool hiddenEmulator,bool staged){
        this.hiddenEmulator=hiddenEmulator;
        startupSteps=BuildDesktop().GetEnumerator();
        Disposed+=(s,e)=>{
            if(startupSteps==null)return;
            startupSteps.Dispose();startupSteps=null;
            tips.Dispose();
            if(ball!=null&&ball.Image!=null)ball.Image.Dispose();
            smallRow.Dispose();regularRow.Dispose();
#if !FOURTH
            timer.Dispose();deskTitle.Dispose();
#endif
        };
        if(!staged)while(!AdvanceDesk()){}
    }
    public static Form BeginDesk(){return new Window(false,true);}
    public bool AdvanceDesk(){
        if(startupSteps==null)return true;
        if(startupSteps.MoveNext())return false;
        startupSteps.Dispose();startupSteps=null;return true;
    }
    public void RestoreEmptyDesk(){
        if(workspace==null||p.Live||busy)throw new InvalidOperationException("任务正在运行，无法切换配置。");
        workspace.RestoreNavigation();
        if(page==1)workspace.PickStarter(0);
        workspace.Reflow();
    }
}
