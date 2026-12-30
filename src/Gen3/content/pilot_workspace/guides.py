"""Player guidance shared by both desktop regions. Keys match static_hunt.T."""
from dataclasses import dataclass
from pathlib import Path
import tkinter as tk
from tkinter import ttk
from tkinter.font import Font


@dataclass(frozen=True)
class Guide:
    place: str
    stop: str
    need: str = ''
    note: str = ''


SLOT = '队伍留一个空位。'
TRACK = '命中后打开「游戏 → 游走追踪」。\n显示「已同路」时，留在这条路上找它。'
PICKUP = '下车，关掉菜单，站在爷爷正下方。\n面朝上，先别按 A。'
STAND = '站在{}正下方一格，面朝上。先别按 A。'
FACE = '紧挨着{}，面朝它。先别按 A。'
TICKET = '带上神秘船票。'
GUIDES = {
    'hoenn_starter': Guide('101 号道路', '面朝小田卷博士的背包，先别按 A。', '博士被追赶时，点头像选好御三家。'),
    'snorlax12': Guide('12 号道路 · 桥的南端', STAND.format('卡比兽'), '带上宝可梦之笛。'),
    'snorlax16': Guide('16 号道路 · 西门外', STAND.format('卡比兽'), '带上宝可梦之笛。'),
    'electrode1': Guide('无人发电厂 · 南侧', STAND.format('道具球')),
    'electrode2': Guide('无人发电厂 · 北侧', STAND.format('道具球')),
    'zapdos': Guide('无人发电厂深处', STAND.format('闪电鸟')),
    'articuno': Guide('双子岛 · 地下 4 层', STAND.format('急冻鸟')),
    'moltres': Guide('1 号岛 · 灯火山顶', STAND.format('火焰鸟')),
    'mewtwo': Guide('华蓝洞窟 · 地下 1 层深处', STAND.format('超梦')),
    'hypno': Guide('3 号岛 · 果树林', '站在迷路的女孩身旁，面朝她。先别按 A。'),
    'lugia': Guide('肚脐岩 · 最底层', STAND.format('洛奇亚'), TICKET),
    'lugia_e': Guide('肚脐岩 · 最底层', FACE.format('洛奇亚'), TICKET),
    'hooh': Guide('肚脐岩 · 山顶', '沿中间向上走，停在图中位置。\n再走一步就会触发剧情。', TICKET),
    'deoxys': Guide('诞生之岛', '解谜后，站在红色三角形正下方一格，面朝上。先别按 A。', '带上极光船票，先手动解谜。', '每次走最短路线到三角形旁，面朝它按 A。重复 10 次，直到它变红并回到岛中央。'),
    'deoxys_e': Guide('诞生之岛', '步行到初始三角形正下方一格，面朝上。先别按 A，工具会自动解谜。', '带上极光船票。', '如果已经解到最后一步，面朝红色三角形停下即可。'),
    'magikarp': Guide('4 号道路 · 宝可梦中心', '面朝卖鲤鱼王的大叔，先别按 A。', '准备 500 元，队伍留一个空位。'),
    'hitmonlee': Guide('金黄市 · 格斗道场', STAND.format('左边精灵球'), SLOT),
    'hitmonchan': Guide('金黄市 · 格斗道场', STAND.format('右边精灵球'), SLOT),
    'lapras': Guide('西尔佛公司 · 7 楼', '站在左侧职员的右边一格，面朝左。先别按 A。', SLOT),
    'eevee': Guide('玉虹公寓 · 屋顶房间', STAND.format('精灵球'), SLOT),
    'fossil': Guide('红莲岛 · 宝可梦研究所', '面朝化石研究员，等他走到你面前。先别按 A。', '交出化石后出门再回来，队伍留一个空位。', '贝壳化石可复活菊石兽，甲壳化石可复活化石盔，秘密琥珀可复活化石翼龙。'),
    'prize': Guide('玉虹市 · 游戏城对面兑换所', '站在左边柜台前，面朝店员。先别按 A。', '带上代币盒，备足代币，队伍留一个空位。', '先在左侧选好要兑换的宝可梦。'),
    'togepi': Guide('5 号岛 · 水之迷宫深处', STAND.format('绅士'), '让队首宝可梦的亲密度达到最高，队伍留一个空位。', '领到的是蛋，请用当前存档孵化。'),
    'castform': Guide('119 号道路 · 天气研究所 2 楼', '战斗结束后，面朝最里面的研究员，等他走到你面前。先别按 A。', SLOT),
    'wynaut_egg': Guide('釜炎镇 · 温泉旁', '面朝老奶奶，先别按 A。', SLOT, '领到的是蛋，请用当前存档孵化。'),
    'beldum': Guide('绿岭市 · 大吾家', FACE.format('桌上的精灵球'), '通关后再来，队伍留一个空位。'),
    'hoenn_fossil': Guide('卡那兹市 · 得文公司 2 楼', '面朝化石研究员，先别按 A。', '交出化石后出门再回来，队伍留一个空位。', '根状化石可复活触手百合，爪子化石可复活太古羽虫。'),
    'johto_starter': Guide('未白镇 · 小田卷博士研究所', '面朝想领取的那颗精灵球，先别按 A。', '先取得全国图鉴，队伍留一个空位。'),
    'regirock': Guide('沙漠遗迹深处', STAND.format('雷吉洛克')),
    'regice': Guide('小岛横穴深处', STAND.format('雷吉艾斯')),
    'registeel': Guide('古代墓穴深处', STAND.format('雷吉斯奇鲁')),
    'rayquaza': Guide('天空之柱 · 顶层', STAND.format('烈空坐')),
    'roamer': Guide('1 号岛 · 宝可梦中心 1 楼', '站在锦辉（Celio）正下方一格，面朝上。', '带上蓝宝石，先别交给锦辉。', '妙蛙种子对应炎帝，杰尼龟对应雷公，\n小火龙对应水君。\n'+TRACK+'\n实际遇敌时，HP 个体值不变，攻击为 0～7，其余四项为 0。'),
    'sudowoodo': Guide('对战开拓区 · 东区南端', '面朝胡说树，打开吼吼鲸喷壶的菜单。\n停在「使用」，先别确认。', '在背包的「重要物品」里找到喷壶。'),
    'mew': Guide('遥远孤岛 · 高草丛', '跟着晃动的草丛走，面朝梦幻藏身的那一格。先别按 A。', '', '梦幻藏在正前方一格时，即使看不见它，也能读取位置。')
}
GUIDES['hooh_e'] = GUIDES['hooh']
for key, side in [('starter_bulbasaur','左边'),('starter_squirtle','中间'),('starter_charmander','右边')]:
    GUIDES[key] = Guide('真新镇 · 大木博士研究所', '站在'+side+'那颗精灵球的正下方。\n面朝上，先别按 A。')
