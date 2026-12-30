using System;
using System.Collections.Generic;

namespace ShinyPilot.Gen7 {
    internal sealed partial class Options7 {
        // Guide selection must never depend on the translated caption or on list order.
        internal bool ButtonSite {
            get { return Task==1 && Game>=2 && Source.Id>=793 && Source.Id<=799; }
        }

        internal void DescribeStation(Dictionary<string,object> state){
            if(Task!=1)return;
            var site=Source;
            string title=DB.Name(site.Id)+" · "+site.Group;
            string key=Games[Game]+"-"+SiteKey(site).Replace(':','-');
            state["stationKey7"]=key;
            state["stationTitle7"]=title;
            if(site.Locked || Game<2){
                state["stationReason7"]=Game<2?Unsupported:"剧情锁闪，无法刷闪。";
                return;
            }
            string face,trigger,tip;
            if(site.Starter){
                face="剧情固定朝向";trigger="举起后按 F8";
                tip="在 1 号道路选好"+DB.Name(site.Id)+"。等主角举起伙伴，停在下方黑框出现红箭头的画面。不要按 A，按 F8 读取。";
                tip+="日文请等「"+(site.Id==722?"モクロー":site.Id==725?"ニャビー":"アシマリ")+"に　きめた！」或「決めた！」。";
            }else if(site.Gift){
                face="↑ 面向赠送人";trigger="黑框按 A";
                if(site.Partner)tip="在皮卡丘山谷完成搭档帽活动的解锁，站在送货员下方。按小智的 TSV 1009 判闪。";
                else if(site.SurfGift)tip="面向冲浪协会柜台内的工作人员，确认领取的是会冲浪的皮卡丘。";
                else if(site.Id==803)tip="塔前先选「我知道了」（わかりました）。";
                else if(site.Id==772){face="→ 朝剧情人物";tip="前往波尼树林时，沿小路向右进入赠送剧情，等角色停在图中位置。";}
                else if(site.Id==137){face="↖ 面向研究员";tip="站在房间内白衣研究员的右下方，面朝研究员对话。";}
                else if(site.Id==142){face="↗ 面向柜台";tip="进入海洋居民之村的船屋，面向柜台右上方的训练家。";}
                else {face="← 面向复活员";tip="在化石复原所的拖车前，站在复活员右侧。先选好对应化石，核对黑框中的宝可梦。";}
                if(site.Id==803)tip+="黑框显示「得到了毒贝比！」或「ベベノムを もらった！」时别按 A，按 F8。队伍留一格。";
                else tip+="队伍留一格。收到宝可梦的黑框出现红箭头时停下，先别按 A。";
            }else if(site.Berry){
                face="↑ 面向树果堆";trigger="提示后按 A";
                tip="在波尼原野海边，从树果堆下方调查。出现有宝可梦跳出的提示后，停在红箭头处。只有树果就换一堆。";
            }else if(site.Id==805||site.Id==806){
                face="草丛内不限朝向";trigger="使用甜甜蜜";
                tip="确认波尼树林的异兽事件仍在进行。进入图中草丛后打开菜单，准备从背包使用甜甜蜜。普通遇敌不算目标。";
            }else if(ButtonSite){
                face="↑ 面向目标";trigger="原地按 A";
                tip=site.Id==797?"从事件圈外往上走到边缘，在两根巨臂之间停稳，面向铁火辉夜。":
                    site.Id==798?"对准树根正前方的纸御剑。它很小，正面可能被主角挡住。":
                    "走到"+DB.Name(site.Id)+"正下方的互动距离，面朝目标停稳。";
                tip+="先不要按 A，读取后由工具按 A 触发。";
            }else{
                face="↑ 面向上方";trigger="向上移动 32 帧";
                string landmark;
                switch(site.Id){
                    case 144:case 145:case 146:case 249:case 250:case 384:case 488:case 641:case 642:case 645:landmark="云海前的岩台";break;
                    case 245:case 380:case 381:case 382:case 480:case 481:case 482:case 646:landmark="瀑布前的浅水区";break;
                    case 377:case 378:case 379:case 383:case 485:case 486:case 487:landmark="深色岩壁前";break;
                    default:landmark="紫色岩壁前";break;
                }
                tip="到达对应的究极空间后，在"+landmark+"对齐画面中线。停在触发线前，先别往前走。工具从这里向上移动，实测单程 32 帧。";
            }
            state["stationFace7"]=face;
            state["stationTrigger7"]=trigger;
            state["stationSteps7"]=tip;
            var block=RunBlock;
            state["stationReason7"]=block??"";
            state["stationAuto7"]=block==null;
            state["stationPhoto7"]="station7."+key+".png";
        }
    }
}
