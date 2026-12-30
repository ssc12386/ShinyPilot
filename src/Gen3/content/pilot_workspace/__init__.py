"""Shared JP/US desktop shell for the opt-in mGBA build."""
import json
from pathlib import Path
import time
import tkinter as tk
from tkinter import ttk, messagebox

from .catalog import GENERATIONS, GBA
from . import guides, predictions

BASE = Path(__file__).resolve().parent
INK, MUTED, PAPER = '#25272d', '#666a72', '#ffffff'
BG, LINE, GOLD, PALE = '#f6f6f4', '#e6e6e2', '#ffcd42', '#fff4d2'
FONT = 'Microsoft YaHei UI'
TASKS = (('野生刷闪','Leaf'), ('定点刷闪','Crosshair'), ('孵蛋刷闪','Egg'), ('表里 ID','IdCard'))
KANTO = ('starter_bulbasaur', 'starter_charmander', 'starter_squirtle')
STARTERS = ((252,'木守宫'), (255,'火稚鸡'), (258,'水跃鱼'))
KANTO_NAMES = ((1,'妙蛙种子'),(4,'小火龙'),(7,'杰尼龟'))


def font(px=14, bold=False):
    return (FONT, -px, 'bold' if bold else 'normal')


def text(parent, value='', px=14, color=INK, bold=False, **kw):
    return tk.Label(parent, text=value, font=font(px,bold), fg=color,
                    bg=kw.pop('bg',parent['bg']), bd=0, padx=0, pady=0, **kw)


def rounded(canvas, w, h, r, fill, border):
    canvas.create_polygon(1,r, 1,1, r,1, w-r,1, w-1,1, w-1,r,
                          w-1,h-r, w-1,h-1, w-r,h-1, r,h-1, 1,h-1, 1,h-r,
                          smooth=True, splinesteps=16, fill=fill, outline=border)