for key, cave, name in [('kyogre_e','海底洞窟','盖欧卡'),('groudon_e','大地洞窟','固拉多')]:
    GUIDES[key] = Guide(cave+'深处', '朝'+name+'走，停在图中位置。\n再走一步就会触发剧情。')
for key, name in [('groudon_r','固拉多'),('kyogre_s','盖欧卡')]:
    GUIDES[key] = Guide('觉醒祠堂深处', '站在'+name+'正下方那格的左侧或右侧，面朝中间。先别走进那格。')
for i, side in enumerate(('上方','下方'),1):
    GUIDES['electrode_h'+str(i)] = Guide('熔岩队或海洋队基地 · '+side, FACE.format('道具球'))
for i in range(1,4):
    GUIDES['voltorb'+str(i)] = Guide('新紫堇 · 第 %d 个道具球'%i, FACE.format('道具球'))
for i in range(1,8):
    place = ('119 号道路' if i==1 else '119 号道路 · 上方草丛附近') if i<=2 else '120 号道路'
    GUIDES['kecleon'+str(i)] = Guide(place, '面朝被挡住的那一格，先别按 A。', '带上得文观测镜。')
GUIDES['kecleon_bridge'] = Guide('120 号道路 · 桥上', '面朝桥上被挡住的那一格，先别按 A。', '带上得文观测镜。')
for key, color in [('latias','红色'), ('latios','蓝色')]:
    GUIDES[key] = Guide('南方孤岛深处', STAND.format('中央石碑'), '带上无限船票。')
    GUIDES['roaming_'+key] = Guide('未白镇 · 自家一楼', '通关后看电视。出现红、蓝两个选项时停下，先别选颜色。', '', '工具会自动选择'+color+'。\n'+TRACK)


