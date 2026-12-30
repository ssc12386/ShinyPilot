using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class ResidentHost {
 // Tk owns its model. Exchange a snapshot asynchronously; the window
 // thread never calls tkinter, and the Tk thread never touches controls.
 // Both the pre-connection and the live Tk layout use the same native
 // ID editor. Keep its text padding and baseline unchanged at hand-off.
 static Rectangle ThirdIdText(Rectangle r,float unit){
    int pad=(int)Math.Round(11*unit);
    int line=Math.Min(r.Height-4,(int)Math.Round(21*unit));
    return new Rectangle(r.X+pad,r.Y+(r.Height-line)/2,Math.Max(1,r.Width-2*pad),line);
 }
 sealed class ThirdBinding {
    readonly ResidentHost host;
    readonly Module owner;
    readonly Action<string> post;
    readonly Dictionary<int,string[]> cache=new Dictionary<int,string[]>();
    readonly HashSet<int> unavailable=new HashSet<int>();
    readonly Dictionary<string,int> editing=new Dictionary<string,int>();
    readonly Dictionary<string,string> localText=new Dictionary<string,string>();
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=1024*1024,RecursionLimit=18};
    string waiting,revision="";
    int sequence,ask=-1,requestSeq,commandSeq,draw;
    Data state;
    internal ThirdBinding(ResidentHost h,Module m,Action<string> enqueue){host=h;owner=m;post=enqueue;}
    internal bool Launching {get{return commandSeq!=0;}}
    internal void Receive(string raw){
       if(String.IsNullOrEmpty(raw)||raw.Length>1024*1024)return;
       Interlocked.Exchange(ref waiting,raw);
       host.WorkbenchChanged(owner);
    }
    static object[] ArrayAt(Data d,string k){
       object value;
       return d.TryGetValue(k,out value)&&value is object[]?(object[])value:new object[0];
    }
    static int[] Ints(Data d,string k){return ArrayAt(d,k).Select(t=>Convert.ToInt32(t)).ToArray();}
    static Rectangle Box(Data d,string k){
       var r=Ints(d,k);
       if(r.Length!=4||r.Any(x=>x<0||x>65535))return Rectangle.Empty;
       return new Rectangle(r[0],r[1],r[2],r[3]);
    }
    static Data[] Widgets(Data source,string k){
       var result=ArrayAt(source,k).Cast<Data>().ToArray();
       foreach(var row in result){
          var r=Box(row,"box");
          if(k=="inputs"&&r.Height>20){
             row["outline"]=r;
             // Tk supplies the outline rectangle for its Entry. Leave an
             // inset and position the same native editor used by the DS.
             int h=Math.Min(22,r.Height-4);
             r=source.ContainsKey("idProfile")?ThirdIdText(r,Convert.ToSingle(source["unit"])):
               new Rectangle(r.X+5,r.Y+(r.Height-h)/2,Math.Max(1,r.Width-10),h);
          }
          row["box"]=r;
          if(k=="buttons"){
             int rgb=Convert.ToInt32(row["color"]);
             if(rgb==0xffcd42)row["color"]=0xffcf42;
             if(rgb==0x25272d)row["color"]=0x24262b;
             if((string)row["key"]=="filter")row["kind"]="link";
          }
       }
       return result;
    }
    Data Read(){
       string raw=Interlocked.Exchange(ref waiting,null);
       if(raw==null)return state;
       var d=(Data)json.DeserializeObject(raw);
       string version=(string)d["version"];
       bool changed=revision!=version;
       if(changed){
          cache.Clear();unavailable.Clear();ask=-1;
          if(revision.LastIndexOf('.')<0||version.LastIndexOf('.')<0||
              revision.Substring(0,revision.LastIndexOf('.'))!=version.Substring(0,version.LastIndexOf('.'))){
             editing.Clear();localText.Clear();
          }
          revision=version;
       }
       int ack=(int)d["ack"];
       if(ack>=commandSeq)commandSeq=0;
       if(ack>=requestSeq)ask=-1;
       var cols=ArrayAt(d,"labels").Cast<string>().ToArray();
       d["labels"]=cols;
       d["widths"]=Ints(d,"widths");
       d["inputs"]=Widgets(d,"inputs");
       d["buttons"]=Widgets(d,"buttons");
       d["unit"]=Convert.ToSingle(d["unit"]);
       foreach(var field in (Data[])d["inputs"]){
          string key=(string)field["key"];
          int seq;
          if(!editing.TryGetValue(key,out seq))continue;
          if(seq>ack)field["text"]=localText[key];
          else{editing.Remove(key);localText.Remove(key);}
       }
       foreach(string key in new[]{"statusBox","genBox","grid"})d[key]=Box(d,key);
       int first=(int)d["first"],count=(int)d["count"];
       var rows=ArrayAt(d,"rows");
       if(count<0||first<0||first>count||rows.Length>128||rows.Length>count-first)
          throw new InvalidOperationException("第三世代传回的行号无效。");
       if(cache.Count>512){
          foreach(var i in cache.Keys.Where(k=>k<first-128||k>=first+256).ToArray()){
             cache.Remove(i);unavailable.Remove(i);
          }
       }
       for(int i=0;i<rows.Length;i++){
          var cells=((object[])rows[i]).Cast<string>().ToArray();
          cache[first+i]=cells;unavailable.Remove(first+i);
       }
       foreach(int i in Ints(d,"disabledRows"))unavailable.Add(i);
       d["disabled"]=(Func<int,bool>)unavailable.Contains;
       d["row"]=(Func<int,ListViewItem>)Row;
       d["paint"]=++draw;
       d["busy"]=(bool)d["locked"];
       d["emptyLink"]=!(bool)d["locked"]&&count==0&&((Data[])d["buttons"]).Any(b=>(string)b["key"]=="capture"&&(bool)b["enabled"]);
       d.Remove("rows");
       state=d;
       return d;
    }
    ListViewItem Row(int i){
       string[] cells;
       if(cache.TryGetValue(i,out cells)){
          string tip;
          if(cells.Length>=12&&cells[6].IndexOf('\n')>=0){
             var stats=cells.Skip(6).Take(6).Select(c=>c.Split('\n')).ToArray();
             var lines=Enumerable.Range(0,stats[0].Length).Select(k=>
                "第 "+(k+1)+" 组   "+String.Join(" / ",stats.Select(s=>k<s.Length?s[k]:"—")));
             tip=String.Join("  ",cells.Take(6))+Environment.NewLine+String.Join(Environment.NewLine,lines);
          }else tip=String.Join("  ",cells);
          return new ListViewItem(cells){ToolTipText=tip};
       }
       if(ask<0&&host.Active==owner){
          ask=Math.Max(0,i-24);
          requestSeq=Post("rows",new[]{ask,96});
       }
       return new ListViewItem("…");
    }
    int Post(string op,object value){
       int seq=++sequence;
       var message=new Data{{"op",op},{"value",value},{"version",revision},{"seq",seq}};
       string line="work "+json.Serialize(message);
       if(line.Length>=32767)throw new InvalidOperationException("三代输入太长。");
       post(line);return seq;
    }
    internal object Invoke(string op,object value){
       if(op=="state")return Read();
       if(op=="acknowledged"){var current=Read();return current!=null&&(int)current["ack"]>=sequence;}
       if(state==null||owner!=host.Active)return null;
       if(op=="action"&&Object.Equals(value,"nameOptions")){
           var data=Read();
           if(data==null||!Object.Equals(data["task"],3)||Object.Equals(data["busy"],true)||host.ExitRequested)return null;
           var profile=ArrayAt(data,"idProfile");
           int game;
           if(profile.Length!=5||!int.TryParse(profile[1] as string,out game))return null;
           string view=revision;
           var names=ThirdNames.Edit(host,(string)profile[0],game,Object.Equals(profile[2],"1"),(string)profile[3],(string)profile[4]);
           if(names==null||host.Active!=owner||host.ExitRequested||host.moving)return null;
           data=Read();
           if(data!=null&&view==revision&&!Object.Equals(data["busy"],true)&&profile.SequenceEqual(ArrayAt(data,"idProfile")))
               commandSeq=Post("nameSettings",names);
           return null;
       }
       if(op=="key")return false;
       if(op=="inputFocus"){if((string)value!="")Post("inputFocus",value);return null;}
       if(op=="escape"){Post("focus",null);return null;}
       if(op=="edit"){
          var pair=(string[])value;
          if(pair[0]=="starter"||pair[0]=="shiny"){Post(op,pair);return null;}
          editing[pair[0]]=Post(op,pair);
          localText[pair[0]]=pair[1];
          foreach(var field in (Data[])state["inputs"])if((string)field["key"]==pair[0])field["text"]=pair[1];
          return null;
       }
       int next=Post(op,value);
       if(op=="action"||op=="enterRange"||op=="activate"||op=="empty")commandSeq=next;
       return null;
    }
 }
}