class Button(tk.Canvas):
    """A single focusable target, including the icon and the label."""
    def __init__(self, parent, title, command, width, height, icon=None, style='plain', px=14):
        super().__init__(parent, width=width, height=height, bg=parent['bg'], bd=0,
                         highlightthickness=0, cursor='hand2', takefocus=1)
        self.title, self.icon, self.command, self.style, self.px = title, icon, command, style, px
        self.on = self.hover = self.blocked = False
        self.bind('<Configure>', self.draw)
        self.bind('<Enter>', lambda e:self.over(True))
        self.bind('<Leave>', lambda e:self.over(False))
        self.bind('<Button-1>', self.invoke)
        self.bind('<Return>', self.invoke)
        self.bind('<space>', self.invoke)
        self.bind('<FocusIn>', self.draw)
        self.bind('<FocusOut>', self.draw)

    def invoke(self, event=None):
        if not self.blocked:
            self.command()

    def over(self, state):
        self.hover = state
        self.draw()

    def update_state(self, **opts):
        if any(getattr(self,k) != v for k,v in opts.items()):
            for k,v in opts.items():
                setattr(self,k,v)
            self.config(cursor='' if self.blocked else 'hand2', takefocus=int(not self.blocked))
            self.draw()

    def draw(self, event=None):
        w,h = self.winfo_width(),self.winfo_height()
        if w<2:return
        self.delete('all')
        st,on,hot = self.style,self.on,self.hover and not self.blocked
        bg,fg,border = ('#f2f3f2' if hot else self['bg']),MUTED,None
        if st in ('nav','header'):
            bg = '#36383f' if hot else INK
            fg = '#ffda68' if on else '#e7e8eb'
        elif st in ('game','starter','edition'):
            fg = INK
            if on:
                bg,border = (PALE if st!='starter' else '#fffaeb'),'#e9b82b'
            elif st=='starter':
                border=LINE
        elif st=='region':
            bg,fg = (PAPER,INK) if on else (self['bg'],MUTED)
            if on:border='#e5e5e4'
        elif st=='primary':
            bg,fg=('#ffdb69' if hot else GOLD),INK
        elif st=='capture':
            bg,fg=('#393c44' if hot else INK),PAPER
        elif st=='generation':
            bg,fg,border=('#fffaeb' if hot else PAPER),INK,('#e9b82b' if hot else '#d9dadb')
        elif st=='select':
            fg,border=INK,'#d9dadb'
        elif st=='shot':
            bg,fg,border=(PALE if hot else PAPER),INK,('#e9b82b' if hot else '#d9dadb')
        if self.blocked:
            bg,fg=('#acadae',PAPER) if st=='capture' else (self['bg'],'#a7a7ab')
        if self.tk.call("focus")==str(self):
            border='#c1961b'
        rounded(self,w,h,9,bg,border or bg)
        if st=='nav' and on:
            self.create_rectangle(12,h-3,w-12,h,fill=GOLD,width=0)
        if st=='generation':
            self.create_text(15,h//2,anchor='w',text=self.title,fill=fg,font=font(self.px,True))
            self.create_image(w-23,h//2,image=self.icon)
            return
        if st=='edition':
            self.create_image(w//2,h//2-13,image=self.icon)
            self.create_text(w//2,h-17,text=self.title,fill=INK if on else '#4f545b',font=font(14,on))
            return
        if st=='starter':
            self.create_image(w//2,h//2-11,image=self.icon)
            self.create_text(w//2,h-18,text=self.title,fill=fg,font=font(14,on))
            if on:
                self.create_oval(w-20,5,w-4,21,fill=GOLD,outline='')
                self.create_line(w-16,13,w-13,16,w-8,10,width=1.6,fill=INK)
            return
        bold = on or st in ('primary','capture','select')
        t=self.create_text(0,h//2,anchor='w',text=self.title,fill=fg,font=font(self.px,bold))
        box=self.bbox(t)
        tw=box[2]-box[0] if box else 0
        iw=(self.icon.width() + (7 if self.title else 0)) if self.icon else 0
        x=(w-iw-tw)//2
        if self.icon:
            self.create_image(x,h//2,anchor='w',image=self.icon)
        self.move(t,x+iw,0)


def install(gui, region):
    from . import filters
    gui.filter_widgets=filters
    gui.NAVY=gui.NAVY_DK=gui.BLUE=INK
    gui.BLUE_DK='#393c44'
    gui.MUTED,gui.BG,gui.LINE,gui.PANEL_HD=MUTED,BG,LINE,'#f4f5f3'
    gui.SEL,gui.ROW_B=PALE,'#fbfbfa'
    gui.workspace_factory=lambda app:Desk(app,gui,region)


class Desk:
    def __init__(self, app, gui, region):
        from . import gen34
        self.shared_window=gen34.with_gen6()
        self.app,self.gui,self.root,self.region = app,gui,app.root,region
        self.flow=None
        self.assets={}
        self.panels={}
        self.nav=[]
        self.menu=None
        self.games={}
        self.connected_game=None
        self.next_probe=0
        self.codes={v[0]:name for name,v in gui.GAMES.items()}
        self.handoff=BASE.parent/'workspace-selection.json'
        r=self.root
        r.title('Shiny Pilot')
        r.minsize(min(1000,r.winfo_screenwidth()-30),min(620,r.winfo_screenheight()-60))
        r.iconphoto(True,self.image('brand'))
        style=ttk.Style(r)
        style.layout('Pages.TNotebook.Tab', [])
        style.configure('Pages.TNotebook',padding=0,borderwidth=0,tabmargins=0)
        style.configure('TCombobox',bordercolor='#d7d8da',padding=6,arrowsize=13)
        # Match the neighbouring combobox fields while opening a table on click.
        style.layout('Nature.TButton', [
            ('Combobox.downarrow', {'side':'right','sticky':'ns'}),
            ('Combobox.field', {'sticky':'nswe','children':[
                ('Combobox.padding', {'sticky':'nswe','children':[
                    ('Button.label', {'sticky':'nswe'})]})]})])
        style.configure('Nature.TButton', font=font(14), anchor='w', padding=6, arrowsize=13,
                        fieldbackground=PAPER, background=PAPER, foreground=INK, bordercolor='#d7d8da',
                        lightcolor=PAPER, darkcolor=PAPER, arrowcolor=INK)
        style.map('Nature.TButton', background=[('active',PAPER)], bordercolor=[('focus',MUTED)])
        style.configure('NatureReset.TButton', font=font(14), padding=(10,5), relief='flat',
                        background=PAPER, foreground=INK, lightcolor=PAPER, darkcolor=PAPER,
                        bordercolor='#ced2d8')
        style.map('NatureReset.TButton', background=[('active',BG)])
        style.configure('IV.TSpinbox',padding=(3,1),arrowsize=11,bordercolor='#d7d8da',
                        background=PAPER,lightcolor=PAPER,darkcolor=PAPER)
        style.configure('TEntry',padding=(9,8),bordercolor='#d7d8da',lightcolor=PAPER,darkcolor=PAPER)
        style.configure('T.Treeview.Heading',font=font(13,True),padding=(5,9))
        style.configure('T.Treeview',font=font(14))
        top=tk.Frame(r,bg=INK,height=65,padx=29 if self.shared_window else 26)
        top.pack(fill='x')
        top.pack_propagate(False)
        brand=text(top,image=self.image('brand'))
        brand.pack(side='left')
        wordmark=tk.Label(top,text='Shiny Pilot',bg=INK,fg=PAPER,font=('Segoe UI',-23,'bold'))
        wordmark.pack(side='left',padx=(8,30))
        for i,(name,icon) in enumerate(TASKS):
            b=Button(top,name,lambda n=i:self.navigate(n),122,65,self.image(icon+'dark'),'nav',15)
            b.pack(side='left',fill='y')
            self.nav.append(b)
        self.options=Button(top,'',self.settings,40,40,self.image('Settings2dark'),'header')
        self.options.pack(side='right')
        self.saves=Button(top,'存档管理',self.save_menu,109,40,self.image('FolderOpendark'),'header')
        self.saves.pack(side='right',padx=(0,8))
        row=tk.Frame(r,bg=PAPER,height=84 if self.shared_window else 86,padx=28 if self.shared_window else 27)
        row.pack(fill='x')
        row.pack_propagate(False)
        from . import gen34
        self.integrated=integrated=gen34.enabled()
        trio=gen34.with_gen5()
        if trio:
            self.gen=Button(row,GBA.title,self.generation_menu,138,40,self.image('ChevronDownmuted'),'generation',15)
            self.gen.pack(side='left')
            self.gen.bind('<Down>',self.gen.invoke)
        elif integrated:
            switcher=tk.Frame(row,bg='#f1f1ef',padx=2,pady=2)
            switcher.pack(side='left')
            self.gen=Button(switcher,GBA.title,self.sync,80,32,style='region',px=14)
            self.gen.update_state(on=True)
            self.gen.pack(side='left')
            for n in (4,):
                Button(switcher,GENERATIONS[n].title,lambda k=n:self.flow.gen34.switch(generation=k),
                       80,32,style='region',px=14).pack(side='left')
        else:
            self.gen=Button(row,GBA.title+'  ▾',self.generations,90,43,px=15)
            self.gen.update_state(on=True)
            self.gen.pack(side='left')
        tk.Frame(row,bg=LINE,width=1,height=28).pack(side='left',padx=(16,8))
        regions=tk.Frame(row,bg='#f1f1ef',padx=2,pady=2)
        regions.pack(side='right')
        for i,name in enumerate(('日版','美版')):
            b=Button(regions,name,lambda n=i:self.change_region(n),54,32,style='region',px=13)
            b.pack(side='left')
            b.update_state(on=i==int(region=='us'))
        for item in GBA.games:
            b=Button(row,item.title,lambda key=item.key:self.game(key),
                     121 if integrated else 88,54 if integrated else 74,
                     self.image('p'+str(item.icon),5,4),'game' if integrated else 'edition',
                     15 if integrated else 14)
            b.pack(side='left',padx=5 if integrated else 9)
            self.games[item.key]=b
        last_layout=None
        def fit(event):
            nonlocal last_layout
            if event.widget is not r:return
            if self.shared_window:
                if event.width<300 or event.height<200:return
                # Follow the same working-area scale as the three WinForms pages.
                unit=max(.75,min(1,event.width/1108,event.height/766))
                layout=round(unit*364)
                if last_layout==layout:return
                last_layout=layout
                x=lambda n:round(n*unit)
                top.config(height=x(65),padx=x(29))
                brand.config(image=self.image('brand',3,4) if unit<.9 else self.image('brand'))
                wordmark.config(font=('Segoe UI',-x(23),'bold'))
                wordmark.pack_configure(padx=(x(8),x(30)))
                for button in self.nav:
                    button.config(width=x(122))
                    button.update_state(px=x(15))
                self.saves.config(width=x(109))
                self.saves.update_state(px=x(14))
                row.config(height=x(149)-x(65),padx=x(28))
                self.gen.config(width=x(138),height=x(40))
                self.gen.update_state(px=x(15))
                for button in regions.winfo_children():
                    button.config(width=x(54),height=x(32))
                    button.update_state(px=x(13))
                for item in GBA.games:
                    b=self.games[item.key]
                    b.config(width=x(121),height=x(54))
                    b.pack_configure(padx=x(5))
                    b.update_state(px=x(15),icon=self.image('p'+str(item.icon),5,4) if unit>=.9 else self.image('p'+str(item.icon)))
                self.bottom.config(height=x(54),padx=x(29))
                self.state.config(font=font(x(13)))
                if hasattr(self,'tabs'):
                    app.nb.pack_configure(padx=x(28),pady=(x(21),0))
                    for pane in self.panels.values():
                        if isinstance(pane,Hunt):pane.fit_shared(unit)
                return
            compact=event.height<740
            for item in self.games.values():
                if integrated:
                    item.config(width=max(79,min(121,(event.width-(349 if trio else 375))//5-10)),height=54)
                else:
                    item.config(height=66 if compact else 74)
            top.config(height=54 if compact else 65)
            row.config(height=74 if compact else 84 if self.shared_window else 86)
        r.bind('<Configure>',fit,add='+')
        tk.Frame(r,height=1,bg=LINE).pack(fill='x')
        # The established import/export handlers also service mGBA menu requests.
        holder=tk.Frame(r,bg=PAPER)
        app.header_game=tk.StringVar()
        app.header_box=ttk.Combobox(holder,textvariable=app.header_game,state='readonly')
        app.region_box=ttk.Combobox(holder,values=('日版','美版'),state='readonly')
        app.export_button=gui.flat_button(holder,'一键保存并导出',app.export_save,'primary')
        app.export_button.pack(side='left')
        self.bottom=bot=tk.Frame(r,bg=BG,height=54,padx=29)
        bot.pack(side='bottom',fill='x')
        bot.pack_propagate(False)
        text(bot,'●',12,'#429477').pack(side='left',padx=(0,9))
        self.state=text(bot,'',13,MUTED)
        self.state.pack(side='left')
        Button(bot,'键位对照',self.keys,96,33,self.image('Keyboardmuted'),px=13).pack(side='right')

    def image(self,key,zoom=1,sub=1):
        item=(key,zoom,sub)
        if item not in self.assets:
            im=tk.PhotoImage(master=self.root,file=str(BASE/'assets'/(key+'.png')))
            if zoom!=1:im=im.zoom(zoom).subsample(sub)
            self.assets[item]=im
        return self.assets[item]

    def hunt_body(self,page,owner,app):
        # Original controller objects remain the only owners of game/worker state.
        for row in page.pack_slaves():
            row.pack_forget()
        g=self.gui
        body=tk.Frame(page,bg=BG)
        body.pack(fill='both',expand=True)
        outer=tk.Frame(body,bg=PAPER,highlightthickness=1,highlightbackground=LINE,width=364)
        outer.pack(side='left',fill='y')
        outer.pack_propagate(False)
        dock=tk.Frame(outer,bg=PAPER,padx=21,pady=19)
        dock.pack(side='bottom',fill='x')
        left=g.scroll_column(outer,362)
        left.master.master.pack_configure(fill='both',expand=True)
        for w in (left,left.master,left.master.master):w.config(bg=PAPER)
        right=tk.Frame(body,bg=PAPER,highlightthickness=1,highlightbackground=LINE)
        right.pack(side='left',fill='both',expand=True,padx=(19,0))
        g.footer_bar(right,owner,app)
        footer=owner.status.master
        div=next(w for w in right.pack_slaves() if w is not footer)
        footer.pack_forget()
        div.pack_forget()
        self.panels[owner]=(left,right,dock,footer)
        return left,right

    def connect(self,flow):
        self.flow=flow
        a=self.app
        self.pages=(a,a.starter_win,a.egg_win,a.tidsid_win)
        self.tabs=(a.page_wild,a.page_static,a.page_egg,a.page_tid)
        a.nb.pack_configure(padx=28,pady=(21,0))
        for i,p in enumerate(self.pages[:3]):
            self.panels[p]=Hunt(self,p,i,*self.panels[p])
        self.tid_export=Button(self.bottom,'一键保存并导出',a.export_button.invoke,152,33,
                               self.image('FolderOutputmuted'),px=13)
        if any(page.game.get()!=a.game.get() for page in self.pages):
            flow.select(a.game.get(),initial=True)
        a.nb.select(a.page_static)
        from . import gen34
        if gen34.enabled():
            flow.gen34 = gen34.Switch(flow)
            flow.gen34.restore_view(self)
        # Restore the game/task on region relaunch, never carry a save or prediction across.
        try:
            wanted=json.loads(self.handoff.read_text('utf-8'))
            self.handoff.unlink()
            if wanted['region']==self.region:
                self.game(wanted['game'])
                self.navigate(int(wanted['tab']))
        except (OSError,ValueError,KeyError,TypeError,IndexError):
            pass
        # A still-open player can outlive the desktop window. Reconnect only
        # to the validated working save for this region, never an old .sav.
        self.check_game()
        if self.connected_game and self.connected_game!=a.game.get():
            flow.select(self.connected_game)
        self.sync()
        self.tick()

    def opening_game(self):
        return any(p.proc and p.mode=='manual' for p in self.pages[:2])

    def check_game(self):
        if self.app.any_running():
            # The worker temporarily owns the game while capturing a position.
            self.next_probe=0
            return
        self.connected_game=None if self.app.egg_win.active() else self.flow.hunt_game()
        self.next_probe=time.monotonic()+1

    def tick(self):
        p=self.app.current_page()
        if p in self.pages[:2] and (self.app.any_running() or time.monotonic()>=self.next_probe):
            self.check_game()
        if p in self.panels:
            self.panels[p].refresh()
        self.root.after(175,self.tick)

    def navigate(self,i):
        # Starting mGBA is shared. A capture, search or run still belongs to one tab.
        if (self.app.any_running() and self.app.current_page() is not self.pages[i]
                and not (i<2 and self.opening_game())):
            return self.flow.warn('任务正在进行。点「停止」后再切换。')
        self.app.nb.select(self.tabs[i])
        self.sync()

    def sync(self):
        if not self.flow or not hasattr(self,'pages'):return
        p=self.app.current_page()
        i=self.pages.index(p)
        if i<2:self.check_game()
        if i!=1:
            self.panels[self.app.starter_win].close_position()
        key=self.gui.GAMES[p.game.get()][0]
        for j,b in enumerate(self.nav):
            b.update_state(on=j==i,icon=self.image(TASKS[j][1]+('on' if i==j else 'dark')))
        for slug,button in self.games.items():
            button.update_state(on=slug==key)
        item=next(x for x in GBA.games if x.key==key)
        self.state.configure(text=item.title+' · '+('日版' if self.region=='jp' else '美版'))
        if i==3:
            self.tid_export.pack(side='right',padx=12)
        else:
            self.tid_export.pack_forget()
            if i==1:self.panels[p].ensure_target()
            self.panels[p].refresh()

    def selected_static(self):
        if self.flow:
            self.panels[self.app.starter_win].show_species()

    def imported(self,page):
        self.connected_game=None
        self.next_probe=0
        if page in self.pages[:2]:
            wild,static=self.pages[:2]
            # Import already invalidated both prediction tables. Update the
            # other panel's save metadata without importing or opening it again.
            other=wild if page is static else static
            if other.game.get()==page.game.get():
                if other is wild:
                    title,wild.save_text,species=self.gui.map_species(wild.game.get(),wild.method.get())
                    wild.cond_title.config(text=title)
                    wild.save_lbl.config(text=wild.save_text)
                    wild.set_species(species)
                else:
                    static.save_lbl.config(text=wild.save_text.splitlines()[0] if wild.save_text else '')
        self.sync()

    def game(self,slug):
        if self.app.current_page().game.get()==self.codes[slug]:return
        if self.app.any_running():
            return self.flow.warn('任务正在进行。点「停止」后再切换游戏。')
        if self.app.egg_win.active():
            return self.flow.warn('请先保存进度并关闭孵蛋窗口，再切换游戏。')
        self.flow.select(self.codes[slug])
        self.sync()

    def change_region(self,index):
        self.app.region_box.current(index)
        self.flow.change_region()

    def before_region(self,target):
        from pilot_save_ui import _owned_games
        if self.app.egg_win.active() or _owned_games()[1]:
            self.flow.warn('切换地区前，请先保存并关闭当前游戏。')
            return False
        page=self.app.current_page()
        try:
            self.handoff.write_text(json.dumps(dict(region=target,game=self.gui.GAMES[page.game.get()][0],
                                                     tab=self.pages.index(page))),encoding='utf-8')
        except OSError:
            pass
        return True

    def popup(self,button,entries):
        if self.menu is not None:
            self.menu.destroy()
        self.menu=menu=tk.Menu(self.root,tearoff=False,font=font(14))
        for label,command in entries:
            menu.add_command(label=label,command=command,state='normal' if command else 'disabled')
        menu.tk_popup(button.winfo_rootx(),button.winfo_rooty()+button.winfo_height())

    def generation_menu(self):
        if self.menu is not None:
            self.menu.destroy()
        self.menu=menu=tk.Menu(self.root,tearoff=False,font=font(14))
        self.gen_choice=tk.IntVar(self.root,value=3)
        def select(n):
            self.gen_choice.set(3)
            if n!=3:
                self.flow.gen34.switch(generation=n)
        from . import gen34
        for n in range(3, 7 if gen34.with_gen6() else 6):
            label = '第六世代' if n == 6 else GENERATIONS[n].title
            menu.add_radiobutton(label=label+'        ',variable=self.gen_choice,
                                 value=n,command=lambda generation=n: select(generation))
        menu.tk_popup(self.gen.winfo_rootx(),self.gen.winfo_rooty()+self.gen.winfo_height())

    def generations(self):
        if self.app.any_running() or self.app.egg_win.active():return
        self.popup(self.gen,[(g.title+'  ·  '+g.platform+('' if g.activate else '（暂未开放）'),
                              (lambda item=g:item.activate(self)) if g.activate else None)
                             for g in GENERATIONS.values()])

    def settings(self):
        p=self.app.current_page()
        self.popup(self.options,[('任务选项',getattr(p,'options',self.app.options)),
                                 ('导入游戏文件…',self.flow.choose),
                                 ('键位对照',self.keys),('复制报错信息',p.out.copy)])

    def save_menu(self):
        from pilot_save_ui import _choose_directory
        p=self.app.current_page()
        self.popup(self.saves,[('导入存档…',None if p is self.app.tidsid_win else p.b_import.invoke),
            ('选择游戏或存档…',self.flow.choose),('一键保存并导出',self.app.export_button.invoke),
            ('选择导出文件夹…',lambda:_choose_directory(self.flow)),('打开导出文件夹',self.flow.open_folder),
            ('上次存档另存为…',lambda:self.flow.export(p,choose=True))])

    def keys(self):
        messagebox.showinfo('默认键位','方向键　移动\nZ / X　确认 / 取消\nEnter　START\n退格键　SELECT\nA / S　L / R\n空格　加速\nP　暂停或继续\n\n自定义按键以模拟器「键位」菜单为准。',parent=self.root)


class Hunt:
    """One view for wild, static and egg hunts. All actions use the original commands."""
    def __init__(self,desk,owner,index,left,right,dock,footer):
        self.desk,self.o,self.index=desk,owner,index
        self.footer=footer
        self.scroller=left.master
        self.is_static=index==1
        self.egg=index==2
        self.advanced=False
        self.signature=None
        self.content_state=None
        if self.egg:
            owner.show_iv_filters=lambda visible:self.sync_filters()
        self.prepare_controls(dock)
        self.prepare_results(right)

    def fit_shared(self,unit):
        # Keep the original widgets and selections, including advanced filters.
        x=lambda n:round(n*unit)
        o=self.o
        dock=self.capture.master
        dock.master.config(width=max(306,x(364)))
        dock.config(padx=x(21),pady=x(19))
        self.capture.config(height=x(42))
        self.capture.update_state(px=x(14))
        p=o.condition_panel
        p.head.pack_configure(padx=x(21),pady=(x(20),0))
        p.title.config(font=font(x(18),True))
        p.body.config(padx=x(21),pady=x(11))
        self.help.update_state(px=x(13))
        self.grid.columnconfigure(0,minsize=x(146))
        for w in self.grid.grid_slaves():
            if isinstance(w,(tk.Label,ttk.Combobox,tk.Checkbutton,tk.Entry,ttk.Entry)):
                w.config(font=font(x(14)))
        self.filters.update_state(px=x(13))
        self.tiprow.config(padx=x(11),pady=x(10))
        self.tip.config(font=font(x(13)),wraplength=max(210,x(247)))
        if self.is_static:
            for b in self.card_buttons:b.config(width=x(85),height=max(73,x(87)))
            self.position_button.config(width=max(80,x(86)))
            self.position_button.update_state(px=x(13))
            self.place.config(wraplength=max(117,x(166)))
        elif not self.egg:
            for b in self.method_buttons.values():
                b.config(width=x(120),height=x(42))
                b.update_state(px=x(14))
        rp=o.results_panel
        rp.head.pack_configure(padx=x(22),pady=(x(16),0))
        rp.body.config(padx=x(21),pady=x(12))
        rp.title.config(font=font(x(18),True))
        self.context.config(font=font(x(13)))
        self.footer.config(padx=x(21),pady=x(8))
        for b in self.footer.winfo_children():
            if isinstance(b,tk.Button):
                b.config(font=font(x(13),True),padx=x(9),pady=x(6))

    def prepare_controls(self,dock):
        o=self.o
        panel=o.condition_panel
        panel.configure(highlightthickness=0)
        panel.head.pack_configure(padx=21,pady=(20,0))
        panel.body.config(padx=21,pady=11)
        panel.title.config(text=('遇敌方式','定点目标','孵蛋刷闪')[self.index],font=font(18,True))
        self.help=Button(panel.head,'操作说明',self.guide,91,28,self.desk.image('CircleHelpmuted'),px=13)
        self.help.pack(side='right')
        grid=o.filter_grid
        self.grid=grid
        self.first=(0,4,1)[self.index]
        self.extras=[]
        # Keep actual filter widgets and variables, including the IV rules and validation.
        for w in grid.grid_slaves():
            row=int(w.grid_info()['row'])
            if self.first+2<=row<=self.first+4:
                w.grid_configure(pady=(5,0))
                if isinstance(w,(ttk.Combobox,tk.Label)):w.config(font=font(14))
                self.extras.append(w)
                w.grid_remove()
        for w in panel.body.pack_slaves():
            if w is not grid:w.pack_forget()
        grid.columnconfigure(0,minsize=146)
        check=grid.grid_slaves(row=self.first,column=0)[0]
        check.grid_configure(row=self.first+1,column=0,columnspan=1,sticky='w',pady=(16,3))
        check.config(font=font(14))
        # Move the range above the shiny check without changing the backend variables.
        for w in grid.grid_slaves(row=self.first+1):
            if w is not check:
                w.grid_configure(row=self.first,pady=(16,0))
                if isinstance(w,tk.Label):w.config(text='搜索范围（帧）',font=font(14))
                else:w.config(font=font(14))
        self.filters=Button(grid,'筛选条件',self.toggle,98,31,self.desk.image('SlidersHorizontalmuted'),px=13)
        self.filters.grid(row=self.first+1,column=1,sticky='e',pady=(16,3))
        if not self.is_static:
            self.make_tip(panel.body)
            self.tiprow.pack(fill='x',before=grid,pady=(12,5))
        if self.is_static:
            for w in grid.grid_slaves():
                if int(w.grid_info()['row'])<4:w.grid_remove()
            # Place the real target selector above the choices using its own reserved rows.
            o.guide_box.grid(row=0,column=0,columnspan=2,sticky='we',pady=(6,0))
            o.guide_box.config(font=font(14))
            self.cards=tk.Frame(grid,bg=PAPER)
            self.cards.grid(row=1,column=0,columnspan=2,sticky='ew',pady=(16,0))
            self.card_buttons=[]
            for i in range(3):
                self.cards.columnconfigure(i,weight=1,uniform='starter')
                b=Button(self.cards,'',lambda n=i:self.select_card(n),85,87,style='starter')
                b.grid(row=0,column=i,padx=(0 if i==0 else 5,0 if i==2 else 5),sticky='ew')
                self.card_buttons.append(b)
            self.make_tip(grid)
            self.tiprow.grid(row=3,column=0,columnspan=2,sticky='ew',pady=(15,5))
            self.all_button=Button(panel.body,'定点一览',lambda:guides.index(self.desk),102,29,self.desk.image('BookOpenmuted'),px=13)
        elif not self.egg:
            self.methods=tk.Frame(panel.body,bg=PAPER)
            self.methods.pack(fill='x',before=self.tiprow,pady=(6,0))
            self.method_buttons={}
            for code,label in [('scent','甜甜香气'),('fish','钓鱼')]:
                b=Button(self.methods,label,lambda c=code:self.method(c),120,42,style='game')
                b.pack(side='left',fill='x',expand=True,padx=(0,4) if code=='scent' else (4,0))
                self.method_buttons[code]=b
            for w in grid.grid_slaves(row=5):w.grid_configure(pady=(12,0))
        if self.desk.shared_window:
            self.capture=Button(dock,'导入存档',self.enter,200,42,style='primary')
        else:
            self.capture=Button(dock,'一键刷蛋' if self.egg else '读取当前位置',self.read_position,200,44,
                                self.desk.image('ScanLinelight'),'capture')
        self.capture.pack(fill='x',side='bottom')
        self.list_actions=tk.Frame(dock,bg=PAPER)
        self.find=Button(self.list_actions,'检索当前列表',o.b_search.invoke,160,36,style='primary')
        self.find.pack(side='left',fill='x',expand=True)
        if not self.egg:
            o.b_search.configure(command=self.filter_list)
            o.tools.local_filter=self.filter_list
            o.tools.auto.set(False)
            self.restore=Button(self.list_actions,'显示全部',lambda:self.filter_list(restore=True),98,36,style='select',px=13)
            self.restore.pack(side='right',padx=(9,0))
            self.research=Button(panel.body,'重新搜索',self.new_search,104,29,self.desk.image('RefreshCwmuted'),px=13)
            self.reseed=tk.Frame(panel.body,bg=PAPER)
            self.reset=Button(self.reseed,'重启换种子',o.b_reset.invoke,112,31,self.desk.image('RefreshCwmuted'),px=13)
            self.reset.pack(side='left')
            self.auto=tk.Checkbutton(self.reseed,text='无结果时自动重启换种子',variable=o.auto_reseed,
                                     bg=PAPER,activebackground=PAPER,font=font(12),bd=0,highlightthickness=0)
            self.auto.pack(side='right')
        self.sync_filters()

    def toggle(self):
        self.advanced=not self.advanced
        self.sync_filters()
        # On shorter windows bring the new fields into view, keeping the toggle accessible.
        cv=self.scroller
        cv.update_idletasks()
        offset=self.filters.winfo_rooty()-cv.winfo_rooty()+cv.canvasy(0)-3
        height=cv.bbox('all')[3]
        bottom=self.o.iv_frame if self.o.iv_frame.winfo_manager() else self.grid
        end=bottom.winfo_rooty()-cv.winfo_rooty()+cv.canvasy(0)+bottom.winfo_height()+6
        top=min(offset,end-cv.winfo_height()) if self.advanced else 0
        cv.yview_moveto(max(0,top)/max(1,height))

    def sync_filters(self):
        o=self.o
        for w in self.extras:
            if self.advanced:w.grid()
            else:w.grid_remove()
        o.iv_toggle.pack_forget()
        o.iv_frame.pack_forget()
        if not self.egg:self.research.pack_forget()
        if self.advanced and not (self.egg and o.em):
            o.iv_frame.pack(fill='x',pady=(12,0))
        self.filters.update_state(title='收起筛选' if self.advanced else '筛选条件')
        o.b_search.pack_forget()
        if not self.egg:
            self.reseed.pack_forget()
            if self.desk.gui.can_reseed(o):
                self.reseed.pack(fill='x',pady=(6,0))
        if self.is_static:
            self.all_button.pack_forget()
            self.all_button.pack(anchor='w',pady=(6,0))
        self.has_search=None
        self.sync_search()

    def sync_search(self):
        o=self.o
        show=bool(o.rows and (not self.egg or o.ready))
        research=not self.egg and bool(o.tools.filter_context or o.rows)
        busy=self.desk.app.any_running()
        state=show,research,busy,str(o.b_search['state'])
        if state==self.has_search:return
        self.has_search=state
        if show:
            self.list_actions.pack(side='bottom',fill='x',pady=(0,9))
        else:
            self.list_actions.pack_forget()
        self.find.update_state(blocked=busy or state[-1]=='disabled')
        if not self.egg:
            self.restore.update_state(blocked=busy)
            self.research.update_state(blocked=busy)
            if research:
                self.research.pack(anchor='w',pady=(6,0))
            else:
                self.research.pack_forget()

    def new_search(self):
        if not self.desk.app.any_running():
            self.o.start('search')

    def filter_list(self,automatic=False,restore=False):
        o=self.o
        if self.desk.app.any_running() or not o.rows:return
        if o.tools.timer:
            self.desk.root.after_cancel(o.tools.timer)
            o.tools.timer=None
        try:
            indices=None if restore else predictions.matching_indices(o,self.desk.gui)
        except (ValueError,tk.TclError) as exc:
            if not automatic:
                messagebox.showerror('筛选条件有误',str(exc),parent=self.desk.root)
            return
        predictions.display(o,indices)
        self.desk.gui.run_button_state(o.b_run,False)
        if restore:
            msg=f'已显示全部 {len(o.rows):,} 个目标。'
        elif not indices:
            msg='当前列表没有符合条件的目标。请放宽条件或点「显示全部」。'
        else:
            msg=f'筛出 {len(indices):,} 个目标。选中一行，再点「刷选中目标」。'
        o.status.config(text=msg,fg=INK)
        self.refresh()

    def method(self,code):
        if not self.desk.app.any_running():
            self.o.method.set(code)
            self.o.change_method()
            self.refresh()

    def make_tip(self,parent):
        self.tiprow=tk.Frame(parent,bg=BG,padx=11,pady=10)
        text(self.tiprow,image=self.desk.image('MapPinmuted')).grid(row=0,column=0,sticky='nw',padx=(0,7),pady=(2,0))
        self.place=text(self.tiprow,'',14,INK,True,justify='left',wraplength=166 if self.is_static else 254,anchor='w')
        self.place.grid(row=0,column=1,sticky='w')
        self.tip=text(self.tiprow,'',13,'#4b5059',justify='left',wraplength=254,anchor='w')
        self.tip.grid(row=1,column=1,columnspan=2 if self.is_static else 1,sticky='w',pady=(4,0))
        if self.is_static:
            self.preview=None
            self.tiprow.columnconfigure(1,weight=1)
            for part in [self.tiprow,*self.tiprow.winfo_children()]:
                part.configure(cursor='hand2')
                part.bind('<Button-1>',lambda _:self.open_position())
            self.position_button=Button(self.tiprow,'查看站位图',self.open_position,86,26,style='shot',px=13)
            self.position_button.grid(row=0,column=2,sticky='e',padx=(6,0))

    def open_position(self):
        key=self.o.target_key
        if key not in self.o.guide_keys.values():
            return
        if self.preview is None or not self.preview.winfo_exists():
            self.preview=guides.PositionPreview(self.o.results_panel)
        self.preview.show(key,self.o.paths()[1])
        self.preview.lift()
        self.preview.focus_set()

    def close_position(self):
        if self.preview is not None and self.preview.winfo_exists():
            self.preview.destroy()
        self.preview=None

    def show_tip(self,g):
        if self.is_static:
            # Keep the floor number together even when the filter scrollbar is visible.
            size=next((px for px in (14,13) if self.place.tk.call('font','measure',font(px,True),g.place)<=166),12)
            self.place.configure(font=font(size,True))
        self.place.configure(text=g.place)
        copy=g.need+'\n'+g.stop if self.egg or (self.is_static and g.need==guides.SLOT) else g.stop
        if self.desk.shared_window:
            self.tip.configure(text=copy)
        else:self.tip.configure(text=guides.wrap(self.tip,copy,247),wraplength=0)

    def guide(self):
        if self.is_static:
            if self.o.target_key:
                return guides.view_static(self.desk.root,self.o.target_key,self.o.paths()[1])
            return guides.index(self.desk)
        slug,code,_,_=self.desk.gui.GAMES[self.o.game.get()]
        if self.egg:return guides.view_egg(self.desk.root,code)
        return guides.view_wild(self.desk.root,self.o.method.get(),code,slug)

    def ensure_target(self):
        o=self.o
        if o.target_key not in o.guide_keys.values() and not o.proc:
            key='hoenn_starter' if 'hoenn_starter' in o.guide_keys.values() else KANTO[0]
            self.select_target(key)
        self.show_species()

    def select_target(self,key):
        o=self.o
        label=next((label for label,k in o.guide_keys.items() if k==key),None)
        if label and not o.proc:
            o.guide.set(label)
            o.pick_target()

    def select_card(self,i):
        if self.desk.app.any_running():return
        o=self.o
        if o.target_key=='hoenn_starter':
            if o.prize_box.current()!=i:
                o.prize_box.current(i)
                o.change_prize()
        elif o.target_key in KANTO:
            self.select_target(KANTO[i])
        self.show_species()

    def show_species(self):
        from automation.static_hunt import T
        o=self.o
        key=o.target_key
        if key not in T:return
        for w in (o.prize_box,o.prize_lbl,o.prize_hint):
            w.grid_remove()
        if key=='prize':
            o.prize_lbl.grid(row=2,column=0)
            o.prize_box.grid(row=2,column=1)
        if key=='hoenn_starter' or key in KANTO:
            kanto=key in KANTO
            self.cards.grid()
            current=KANTO.index(key) if kanto else o.prize_box.current()
            for i,(num,label) in enumerate(KANTO_NAMES if kanto else STARTERS):
                self.card_buttons[i].update_state(title=label,icon=self.desk.image('p'+str(num),3,2),on=i==current)
        else:
            self.cards.grid_remove()
        code=o.paths()[1]
        self.show_tip(guides.static_guide(key,code))
        if self.preview is not None and self.preview.winfo_exists():
            self.preview.show(key,code)

    def prepare_results(self,right):
        o=self.o
        p=o.results_panel
        p.config(highlightthickness=0)
        p.head.pack_configure(padx=22,pady=(16,0))
        p.title.config(font=font(18,True))
        p.body.config(padx=21,pady=12)
        self.export=Button(p.head,'一键导出' if self.desk.shared_window else '一键保存并导出',
                           self.desk.app.export_button.invoke,117 if self.desk.shared_window else 138,35,
                           self.desk.image('FolderOutputmuted'),px=13)
        self.export.pack(side='right',before=o.b_refresh)
        self.export.bind('<Button-3>',lambda e:self.desk.save_menu())
        self.counter=text(p.head,'  0  ',12,MUTED,True,bg=BG)
        self.counter.pack(side='left',padx=10)
        self.actions=tk.Frame(p.body,bg=PAPER)
        self.actions.pack(fill='x',before=o.log_toggle.master)
        self.context=text(self.actions,'',13,MUTED,anchor='w',justify='left')
        self.context.pack(fill='x',pady=(0,10))
        self.context.bind('<Configure>',lambda e:self.context.config(wraplength=max(100,e.width-5)))
        self.table=o.tree.master
        from . import gen34
        self.forecast=None
        if gen34.with_gen5():
            from .target_table import PredictionView
            self.forecast=o.prediction_view=PredictionView(o,self.egg)
            if self.desk.shared_window:
                # Keep the real column widths and empty grid visible before import.
                self.idle_tip=text(self.forecast.body,'',14,MUTED,bg=PAPER)
                self.idle_tip.bind('<Button-1>',lambda e:self.capture.invoke())
                # Use the live action bar, including the keyboard-accessible
                # options and run command, for an empty prediction list too.
                o.b_run.config(text='刷选中目标',disabledforeground='#989ca3',width=13)
        self.empty=tk.Frame(p.body,bg=PAPER,highlightthickness=0)
        tk.Frame(self.empty,bg=LINE,height=1).pack(fill='x')
        self.center=tk.Frame(self.empty,bg=PAPER)
        self.center.place(relx=.5,rely=.5,anchor='center')
        self.heading=text(self.center,'',23,INK,True)
        self.heading.pack()
        self.lead=text(self.center,'',14,MUTED,wraplength=400,justify='center')
        self.lead.pack(pady=(10,23))
        self.start=Button(self.center,'导入存档',self.enter,163,46,self.desk.image('FolderInputmuted'),'primary',15)
        self.start.pack()
        self.log_state=text(o.log_toggle.master,'',13,MUTED)
        if self.desk.shared_window:self.log_state.place(x=106,y=19,anchor='w')
        else:self.log_state.place(relx=1,x=-12,y=19,anchor='e')
        o.log_toggle.config(text='›   运行日志',font=font(13),fg=MUTED)
        o.log_toggle.master.config(highlightthickness=0)
        tk.Frame(o.log_toggle.master,bg=LINE,height=1).pack(fill='x',before=o.log_toggle)
        self.footer.config(bg=PAPER,padx=21 if self.desk.shared_window else 12,pady=8)
        o.dot.config(bg=PAPER)
        o.status.config(bg=PAPER,font=font(13))
        for button in self.footer.pack_slaves():
            if isinstance(button,tk.Button):
                button.config(font=font(13,True),padx=9,pady=6)
        self.in_results=False

    def enter(self):
        if self.desk.app.any_running() or self.o is not self.desk.app.current_page():return
        o=self.o
        if not self.desk.flow.rom(o):
            self.desk.flow.choose()
            return
        was_ready=self.ready()
        if not self.egg:self.desk.check_game()
        if self.ready():
            o.b_capture.invoke()
        elif was_ready:
            self.refresh()
        else:
            o.b_import.invoke()

    def read_position(self):
        if self.desk.app.any_running() or self.o is not self.desk.app.current_page():return
        if not self.egg:self.desk.check_game()
        if self.ready():
            self.o.b_capture.invoke()
        else:
            self.refresh()

    def ready(self):
        if self.egg:return bool(self.o.active() and not getattr(self.o.session,'finished',False))
        return self.o.game.get()==self.desk.connected_game

    def refresh(self):
        o=self.o
        active=bool(o.proc)
        label=o.game.get()
        key=(label,getattr(o,'target_key',None),None if self.index else o.method.get())
        if key!=self.signature:
            self.signature=key
            self.sync_filters()
            if self.is_static:self.show_species()
            elif self.egg:
                self.show_tip(guides.egg_guide(o.details()[1]))
            else:
                for code,b in self.method_buttons.items():
                    b.update_state(on=o.method.get()==code)
                self.show_tip(guides.wild_guide(o.method.get(),self.desk.gui.GAMES[label][1]))
        self.sync_search()
        if self.is_static and o.target_key=='hoenn_starter' and o.prize_box.winfo_manager():
            self.show_species()
        ready=self.ready()
        opening=not self.egg and self.desk.opening_game()
        has_game=bool(self.desk.flow.rom(o))
        busy=self.desk.app.any_running() or getattr(self.desk.app,'saving_game',False)
        gated=busy or not ready or str(o.b_capture['state'])=='disabled'
        if self.desk.shared_window:
            label_now=('一键刷蛋' if self.egg else '读取当前位置') if ready else (
                '正在打开…' if opening else '导入存档' if has_game else '选择游戏文件')
            self.capture.update_state(title=label_now,blocked=gated if ready else busy or opening)
        else:self.capture.update_state(blocked=gated)
        if not self.egg:
            enabled='disabled' if busy else 'normal'
            if str(self.auto['state'])!=enabled:self.auto.config(state=enabled)
            self.reset.update_state(blocked=gated)
        # Do not enumerate thousands of rows on every event-loop turn.
        if self.egg:
            n=len(o.tree.get_children()) if not active else 0
            total=n
        else:
            n=len(o.tools.indices())
            total=len(o.rows)
        show=bool(total or active or o.out.issue or (self.egg and o.path))
        info=(show,ready,opening,has_game,active,n,total,busy,o.status['text'],str(o.out.issue),
              o.save_lbl['text'],o.cond_title['text'],o.hint_lbl['text'],key)
        if self.content_state==info:return
        self.content_state=info
        if self.forecast:self.forecast.redraw()
        self.counter.config(text=f'  {n:,} / {total:,}  ' if total!=n else f'  {n:,}  ')
        # The export command checks the live job state, including the last event-loop tick.
        self.export.update_state(blocked=bool(getattr(self.desk.app,'saving_game',False)))
        if self.desk.shared_window and self.forecast:
            if ready or show:
                if not self.export.winfo_manager():self.export.pack(side='right')
            else:self.export.pack_forget()
            if show:
                if not o.b_stop.winfo_manager():
                    o.b_stop.pack(side='right',after=o.b_run,padx=10)
                self.idle_tip.place_forget()
                self.context.config(anchor='w')
        if show:
            if not self.footer.winfo_manager():
                self.footer.pack(side='bottom',fill='x',before=o.results_panel)
            self.empty.pack_forget()
            if not self.table.winfo_manager():self.table.pack(fill='both',expand=True)
            if not o.b_refresh.winfo_manager():o.b_refresh.pack(side='right')
            if not n and total:
                self.context.config(text='当前列表没有符合条件的目标。放宽条件或点「显示全部」。')
            elif self.forecast and self.forecast.group_count>1 and n:
                self.context.config(text=str(o.cond_title['text'])+'     每排数字是一组可能的个体值')
            elif self.forecast and active and not n:
                self.context.config(text='正在读取游戏中的位置和队伍。')
            else:
                self.context.config(text=o.hint_lbl['text'] if self.egg else
                                    '   '.join(str(s) for s in (o.cond_title['text'],o.save_lbl['text']) if s))
            if not self.actions.winfo_manager():self.actions.pack(fill='x',before=o.log_toggle.master)
        elif self.desk.shared_window and self.forecast:
            self.empty.pack_forget()
            o.b_refresh.pack_forget()
            if not self.footer.winfo_manager():
                self.footer.pack(side='bottom',fill='x',before=o.results_panel)
            o.b_stop.pack_forget()
            self.desk.gui.run_button_state(o.b_run,False)
            o.b_run.config(bg='#f1f1f2',highlightbackground='#f1f1f2')
            if not self.actions.winfo_manager():self.actions.pack(fill='x',before=o.log_toggle.master)
            self.context.config(anchor='e',text='正在打开游戏…' if opening else '手动操作' if ready else '未启动')
            if not self.table.winfo_manager():self.table.pack(fill='both',expand=True)
            if not has_game:hint='请先选择游戏文件'
            elif opening:hint='正在打开游戏，请稍候…'
            elif ready:hint='面朝培育屋爷爷，点击「一键刷蛋」' if self.egg else '按左侧提示站好，点击「读取当前位置」'
            else:hint='拖入存档，或点击「导入存档」开始'
            self.idle_tip.config(text=hint,cursor='' if self.capture.blocked else 'hand2')
            self.idle_tip.place(relx=.5,rely=.5,anchor='center')
            self.idle_tip.lift()
        else:
            self.footer.pack_forget()
            self.actions.pack_forget()
            self.table.pack_forget()
            o.b_refresh.pack_forget()
            if not self.empty.winfo_manager():self.empty.pack(fill='both',expand=True)
            if not has_game:
                head,lead,title='添加游戏文件','拖入 .gba 游戏文件，也可以和 .sav 存档一起拖入。','选择游戏文件'
            elif opening:
                head,lead,title='正在打开游戏','游戏打开后，在当前窗口继续游戏。','正在打开…'
            elif ready and self.egg:
                head,lead,title='面朝培育屋爷爷','点击后自动等蛋，已有蛋时直接搜索。','一键刷蛋'
            elif ready:
                head='已连接'+next(item.title for item in GBA.games if item.key==self.desk.gui.GAMES[label][0])
                lead='野生和定点共用当前存档。按左侧提示站好后，直接读取位置。'
                title='读取当前位置'
            elif self.desk.integrated:
                head='导入存档，开始'+TASKS[self.index][0]
                lead,title='选择 .sav 或 .dsv 文件，或将存档直接拖到这里','导入存档'
            else:
                head='把 .sav 存档拖到这里'
                lead,title='导入后会自动打开游戏','导入存档'
            self.heading.config(text=head)
            self.lead.config(text=lead)
            icon=None if ready and not self.egg else self.desk.image('FolderInputmuted')
            self.start.update_state(title=title,blocked=busy,icon=icon)
        state=str(o.status['text'])
        if opening:
            state='正在打开游戏…'
        elif not show and not ready:
            state='等待导入存档' if has_game else '请先添加游戏文件'
        elif not show and state in ('就绪',''):
            state='请按左侧提示操作'
        if show:
            state='展开日志查看详情' if o.out.issue else ''
        self.log_state.config(text=state if len(state)<=24 else state[:22]+'…')