# This is the browsing order only. Map detection has its own priorities.
# Keep optional encounters at their usual story stops and ticket events last.
STORY_ORDER = (
    # Hoenn: first partner, Lavaridge, fossils, New Mauville and the eastern routes.
    'hoenn_starter', 'wynaut_egg', 'hoenn_fossil',
    'voltorb1', 'voltorb2', 'voltorb3', 'castform',
    'kecleon_bridge', 'kecleon1', 'kecleon2', 'kecleon3', 'kecleon4',
    'kecleon5', 'kecleon6', 'kecleon7', 'electrode_h1', 'electrode_h2',
    'groudon_r', 'kyogre_s', 'regirock', 'regice', 'registeel', 'rayquaza',
    'roaming_latias', 'roaming_latios', 'beldum', 'groudon_e', 'kyogre_e',
    'sudowoodo', 'johto_starter',
    'latias', 'latios', 'mew', 'lugia_e', 'hooh_e', 'deoxys_e',
    # Kanto: starter cards, Route 4, Celadon, Saffron, Surf and the Sevii Islands.
    'starter_bulbasaur', 'starter_charmander', 'starter_squirtle', 'magikarp',
    'eevee', 'prize', 'snorlax12', 'snorlax16', 'hitmonlee', 'hitmonchan', 'lapras',
    'electrode1', 'electrode2', 'zapdos', 'articuno', 'fossil', 'moltres', 'hypno',
    'togepi', 'roamer', 'mewtwo', 'lugia', 'hooh', 'deoxys',
)
_STORY_RANK = {key:i for i,key in enumerate(STORY_ORDER)}


def story_targets(code):
    """Use the game's actual target set, keeping new unranked entries visible."""
    from automation.static_hunt import targets_for
    return sorted(targets_for(code), key=lambda t: _STORY_RANK.get(t['key'], len(STORY_ORDER)))


def static_guide(key, code):
    if key == 'castform' and code.startswith('BPE'):
        return Guide('119 号道路 · 天气研究所 2 楼', '打赢女干部后，停在她的第一段对话。\n先别按 A 或 B。', SLOT)
    if key in ('latias','latios') and code.startswith('BPE'):
        g = GUIDES[key]
        return Guide(g.place, g.stop, g.need, '岛上出现的是没有在丰缘游走的那一只。')
    if key in GUIDES:
        return GUIDES[key]
    from automation.static_hunt import T
    target = T[key]
    return Guide(target['where'], target['how'])


def static_shot(key, code):
    if key == 'castform' and code.startswith('BPE'):
        return 'castform_after_battle'
    if key in ('latias', 'latios') and code.startswith(('AXV','AXP')):
        return key+'_rs'
    if key in ('roaming_latias', 'roaming_latios'):
        return 'tv_roamer'
    return key


def egg_guide(code):
    place = '四之岛' if code.startswith(('BPR','BPG')) else '117 号道路'
    return Guide(place+' · 培育屋', PICKUP, '寄存两只可以生蛋的宝可梦，队伍留一格。',
                 '已有蛋时，闪光、性格和性别已确定。\n这时只能选个体值。' if code.startswith('BPE')
                 else '还没生蛋时，工具会自动走路等蛋。已有蛋时，直接搜索。')


def wild_guide(method, code):
    if method=='fish':
        return Guide('水边或冲浪时', '把钓竿登记到 SELECT。\n面朝要钓的水格，先别甩竿。', '',
                     '119 号道路找丑丑鱼时，看到「普通钓点」就换个水格再读。' if code.startswith(('BPE','AXV','AXP')) else '')
    return Guide('草丛、洞窟或冲浪时', '打开队伍菜单，把光标移到「甜甜香气」上，先别按 A。', '队伍里要有会「甜甜香气」的宝可梦。')


