using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;

// A glyph has a screen label, the character stored by the game and a touch sequence.
// Nothing in this class writes a trainer profile.
sealed class NameKeys {
 public sealed class Key {
   public int Page,Column,Row;
   public char Code;
   public string Label;
   public Point[] Taps;
 }
 public readonly int Language,Limit;
 public readonly string[] Pages;
 public readonly List<Key> Keys=new List<Key>();
 readonly Dictionary<char,Key> codes=new Dictionary<char,Key>();
 readonly Dictionary<string,Key> inputs=new Dictionary<string,Key>();
 public bool Japanese{get{return Language==1;}}
 public static readonly int[] Languages={2,1,3,5,4,7,8};
 public static readonly string[] Labels={"英语","日语","法语","德语","意大利语","西班牙语","韩语"};
 public static int MenuIndex(int lang){return Array.IndexOf(new[]{2,7,3,5,4,1,8},lang);}
 public static bool Available(int lang){return Languages.Contains(lang);}
 public int Tab(int page){return Japanese?80+20*page:90+40*page;}
 static readonly string[] Faces={"😐","☺","☹","😠","⤴","⤵","💤"};
 void Put(int page,int col,int row,string label,char code,params Point[] taps){
   var k=new Key{Page=page,Column=col,Row=row,Code=code,Label=label,Taps=taps};
   if(taps.Length==0)k.Taps=new[]{new Point(80+20*col,305+30*row)};
   Keys.Add(k);
   if(!codes.ContainsKey(code))codes.Add(code,k);
   if(!inputs.ContainsKey(label))inputs.Add(label,k);
 }
 void Line(int p,int y,string glyphs,int x=0,string raw=null){
   for(int i=0;i<glyphs.Length;i++){
     char ch=glyphs[i];if(ch=='_')continue;
     char code=raw==null?ch:raw[i];
     if(Japanese&&code>='!'&&code<='~')code=(char)(0xfee0+code);
     Put(p,x+i,y,ch.ToString(),code);
   }
 }
 void Latin(){
   if(Language==8){
     Line(0,0,"ㅃㅉㄸㄲㅆ___ㅒㅖ");
     Line(0,1,"ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔ");
     Line(0,2,"ㅁㄴㅇㄹㅎㅗㅓㅏㅣ");
     Line(0,3,"ㅋㅌㅊㅍ_ㅠㅜㅡ");Line(0,4,"0123456789");
     Line(1,0,"ABCDEFGHIJKLM");Line(1,1,"NOPQRSTUVWXYZ");
     Line(1,2,"abcdefghijklm");Line(1,3,"nopqrstuvwxyz");Line(1,4,"0123456789.,");
     Line(2,0,"0123456789_!?");Line(2,1,",.…·~:;#",0,",.\ue08d\uff65~:;#");
     Line(2,1,"♂♀",11,"\ue08e\ue08f");Line(2,2,"“”‘’()+-*/=%");
     Put(0,10,4," ",' ');
   }else{
     for(int i=0;i<2;i++){
       string accents=Language==7?"ÁÉÍÓÚÀÈÌÒÙ":Language==3?"ÀÂÇÉÈÊËÎÏÔÙÛ":Language==4?"ÀÈÉÌÒÙ":Language==5?(i==0?"ÄÖÜ":"äöüéß"):"É";
       string other=Language==7?"KLMNÑOPQRS":"KLMNOPQRST",tail=Language==7?"TUVWXYZÇÏÜ":"UVWXYZ";
       Line(i,0,i==0?"ABCDEFGHIJ":"abcdefghij");
       Line(i,1,i==0?other:other.ToLowerInvariant());
       Line(i,2,i==0?tail:tail.ToLowerInvariant());
       Line(i,3,i==0?accents:accents.ToLowerInvariant());
       Line(i,4,"0123456789");
     }
     Line(2,0,Language==7?",.:;!?¡¿":",.:;!?");Line(2,0,"♂♀",9,"\ue08e\ue08f");
     Line(2,1,Language==3?"«»“”‘’()":Language==5?"“„”‘’()":"“”‘’()");
     Line(2,2,"…·~#%+-*/=",0,"\ue08d\uff65~#%+-*/=");
     Put(0,10,4," ",' ');
   }
   Line(2,3,"◎○□△◇♠♥♦♣★♪",0,"\ue095\ue096\ue097\ue098\ue099\ue090\ue092\ue093\ue091\ue094\ue09a");
   Line(2,4,"☀☁☂☃",0,"\ue09b\ue09c\ue09d\ue09e");
   int[] order={0,1,2,3,6,4,5};
   for(int j=0;j<7;j++)Put(2,4+j,4,Faces[order[j]],(char)(0xe09f+order[j]));

 }
 void Kana(){
   Line(0,0,"あかさたなはまやらわぁゃ");
   Line(0,1,"いきしちにひみ_り_ぃゅ");
   Line(0,2,"うくすつぬふむゆるをぅょー");
   Line(0,3,"えけせてねへめ_れ_ぇっ、");
   Line(0,4,"おこそとのほもよろんぉ_。");
   foreach(var k in Keys.ToArray())if(k.Code>='ぁ'&&k.Code<='ん'){
     char kat=(char)(k.Code+96);
     Put(1,k.Column,k.Row,kat.ToString(),kat);
   }
   Line(1,2,"ー",12);Line(1,3,"、",12);Line(1,4,"。",12);
   foreach(char c in "がぎぐげござじずぜぞだぢづでどばびぶべぼぱぴぷぺぽガギグゲゴザジズゼゾダヂヅデドバビブベボパピプペポヴ"){
     var d=c.ToString().Normalize(NormalizationForm.FormD);
     var k=codes[d[0]];
     Put(k.Page,-1,-1,c.ToString(),c,k.Taps[0],new Point(320,d[1]=='\u3099'?305:335));
   }
   Line(2,0,"ABCDEFGHIJKLM");Line(2,1,"NOPQRSTUVWXYZ");
   Line(2,2,"abcdefghijklm");Line(2,3,"nopqrstuvwxyz");Line(2,4,"0123456789.,");
   Line(3,0,"0123456789_!?");Put(3,10,0," ",'　');
   Line(3,1,"、。,.…・~:;/_♂♀");Line(3,2,"「」『』()+-×÷=%");
   Line(3,3,"◎○□△◇♥♠♦♣★♪");Line(3,4,"☀☁☂☃");
   for(int i=0;i<7;i++)Put(3,i+4,4,Faces[i],(char)(0xe081+i));
 }
 public NameKeys(int lang){
   if(!Available(lang))throw new Exception("当前语言还没有通过取名测试。");
   Language=lang;Limit=Japanese||lang==8?6:12;
   Pages=Japanese?new[]{"平假名","片假名","英文字母","数字和符号"}:lang==8?new[]{"韩文","英文字母","符号"}:new[]{"大写","小写","符号"};
   if(Japanese)Kana();else Latin();
 }
 const string Initial="ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
 static readonly string[] Medial="ㅏ ㅐ ㅑ ㅒ ㅓ ㅔ ㅕ ㅖ ㅗ ㅗㅏ ㅗㅐ ㅗㅣ ㅛ ㅜ ㅜㅓ ㅜㅔ ㅜㅣ ㅠ ㅡ ㅡㅣ ㅣ".Split();
 static readonly string[] Final="_ ㄱ ㄲ ㄱㅅ ㄴ ㄴㅈ ㄴㅎ ㄷ ㄹ ㄹㄱ ㄹㅁ ㄹㅂ ㄹㅅ ㄹㅌ ㄹㅍ ㄹㅎ ㅁ ㅂ ㅂㅅ ㅅ ㅆ ㅇ ㅈ ㅊ ㅋ ㅌ ㅍ ㅎ".Split();
 public static bool Hangul(char c){return c>='가'&&c<='힣';}
 static string Split(char c){
   int n=c-'가';
   return Initial[n/588]+Medial[n/28%21]+(n%28==0?"":Final[n%28]);
 }
 public static string JoinKorean(string s){
   var b=new StringBuilder();
   for(int i=0;i<s.Length;i++){
     int a=Initial.IndexOf(s[i]);
     int m=i+1<s.Length?Array.IndexOf(Medial,s.Substring(i+1,1)):-1;
     if(a<0||m<0){b.Append(s[i]);continue;}
     i++;
     int dual=i+1<s.Length?Array.IndexOf(Medial,s.Substring(i,2)):-1;
     if(dual>=0){m=dual;i++;}
     int f=0;
     for(int k=0;k<2&&i+1<s.Length;k++){
       if(i+2<s.Length&&Array.IndexOf(Medial,s.Substring(i+2,1))>=0)break;
       int t=Array.IndexOf(Final,s.Substring(i+1-k,k+1));
       if(t<=0)break;
       f=t;i++;
     }
     b.Append((char)('가'+(a*21+m)*28+f));
   }
   return b.ToString();
 }
 Key Find(char raw){
   Key k;
   if(codes.TryGetValue(raw,out k))return k;
   if(Language==8&&Hangul(raw))return new Key{Page=0,Label=raw.ToString(),Code=raw,Taps=Split(raw).Select(x=>codes[x].Taps[0]).ToArray()};
   return null;
 }
 public List<Key> Parse(string text){
   var list=new List<Key>();
   if(string.IsNullOrWhiteSpace(text))throw new Exception("请输入主角名字。");
   if(text.Trim()!=text)throw new Exception("名字开头和结尾请不要留空格。");
   text=text.Normalize(NormalizationForm.FormC);
   for(int i=0;i<text.Length;i++){
     char raw=text[i];string s=raw.ToString();
     if(char.IsSurrogatePair(text,i)){s=text.Substring(i,2);i++;}
     if(raw>='！'&&raw<='～')s=((char)(raw-0xfee0)).ToString();
     if(raw=='　')s=" ";
     if(!Japanese&&s=="'")s="’";
     if(s=="・"||s=="･"||s=="·")s=Japanese?"・":"·";
     if(s=="❤")s="♥";
     
     if(raw=='\ufe0f')continue;
     Key key;
     if(!inputs.TryGetValue(s,out key)&&(key=Find(raw))==null)
        throw new Exception("当前游戏键盘没有「"+s+"」，请换一个字符。");
     if(Language==8&&key.Code>='ㄱ'&&key.Code<='ㅣ')throw new Exception("请把韩文字母组合成完整音节。");
     list.Add(key);
   }
   if(list.Count<1||list.Count>Limit)throw new Exception("此语言的主角名字限 1 到 "+Limit+" 个字符。");
   if(list.Count(k=>char.IsDigit(k.Code))>5)throw new Exception("主角名最多可以包含 5 个数字。");
   return list;
 }
 public string Encode(string text){return new string(Parse(text).Select(k=>k.Code).ToArray());}
 public string Display(string ot){
   return string.Concat(ot.Select(c=>codes.ContainsKey(c)?codes[c].Label:c.ToString()));
 }
 public bool CanRepeat(string ot){
   return !string.IsNullOrEmpty(ot)&&ot.Length<=Limit&&ot.All(c=>Find(c)!=null);
 }
 public IEnumerable<Point> Sequence(string ot){
   if(!CanRepeat(ot))throw new Exception("名字包含未验证的字符，已暂停。");
   int page=0;
   foreach(char c in ot){
     var k=Find(c);
     if(k.Page!=page){page=k.Page;yield return new Point(Tab(page),455);}
     foreach(Point p in k.Taps)yield return p;
   }
 }
}