def wrap(label, copy, width):
    """Keep Chinese punctuation and quoted button names with their text."""
    face=Font(root=label, font=label['font'])
    lines=[]
    for line in copy.split('\n'):
        while face.measure(line)>width:
            limit=len(line)-1
            while limit>1 and face.measure(line[:limit])>width:
                limit-=1
            options=[]
            for i in range(1,limit+1):
                if line[i] in '，。、！？）」 …' or line[i-1] in '「（':
                    continue
                if line[:i].count('「')!=line[:i].count('」'):
                    continue
                if line[i-1:i+1].isascii() and line[i-1:i+1].isalnum():
                    continue
                options.append(i)
            split=next((i for i in reversed(options)
                        if i>=limit//3 and line[i-1] in '。！？，、'),max(options,default=limit))
            lines.append(line[:split].strip())
            line=line[split:].strip()
        lines.append(line)
    return '\n'.join(lines)


def shot_image(win, shot, scale):
    from app_paths import ROOT
    path=Path(ROOT)/'assets'/'static_shots'/(shot+'.png')
    if path.is_file():
        try:
            image=tk.PhotoImage(master=win,file=str(path))
            if scale>1 and image.width()<=240:
                return image.zoom(scale)
            return image
        except tk.TclError:
            pass
    return None


class PositionPreview(tk.Toplevel):
    """Keep the target selector usable while comparing positions."""
    def __init__(self, panel):
        from . import text, Button, INK, MUTED, PAPER, BG
        parent=panel.winfo_toplevel()
        super().__init__(parent,bg=PAPER)
        self.withdraw()
        self.transient(parent)
        self.resizable(False,False)
        self.bind('<Escape>',lambda _:self.destroy())
        self.current=None
        self.panel=panel
        self.scale=3 if parent.winfo_height()>=700 and panel.winfo_width()>=760 else 2
        self.picture=text(self,'站位图加载失败，请查看「操作说明」。',14,MUTED,bg=BG)
        self.picture.pack(padx=16,pady=(16,0),fill='x')
        bottom=tk.Frame(self,bg=PAPER,padx=16,pady=14)
        bottom.pack(fill='x')
        Button(bottom,'关闭',self.destroy,74,32,style='select').pack(side='right',padx=(12,0))
        self.place=text(bottom,'',15,INK,True,anchor='w')
        self.place.pack(fill='x')
        self.hint=text(bottom,'',13,MUTED,justify='left',anchor='w')
        self.hint.pack(fill='x',pady=(4,0))

    def show(self, key, code):
        from automation.static_hunt import T
        if self.current==(key,code):
            return
        guide=static_guide(key,code)
        self.title(T[key]['name']+' · 站位图')
        image=shot_image(self,static_shot(key,code),self.scale)
        self.picture.config(image=image or '')
        self.picture.image=image
        self.place.config(text=guide.place)
        self.hint.config(text=wrap(self.hint,guide.stop,240*self.scale-92))
        if self.current is None:
            self.update_idletasks()
            w,h=self.winfo_reqwidth(),self.winfo_reqheight()
            x=self.panel.winfo_rootx()+(self.panel.winfo_width()-w)//2
            y=self.panel.winfo_rooty()+(self.panel.winfo_height()-h)//2
            self.geometry('+%d+%d'%(max(0,x),max(0,y)))
            self.deiconify()
        self.current=(key,code)


def popup(parent, title, guide, shot, steps):
    from . import text, Button, INK, MUTED, BG, PAPER, LINE
    win=tk.Toplevel(parent, bg=PAPER)
    win.withdraw()
    win.title(title+' · 操作说明')
    win.transient(parent)
    win.resizable(False,False)
    box=tk.Frame(win,bg=PAPER,padx=22,pady=20)
    box.pack(fill='both')
    image=shot_image(win,shot,2 if win.winfo_screenwidth()>=960 else 1)
    if image:
        picture=text(box,image=image)
        picture.image=image
        picture.pack(side='left',padx=(0,22))
    body=tk.Frame(box,bg=PAPER,width=350)
    body.pack(side='left',fill='both')
    body.columnconfigure(0,minsize=366)
    text(body,title,18,INK,True,anchor='w',wraplength=350,justify='left').grid(row=0,sticky='ew')
    text(body,guide.place,14,MUTED,anchor='w').grid(row=1,sticky='ew',pady=(4,12))
    tk.Frame(body,bg=LINE,height=1).grid(row=2,sticky='ew',pady=(0,7))
    for title,copy in [('准备',guide.need),('停在这里',guide.stop),*steps,('提醒',guide.note)]:
        if not copy:
            continue
        line=tk.Frame(body,bg=PAPER)
        line.grid(sticky='ew',pady=5)
        line.columnconfigure(0,minsize=72)
        text(line,title,14,INK,True).grid(row=0,column=0,sticky='nw')
        words=text(line,'',14,'#424750',justify='left')
        words.config(text=wrap(words,copy,294))
        words.grid(row=0,column=1,sticky='w')
    bar=tk.Frame(win,bg=BG,padx=20,pady=10)
    bar.pack(fill='x')
    Button(bar,'关闭',win.destroy,86,34,style='select').pack(side='right')
    win.bind('<Escape>',lambda _:win.destroy())
    win.update_idletasks()
    x=parent.winfo_rootx()+max(0,(parent.winfo_width()-win.winfo_reqwidth())//2)
    y=parent.winfo_rooty()+max(0,(parent.winfo_height()-win.winfo_reqheight())//2)
    win.geometry('+%d+%d'%(max(0,x),max(0,y)))
    win.deiconify()
    return win


def view_static(parent, key, code):
    from automation.static_hunt import T
    return popup(parent,T[key]['name'],static_guide(key,code),static_shot(key,code),[
        ('读取位置','回到工具，点「读取当前位置」。'),
        ('选择目标','在预测表中选一行，点「刷选中目标」。')])


def view_wild(parent, method, code, game):
    shot='wild_fish' if method=='fish' else 'wild_scent'+('' if game=='emerald' else '_'+game)
    return popup(parent,'钓鱼' if method=='fish' else '甜甜香气',wild_guide(method,code),shot,[
        ('读取位置','回到工具，点「读取当前位置」。'),
        ('选择目标','选一行，点「刷选中目标」。\n遇到目标后，回到游戏捕捉。')])


def view_egg(parent,code):
    em=code.startswith('BPE')
    shot='egg_island' if code.startswith(('BPR','BPG')) else 'egg_pickup' if em else 'egg_rs'
    steps=[('开始','设置筛选条件，点「一键刷蛋」。')]
    if em:
        steps.extend([('选蛋','选好性格和性别，点「选择个体值」。'),
                      ('领蛋','选好个体值，点「确认领取」。')])
    else:
        steps.append(('领蛋','在预测表中选一行，点「刷选中目标」。'))
    return popup(parent,'孵蛋刷闪',egg_guide(code),shot,steps)


def index(desk):
    """Browse the guides for any game without changing the running game."""
    from . import text, Button, font, INK, MUTED, BG, PAPER, GBA
    win=tk.Toplevel(desk.root,bg=PAPER,padx=18,pady=16)
    win.title('定点一览')
    win.transient(desk.root)
    win.geometry('%dx%d'%(min(desk.root.winfo_screenwidth()-60,920),min(600,desk.root.winfo_screenheight()-110)))
    win.minsize(640,410)
    top=tk.Frame(win,bg=PAPER)
    top.pack(fill='x',pady=(0,14))
    text(top,'定点一览',18,INK,True).pack(side='left',padx=(0,16))
    game=ttk.Combobox(top,values=[item.title for item in GBA.games],state='readonly',width=9,font=font(14))
    game.current(next(i for i,item in enumerate(GBA.games) if desk.codes[item.key]==desk.app.starter_win.game.get()))
    game.pack(side='left')
    text(top,'双击目标查看站位图',13,MUTED).pack(side='right')
    details=tk.Frame(win,bg=BG,padx=14,pady=12)
    details.pack(side='bottom',fill='x',pady=(12,0))
    line=text(details,'',14,INK,anchor='w',justify='left')
    columns=[('name','目标',222),('level','等级',58),('place','地点',228),('need','准备',242)]
    tree=ttk.Treeview(win,columns=[k for k,_,_ in columns],show='headings',style='T.Treeview',selectmode='browse')
    for key,title,size in columns:
        tree.heading(key,text=title,anchor='w')
        tree.column(key,width=size,minwidth=48,anchor='w',stretch=key!='level')
    scroll=ttk.Scrollbar(win,orient='vertical',command=tree.yview)
    tree.configure(yscrollcommand=scroll.set)
    scroll.pack(side='right',fill='y')
    tree.pack(fill='both',expand=True)
    def code():
        return desk.gui.GAMES[desk.codes[GBA.games[game.current()].key]][1]
    def pick(event=None):
        if tree.selection():
            info=static_guide(tree.selection()[0],code())
            line.config(text=info.stop.replace('\n',''))
    def open_guide(event=None):
        if tree.selection() and (event is None or event.keysym=='Return' or tree.identify_row(event.y)):
            return view_static(win,tree.selection()[0],code())
    def populate(event=None):
        tree.delete(*tree.get_children())
        items=story_targets(code())
        for target in items:
            key=target['key']
            info=static_guide(key,code())
            tree.insert('','end',iid=key,values=(target['name'],target['level'] or '—',info.place,info.need or '—'))
        focus=desk.app.starter_win.target_key if event is None else None
        key=focus if focus and tree.exists(focus) else items[0]['key']
        tree.selection_set(key)
        tree.focus(key)
        tree.see(key)
        pick()
    Button(details,'查看站位图',open_guide,112,34,style='select').pack(side='right',padx=(10,0))
    line.pack(side='left',fill='x',expand=True)
    line.bind('<Configure>',lambda e:line.config(wraplength=max(130,e.width-6)))
    game.bind('<<ComboboxSelected>>',populate)
    tree.bind('<<TreeviewSelect>>',pick)
    tree.bind('<Double-1>',open_guide)
    tree.bind('<Return>',open_guide)
    win.bind('<Escape>',lambda _:win.destroy())
    populate()
    return win
