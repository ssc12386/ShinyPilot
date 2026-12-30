import queue,threading
from pathlib import Path
import tkinter as tk
from tkinter import ttk,filedialog,messagebox
from i18n import L
from egg_tasks import dispatch,digest,index,checked_position,slot
from egg_data import read,GAMES,describe,is_shiny
from egg_session import EggSession, matches_ivs
from egg_predict import Forecast, offspring_base, egg_species
from rng.names_en import species_en
from rng.names_zh import species_zh
from rng.pokemon import NATURES_EN,NATURES_ZH,gender_of
from rng.rom_data import RomData
import ability_names as abilities

class EggPage:
    def __init__(self,app,page,games,button):
        self.app=app; self.root=app.root; self.games=games
        self.game_list=list(games);self.game=tk.StringVar(value=app.game.get())
        self.proc=self.session=self.path=self.data=self.rom=None
        self.last=self.game.get();self.rows=[];self.phase='';self.natures=L(NATURES_ZH,NATURES_EN)
        self.events=queue.Queue()
        import gui as G
        self.G=G
        self.choose_save=self.load
        self.run_selected=self.execute
        self.limit=tk.IntVar(value=500)
        G.action_row(page,self,'')
        row=self.b_capture.master
        self.b_capture.config(text=L('◎  一键刷蛋','◎  Find eggs'))
        guide=button(row,L('查看站位图','Position guide'),self.guide,'link')
        guide.pack(side='left',before=self.hint_lbl,padx=(10,0))
        self.note=self.hint_lbl
        self.note.pack_configure(expand=True)
        self.note.bind('<Configure>',lambda e:self.note.config(wraplength=max(140,e.width-8)))
        G.position_bar(page,self,L('使用说明','How to use'),'')
        left,right=G.hunt_body(page,self,self)
        self.run=self.b_run
        self.cancel=self.b_stop
        grid,r=G.condition_panels(self,left,first_row=1)
        self.badge=tk.Label(grid,bg=G.PANEL,fg=G.NAVY_DK,font=(G.FONT,10,'bold'),pady=4)
        self.badge.grid(row=0,column=0,columnspan=2,sticky='w')
        self.ck=grid.grid_slaves(row=1,column=0)[0]
        self.ck.config(command=self.refresh)
        self.fields=[grid.grid_slaves(row=i,column=1)[0] for i in (2,4,3)]
        self.fields.append(self.ability_box)
        for cb in self.fields[1:]:cb.bind('<<ComboboxSelected>>',lambda e:self.refresh())
        self.retry=self.b_search
        self.iv_widgets=[]
        for frame in grid.master.winfo_children():
            if frame is grid:continue
            for w in frame.winfo_children():
                if isinstance(w,(ttk.Combobox,ttk.Spinbox,tk.Button)):self.iv_widgets.append(w)
        for mode,val in self.ivs.values():
            for var in (mode,val):var.trace_add('write',self.filter_changed)
        self.actions=[self.b_import,self.b_capture,guide]
        cols=[('wait',L('帧数','Frames'),88),('species',L('种类','Species'),155),
              ('gender',L('性别','Gender'),72),('nature',L('性格','Nature'),100),
              ('ability',L('特性','Ability'),116),('ivs',L('个体值','IVs'),200)]
        t=G.target_table(self,right,cols,'',display=[c[0] for c in cols])
        t.column('ivs',minwidth=178)
        sx=ttk.Scrollbar(t.master,orient='horizontal',command=t.xview)
        t.config(xscrollcommand=sx.set);sx.pack(side='bottom',fill='x',before=t)
        self.iv_picker=None
        self.default_run_text=self.run.cget('text')
        self.count=tk.Label(self.b_refresh.master,bg=G.PANEL,fg=G.MUTED,font=(G.FONT,9))
        self.count.pack(side='right',padx=6)
        self.progress=ttk.Progressbar(self.b_refresh.master,length=105)
        t.bind('<<TreeviewSelect>>',lambda e:self.buttons())
        t.bind('<Double-1>',self.double_click)
        t.bind('<Return>',lambda e:self.execute())
        self.reset()
        self.was_alive=False
        self.root.after(600,self.watch)
    def options(self):
        G=self.G
        w=tk.Toplevel(self.root,bg=G.PANEL,padx=18,pady=12)
        w.transient(self.root);w.title(L('孵蛋选项','Breeding options'))
        def line(text):
            tk.Label(w,text=text,justify='left',bg=G.PANEL,fg=G.NAVY_DK,font=(G.FONT,10)).pack(anchor='w',pady=4)
        line(L('显示结果上限（仅影响列表）','Display limit (list only)'))
        box=ttk.Combobox(w,values=[50,100,500,1000,5000,65536],state='readonly',textvariable=self.limit)
        box.pack(anchor='w');box.bind('<<ComboboxSelected>>',lambda e:self.refresh())
        if self.data:
            line(L('亲代个体值    HP / 攻 / 防 / 特攻 / 特防 / 速','Parents    HP / Atk / Def / SpA / SpD / Spe'))
            for m in self.data[0]:
                line(self.name(m)+'  '+self.sex_of(m)+'  '+self.natures[m['nature']]+'  '+' / '.join(map(str,describe(m)[2])) if m else L('未寄存','Empty'))
        line(L('导入同一存档后，可恢复上次搜索的位置和列表。','Import the same save to restore the previous position and list.'))
        b=G.flat_button(w,L('恢复上次位置和列表','Restore position and results'),lambda:(w.destroy(),self.launch(True)))
        b.pack(fill='x',pady=4)
        if not self.path or getattr(self.session,'finished',False) or self.proc or not index(self.session).is_file():b.config(state='disabled')
        G.flat_button(w,L('关闭','Close'),w.destroy).pack(pady=5)
    def start(self,mode):
        if mode=='manual':return self.launch()
        if mode=='search':
            if not self.ready or not self.rows:return
            if self.iv_rules() is None:return
            try:count=self.G.parse_frames(self.max_wait.get())
            except ValueError as exc:self.message(str(exc),'err');return
            self.refresh()
            if count>self.searched:
                self.message(L('只筛选了已有结果。要扩大范围，请点「刷新目标」。','Filtered saved results only. Refresh targets to extend the range.'));return
            self.message(L('已用上次读取的结果重新筛选。','Filtered saved results.') if self.tree.get_children() else L('没有符合条件的目标，请放宽筛选。','No matches. Relax filters.'))
            return
        self.capture()
    def detach(self):
        if self.active() and not getattr(self.session,'finished',False):
            try:self.session.c.call('RELEASE ; PASS 1 ; QUIT',timeout=2)
            except Exception:pass
            try:self.session.v.stop_wild_bridge()
            except Exception:pass
    def message(self,text,tag=None):
        self.note.config(text=text)
        self.G.append_log(self.out,text+'\n',tag)
    def double_click(self,event):
        item=self.tree.identify_row(event.y)
        if item and self.tree.identify_region(event.x,event.y)=='cell':
            self.tree.selection_set(item);self.execute()
        return 'break'
    def filter_changed(self,*args):
        if not self.proc and self.phase!='generate':self.refresh()
    def iv_rules(self,quiet=False,stats=None):
        if stats is None and self.em:return ()
        ranges=self.ivs if stats is None else stats
        if hasattr(ranges,'rules'):
            try:return ranges.rules()
            except ValueError as exc:
                if not quiet:self.message(str(exc),'err')
                return None
        rules=[]
        for stat,(mode,value) in ranges.items():
            if mode.get()==L('不指定','Any'):continue
            try:
                n=int(value.get())
                if not 0<=n<=31:raise ValueError
            except ValueError:
                if not quiet:self.message(L('个体值请输入 0 到 31 的整数。','Enter IVs from 0 to 31.'),'err')
                return None
            rules.append((stat,[L('等于','='),L('至少','≥'),L('至多','≤')].index(mode.get()),n))
        return tuple(rules)
    def watch(self):
        if not self.proc:
            live=bool(self.active())
            if self.was_alive and not live:
                if self.iv_picker:self.iv_picker.close()
                self.rows=[];self.phase='';self.ready=None
                self.message(L('模拟器已关闭。','Emulator closed.'))
                self.refresh()
            self.was_alive=live
            self.buttons()
        self.root.after(600,self.watch)
    def details(self):
        slug,code,rom,_=self.games[self.game.get()]
        return GAMES[['emerald','ruby','sapphire','firered','leafgreen'].index(slug)],code,rom
    def reset(self):
        self.was_alive=False
        self.searched=0;self.ready=None;self.measured=False
        self.out.clear()
        self.child_base=None
        abilities.choices(self,None,[])
        self.path=self.session=self.data=self.rom=None;self.phase='';self.rows=[]
        self.set_offspring()
        self.update_guide()
        self.message(L('导入存档后游戏会自动打开。','Import a save to launch the game.'))
        self.status.config(text=L('就绪','Ready'));self.progress['value']=0
        self.refresh()
    def guard(self):
        if self.app.any_running():return False
        return True
    def active(self):return self.session and self.session.alive()
    def on_game(self):
        if self.game.get()==self.last:return
        if self.active() or self.proc:
            self.game.set(self.last)
            messagebox.showinfo('Shiny Pilot',L('请先保存并关闭孵蛋模拟器。','Save and close the breeding emulator first.'));return
        self.last=self.game.get();self.reset()
    def update_guide(self):
        code=self.details()[1]
        self.em=code.startswith('BPE')
        self.show_iv_filters(not self.em)
        where=L('四之岛','Four Island') if code.startswith(('BPR','BPG')) else L('117 号道路','Route 117')
        tip=L(f'在{where}寄存两只亲代，队伍留一个空位。下车、关闭菜单，站在爷爷正下方面朝他，别按 A。\n设置筛选条件，点「一键刷蛋」。选中一行，点「刷选中目标」领取。',
              f'Deposit parents at {where} and leave one party slot free. Face the man from below without pressing A.\nSet filters, click Find eggs, then run a selected row to collect it.')
        if self.em:
            tip=L('117 号道路寄存两只亲代，队伍留一格。下车关菜单，站在爷爷正下方面朝他，别按 A。\n点「一键刷蛋」→ 选性格和生蛋帧 →「选择个体值」→「确认领取」。已有蛋只能选个体值。',
                  'Route 117. Leave a party slot free. Dismount and face the man from below without pressing A.\nFind eggs → select a generation → Choose IVs → Collect egg. Pending eggs have fixed natures.')
        self.save_lbl.config(text=tip)
    def guide(self):
        code=self.details()[1]
        em=code.startswith('BPE')
        island=code.startswith(('BPR','BPG'))
        win=tk.Toplevel(self.root)
        win.title(L('孵蛋刷闪 · 怎么站','Breeding · Where to stand'))
        win.transient(self.root)
        win.configure(bg='white')
        def line(parent,text,bold=False):
            tk.Label(parent,text=text,bg='white',fg='#1f3354',anchor='w',justify='left',
                     font=('Microsoft YaHei UI',10,'bold' if bold else 'normal'),wraplength=480).pack(fill='x',pady=4)
        box=tk.Frame(win,bg='white')
        box.pack(padx=16,pady=10)
        line(box,L('先寄存两只可以生蛋的宝可梦，队伍至少留一个空位。','Deposit compatible parents and leave a free party slot.'))
        tabs=ttk.Notebook(box)
        tabs.pack(fill='x',pady=5)
        def panel(title,key,steps):
            page=tk.Frame(tabs,bg='white')
            tabs.add(page,text=title)
            shot = Path(__file__).resolve().parent / 'assets' / 'static_shots' / ('egg_' + key + '.png')
            if key and shot.is_file():
                img=tk.PhotoImage(file=str(shot)).zoom(2)
                pic=tk.Label(page,image=img,bg='white',borderwidth=0)
                pic.image=img
                pic.pack(pady=5)
            line(page,steps,True)
        place=L('四之岛','Four Island') if island else L('117 号道路','Route 117')
        steps=L('下车并关闭菜单，站在爷爷正下方一格，朝上，别按 A。设置筛选条件后点「一键刷蛋」。没蛋会自动走路等蛋，有蛋就直接搜索。选好一行后点「刷选中目标」领取。',
                'Dismount, close menus and face the man from directly below. Do not press A. Set filters and click Find eggs. The tool walks if needed. Run a selected row to collect.')
        if em:
            steps=L('在爷爷还没蛋时开始。下车关菜单，站在爷爷正下方面朝他，别按 A。点「一键刷蛋」，按闪光、性别和性格选一枚蛋。\n双击生蛋帧，等个体值窗口打开。筛选六项数值，选一行点「确认领取」。也能返回重选。已有蛋时只能选个体值。',
                    'Face the man from below before an egg is pending. Close menus and click Find eggs without pressing A. Double-click a generation frame, filter IVs and select a pickup. Collect or go back. Pending eggs only allow IV selection.')
        panel(place,'island' if island else 'pickup' if em else 'rs',steps)
        line(box,L('搜索时请勿操作模拟器。领蛋后点「一键保存并导出」。孵化需手动完成。',
                   'Leave the emulator alone during search. Save in-game after pickup. Hatch manually.'))
        ttk.Button(box,text=L('关闭','Close'),command=win.destroy).pack(pady=5)
        win.bind('<Escape>',lambda e:win.destroy())
        win.update_idletasks()
        win.geometry('+%d+%d'%(max(0,(win.winfo_screenwidth()-win.winfo_reqwidth())//2),max(0,(win.winfo_screenheight()-win.winfo_reqheight())//2)))
    def load(self):
        if not self.guard() or self.active():return
        f=filedialog.askopenfilename(filetypes=[('GBA','*.sav')])
        if f:return self.import_file(f)
    def import_file(self,f):
        self.reset()
        game,code,rom=self.details()
        try:
            self.session=EggSession(rom,code,f)
            self.session.folder.mkdir(parents=True,exist_ok=False)
            self.session.save=self.session.folder/'input.sav'
            if Path(f).stat().st_size not in (65536,65552,131072,131088):raise ValueError(L('请选择原版游戏 .sav 存档。','Select a valid .sav file.'))
            self.session.save.write_bytes(Path(f).read_bytes())
            self.source_hash=digest(self.session.save)
            d=read(self.session.save,game)
            self.rom=RomData(rom)
            self.path=f;self.show(d);self.imported()
        except Exception as e:
            self.reset();self.message(str(e),'err');return False
        return True
    def set_offspring(self,base=None,pid=None):
        if not base:
            label='—'
        elif pid is None and base in (29,387):
            label=' / '.join(self.name({'species':egg_species(base,n)}) for n in (0,0x8000))
        else:
            label=self.name({'species':egg_species(base,pid or 0)})
        self.badge.config(text=L('子代：','Offspring: ')+label)

    def show(self,d):
        self.data=d
        pp,party,pid=d[:3]
        self.child_base=offspring_base(self.rom,pp)
        self.set_offspring(self.child_base,pid or None)
        self.phase='party';self.rows=[('-',m) for m in party if m['is_egg']]
        self.update_abilities()

    def update_abilities(self):
        ids={egg_species(self.child_base,n) for n in (0,0x8000)} if self.child_base else set()
        if self.phase=='party':
            ids.update(mon['species'] for _,mon in self.rows)
        abilities.choices(self,self.games[self.game.get()][2],ids)

    def imported(self):
        self.message(L('已导入存档副本。','Save copy imported.'))
        self.refresh()
    def name(self,m):return L(species_zh(m['species']),species_en(m['species'])) or str(m['species'])
    def sex_of(self,m):return {'M':'♂','F':'♀'}.get(gender_of(m['pid'],self.rom.gender_ratio(m['species'])),'—')
    def buttons(self):
        active=self.active();idle=not self.proc
        playable=active and not getattr(self.session,'finished',False)
        for b,ok in zip(self.actions,[not active,playable,True]):
            b.config(state='normal' if idle and ok else 'disabled')
        self.retry.config(state='normal' if idle and self.ready and self.rows else 'disabled')
        self.b_refresh.config(state=self.b_capture['state'])
        self.run.config(text=L('选择个体值','Choose IVs') if self.em else self.default_run_text)
        self.G.set_running_dot(self,not idle)
        for w in self.iv_widgets:
            w.config(state=('readonly' if isinstance(w,ttk.Combobox) else 'normal') if idle else 'disabled')
        self.cancel.config(state='normal' if self.proc in ('capture','generate','pickup') else 'disabled')
        if idle and self.phase=='generate' and self.child_base in (29,387):
            selected=self.tree.selection()
            self.set_offspring(self.child_base,self.rows[int(selected[0])][1]['pid'] if selected else None)
        self.G.run_button_state(self.run,idle and active and self.ready and self.phase in ('generate','pickup') and self.tree.selection())
        self.ck.config(state='normal' if idle else 'disabled')
        for cb in self.fields:
            cb.config(state=('readonly' if isinstance(cb,ttk.Combobox) else 'normal') if idle else 'disabled')
    def refresh(self):
        t=self.tree;t.delete(*t.get_children())
        fixed=self.em and self.phase=='pickup'
        t.configure(displaycolumns=('wait','species','gender','nature','ability') if self.em and self.phase!='party' else '#all')
        t.heading('wait',text=L('生蛋帧','Generation') if self.phase=='generate' else L('阶段','Stage') if fixed else L('领取帧','Pickup') if self.phase=='pickup' else L('帧数','Frames'))
        if self.em and self.phase!='party':t.column('species',stretch=True)
        else:t.column('species',width=155,stretch=False)
        rules=self.iv_rules(True) if self.phase!='generate' else ()
        b,g=[f.current() for f in self.fields[1:3]]
        wanted=abilities.selected(self)
        def ability_of(mon,species):
            if not species:return None
            return abilities.resolve(abilities.pair(self.rom,species),mon.get('ability_bit',mon.get('pid',0)&1))
        n=0
        limit=1 if fixed else self.limit.get()
        try:count=self.G.parse_frames(self.max_wait.get())
        except ValueError:count=0
        only=self.shiny.get()
        rows=enumerate(self.rows)
        if isinstance(self.rows,Forecast):
            rows=self.rows.visible(count,self.data[3],self.data[4],only,b,rules or ())
        want_sex=self.fields[2].get()[-1] if g else None
        if isinstance(self.rows,Forecast) and self.rows.template and (rules is None or
                (wanted and wanted!=ability_of(self.rows.template,self.rows.template['species'])) or
                (g and self.sex_of(self.rows.template)!=want_sex)):
            rows=()
        base=self.child_base if self.phase=='generate' else None
        for i,(wait,mon) in rows:
            if n>=limit or (self.ready and wait>=count):break
            shiny=is_shiny(mon['pid'],self.data[3],self.data[4])
            if (only and not shiny) or (b and b-1!=mon['nature']):continue
            species=mon.get('species') or egg_species(base,mon['pid'])
            name=(self.name({'species':species})+L('的蛋',' Egg')) if species else L('待生成的蛋','Pending egg')
            ability=ability_of(mon,species)
            if wanted and wanted!=ability:continue
            # Generation rows already have a PID. IVs are only known at pickup.
            gender=self.sex_of({'species':species,'pid':mon['pid']}) if species else '—'
            if g and gender!=want_sex:continue
            iv='—'
            if 'ivs' in mon:
                if rules is None or not matches_ivs(mon,rules):continue
                iv='/'.join(map(str,describe(mon)[2]))
            t.insert('','end',iid=str(i),values=(L('待领取','Pending') if fixed else wait,self.G.species_cell(name,shiny),gender,self.natures[mon['nature']],abilities.name(ability),iv),tags=('b' if n%2 else 'a',));n+=1
        self.visible_count=n
        if fixed:self.count.config(text=L('同一枚待领蛋','One pending egg'))
        else:self.count.config(text=({'generate':L('生蛋帧','Generation'),'pickup':L('领取帧','Pickup'),'party':L('队伍中的蛋','Party eggs')}.get(self.phase,'')+'  %d / %d'%(n,len(self.rows))) if self.rows else '')
        self.buttons()
    def launch(self,resume=False):
        if not self.guard() or not self.path or (self.active() and not resume):return
        s=self.session
        if not s.save.is_file() or digest(s.save)!=self.source_hash:
            self.message(L('存档副本已变化，请重新导入。','Save changed. Import again.'),'err');return
        if resume and self.active():
            if getattr(s,'finished',False):return
            try:checked_position(s)
            except ValueError as exc:return self.message(str(exc),'err')
            if not messagebox.askokcancel(L('恢复上次位置','Restore position'),
                    L('将回到上次搜索时的画面。未保存的游戏进度会丢失，确定恢复吗？',
                      'Restore the previous search position? Unsaved progress will be lost.'),parent=self.root):return
            def restore_open_game():
                try:return dispatch(s,dict(op='resume'),self.abort,self.progress_event)
                finally:
                    if s.alive():s.c.chain('RELEASE','PASS 1',timeout=3)
            self.ready=None;self.rows=[];self.phase='';self.refresh()
            return self.job('resume',restore_open_game)
        if getattr(s,'v',None):
            fresh=EggSession(s.rom,s.code,s.save)
            fresh.folder.mkdir(parents=True,exist_ok=False)
            fresh.save=fresh.folder/'input.sav';fresh.save.write_bytes(s.save.read_bytes())
            self.session=s=fresh
        self.ready=None;self.rows=[];self.phase='';self.refresh()
        def open_game():
            if resume:checked_position(s)
            s.start(progress=self.progress_event)
            if resume:
                try:return dispatch(s,dict(op='resume'),self.abort,self.progress_event)
                except Exception:
                    # This instance was opened solely to restore the checkpoint.
                    if s.alive():
                        s.v.kill()
                        s.v.proc.wait(4)
                    raise
            return {}
        self.job('resume' if resume else 'open',open_game)
    def capture(self):self.submit('capture')
    def submit(self,op,row=None,preview=None):
        if not self.guard() or not self.active() or getattr(self.session,'finished',False):return
        s=self.session
        rules=self.iv_rules()
        if rules is None:return
        nature,gender=[f.current() for f in self.fields[1:3]]
        args=[self.shiny.get(),nature-1 if nature else None,self.fields[2].get()[-1] if gender else None,abilities.selected(self)]
        try:count=self.G.parse_frames(self.max_wait.get())
        except ValueError as exc:self.message(str(exc),'err');return
        req=dict(op=op,count=count,filters=args,rules=rules,ready=self.ready,row=row,limit=self.limit.get(),preview=preview)
        if op!='generate':
            self.ready=None;self.rows=[];self.phase='';self.refresh()
        def task():
            if not s.save.is_file() or digest(s.save)!=self.source_hash:raise ValueError(L('存档已变化，请重新导入。','Save changed. Import again.'))
            original=slot(s,10).stat().st_mtime_ns if slot(s,10).exists() else None
            try:
                result=dispatch(s,req,self.abort,self.progress_event)
            except Exception:
                if op=='pickup' and slot(s,10).exists() and slot(s,10).stat().st_mtime_ns!=original:
                    result=dict(received=True,row=row)
                else:
                    if s.alive():
                        try:s.c.chain('RELEASE','PASS 1',timeout=3)
                        except Exception:s.v.stop_wild_bridge();s.finished=True
                    raise
            if result.get('received'):
                s.finished=True
                s.received_row=result.get('row')
                try:result['released']=s.v.stop_wild_bridge()
                except Exception:result['released']=False
            return result
        self.job(op,task)
    def execute(self):
        if not self.guard() or not self.active() or not self.ready or not self.tree.selection() or self.phase not in ('generate','pickup'):return
        key=self.tree.selection()[0]
        row=self.rows[int(key)]
        if self.phase=='generate':return self.submit('generate',row)
        if self.em:
            try:count=self.G.parse_frames(self.max_wait.get())
            except ValueError as exc:return self.message(str(exc),'err')
            return self.pick_ivs(dict(count=min(count,self.searched),data=self.data))
        token=self.ready
        desc='   '.join(str(v) for v in self.tree.item(key,'values'))
        question=L('领取选中的蛋？','Collect the selected egg?')
        if not messagebox.askyesno(L('执行目标','Run target'),question+'\n\n'+desc,parent=self.root):return
        if self.ready==token and self.tree.exists(key) and self.tree.selection()==(key,):self.submit(self.phase,row)
    def pick_ivs(self,v):
        if self.iv_picker:return self.iv_picker.win.lift()
        self.message(L('选择一组个体值，点「确认领取」。关闭窗口不会领蛋。','Choose IVs and click Collect egg. Closing keeps the egg uncollected.'))
        self.iv_picker=IVPicker(self,v)
    def stop(self):
        if self.proc:
            self.abort.set()
            self.wait_progress.end()
            self.status.config(text=L('正在停止并恢复游戏…','Stopping and restoring…'))
    def progress_event(self,msg,n,limit):self.events.put(('progress',(msg,n,limit)))
    def job(self,mode,fn):
        self.last_step=None
        self.out.begin(mode)
        self.wait_progress.begin()
        self.progress.pack(side='right',padx=5)
        self.proc=mode;self.abort=threading.Event();self.buttons()
        self.progress['value']=0;self.status.config(text=L('处理中，请勿操作模拟器','Working. Do not touch VBA.'))
        self.message({'open':L('正在打开游戏…','Opening game…'),'resume':L('正在核对存档与位置记录…','Checking saved position…'),
            'capture':L('正在检查亲代、站位和待领蛋…','Checking parents, position and pending egg…'),
            'pickup':L('正在领取选中的蛋…','Collecting egg…'),'generate':L('正在预测这枚蛋的个体值…','Predicting IVs for this egg…')}[mode])
        def work():
            try:self.events.put(('done',fn()))
            except Exception as exc:self.events.put(('error',str(exc)))
        threading.Thread(target=work,daemon=True).start();self.root.after(60,self.pump)
    def pump(self):
        while not self.events.empty():
            kind,v=self.events.get()
            if kind=='progress':
                msg,n,m=v
                if self.last_step!=msg:
                    self.last_step=msg;self.G.append_log(self.out,msg+'\n')
                if self.abort.is_set():continue
                if msg==L('正在前往目标帧','Advancing to target frame'):
                    self.progress.pack_forget()
                    self.wait_progress.show('wait',n,m)
                    continue
                self.wait_progress.hide()
                if not self.progress.winfo_manager():self.progress.pack(side='right',padx=5)
                self.status.config(text='%s   %d / %d'%(msg,n,m))
                self.progress['value']=100*n/max(1,m);continue
            self.wait_progress.end()
            self.progress.pack_forget()
            mode=self.proc;self.proc=None;self.progress['value']=0
            self.status.config(text=L('就绪','Ready'))
            self.out.end('stop' if self.abort.is_set() or (kind=='done' and v.get('stopped')) else 0)
            if mode=='generate':
                self.buttons()
                if kind=='error':self.message(v,'err')
                elif v.get('preview') and not self.abort.is_set():self.pick_ivs(v)
                else:self.message(v.get('message',L('未领取，已保留生蛋列表。','Nothing collected. Kept generation results.')))
                return
            if kind=='error':
                self.rows=[];self.phase='';self.ready=None
                if self.abort.is_set():
                    self.message(L('已停止，请重新点「一键刷蛋」。','Stopped. Click Find eggs again.'))
                else:
                    self.out.append(v+'\n','err')
                    self.note.config(text=self.out.failed('breed' if mode=='capture' else mode, v))
            elif mode=='open':
                tip=L('读档后站在爷爷正下方，面朝他，别按 A，点「一键刷蛋」。',
                      'Load your game, face the man from below without pressing A, then click Find eggs.')
                self.message(tip,'ok')
            else:
                if v.get('data'):self.show(v['data'])
                if v.get('received'):
                    self.phase='party';self.rows=[v['row']] if v.get('row') else []
                    egg=v['row'][1] if v.get('row') else None
                    if egg:self.set_offspring(egg['species'],0)
                    if v['released']:self.message(L('已领蛋。回到地图后，点「一键保存并导出」。','Verified and saved a snapshot. Save in game before exporting.'),'ok')
                    else:self.message(L('已自动保存。请在模拟器点「游戏 → 停止自动操作」，再回游戏保存。','Saved. Stop Lua manually, then save in-game.'),'err')
                elif v.get('stopped'):
                    self.message(L('已停止，未领取。请重新点「一键刷蛋」。','Stopped without collecting. Click Find eggs again.'))
                elif v.get('ready'):
                    self.measured=v.get('measured',False)
                    if self.measured:
                        self.message(L('只能检索本次已验证的结果。如需更多目标，点「刷新目标」。','Filtering tested pickups only. Refresh targets for more results.'))
                    self.ready=v['ready'];self.searched=v['count'];self.phase=v['phase'];self.rows=Forecast.load(v['rows'])
                    self.max_wait.set(str(self.searched))
                    if self.phase=='generate':
                        self.message(L('选中一行，点「选择个体值」。','Double-click a generation frame or select one and click Choose IVs.'))
                    elif self.em:
                        self.message(L('这枚蛋的闪光、性别和性格已确定，还可以选个体值。','This pending egg has fixed shininess, gender and nature. Choose IVs.'))
                    else:
                        self.message(L('选中一行，点「刷选中目标」领蛋。','Select a row and run it, or double-click to collect.'))
                    if v.get('message'):self.message(v['message'])
                else:self.message(v.get('message',L('请重新读取当前位置。','Read position again.')))
            self.update_abilities()
            self.refresh()
            if kind=='done' and v.get('received'):
                row=v.get('row')
                description=''
                if row:
                    mon=row[1]
                    species=self.name(mon)
                    if is_shiny(mon['pid'],self.data[3],self.data[4]):
                        species='★ '+species
                    description=species+'   '+self.natures[mon['nature']]
                    if 'ivs' in mon:
                        description+=L('   个体值 ', '   IVs ')+'/'.join(map(str,describe(mon)[2]))
                instruction=L('回到地图后，点「一键保存并导出」。',
                              'Save in game, wait for saving to finish, then click Quick export.')
                if not v.get('released'):
                    instruction=L('请在模拟器点「游戏 → 停止自动操作」。','Click Stop in the Lua window first. ')+instruction
                self.note.config(text=instruction)
                messagebox.showinfo(L('已领取宝可梦蛋','Egg received'),(description+'\n\n' if description else '')+instruction,parent=self.root)
            if self.ready and not self.tree.get_children():
                self.message(L('没有符合条件的目标。请放宽筛选或扩大范围后再点「一键刷蛋」。待领蛋会保留。','No matches. Relax filters or increase the range and click Find eggs. Pending eggs are kept.'))
            elif self.ready and self.em and self.phase=='pickup':
                self.pick_ivs(v)
            return
        self.root.after(60,self.pump)


class IVPicker:
    """An Emerald PID is fixed. Only the pickup frame and IVs vary here."""
    def __init__(self,page,v):
        self.page=page
        self.token=page.ready
        self.preview=v.get('preview')
        self.rows=Forecast.load(v['rows']) if self.preview else page.rows
        self.count=v['count']
        self.after_id=None
        self.start=0
        self.history=[]
        self.stats={}
        self.limit=max(1,min(500,page.limit.get()))
        G=page.G
        w=self.win=tk.Toplevel(page.root,bg=G.PANEL,padx=18,pady=14)
        w.withdraw()
        w.title(L('选择个体值','Choose IVs'))
        w.transient(page.root)
        w.protocol('WM_DELETE_WINDOW',self.close)
        w.bind('<Escape>',lambda e:self.close())
        mon=self.rows[0][1]
        tag=L('闪光','Shiny') if is_shiny(mon['pid'],*v['data'][3:5]) else L('普通','Regular')
        title='   ·   '.join([tag,page.name(mon)+' '+page.sex_of(mon),page.natures[mon['nature']],
                              abilities.name(abilities.resolve(abilities.pair(page.rom,mon['species']),mon['pid']&1))])
        tk.Label(w,text=title,font=(G.FONT,13,'bold'),bg=G.PANEL,fg=G.NAVY_DK).pack(anchor='w')
        source=(L('生蛋帧 %d','Generation frame %d')%v['frame'] if self.preview else L('已有待领蛋','Pending egg'))
        tip=L('每行都是同一枚蛋。选好个体值后，点「确认领取」。',
              'Each row is a different pickup time for this egg. Select a row to collect it.')
        if v.get('measured') or (not self.preview and page.measured):
            tip=L('本次只显示已验证的个体值。','Timing varied. Only tested IV results are listed.')
        tk.Label(w,text=source+'   ·   '+tip,font=(G.FONT,10),bg=G.PANEL,fg=G.MUTED,wraplength=650,justify='left').pack(anchor='w',pady=(5,12))
        f=tk.Frame(w,bg=G.PANEL)
        f.pack(fill='x')
        if hasattr(G,'filter_widgets'):
            self.stats=G.filter_widgets.IVRanges(f,G.STATS,wide=True)
            for pair in self.stats.values():
                for var in pair:var.trace_add('write',self.changed)
        else:
            for i,(key,label) in enumerate(G.STATS):
                col,row=i%3,i//3
                f.columnconfigure(col,weight=1)
                cell=tk.Frame(f,bg=G.PANEL)
                cell.grid(row=row,column=col,sticky='w',pady=4,padx=(0,10))
                tk.Label(cell,text=label,width=5,anchor='w',font=(G.FONT,10),bg=G.PANEL,fg=G.NAVY_DK).pack(side='left')
                mode=tk.StringVar(w,value=L('不指定','Any'))
                val=tk.StringVar(w,value='31')
                self.stats[key]=(mode,val)
                ttk.Combobox(cell,textvariable=mode,state='readonly',width=6,
                             values=[L('不指定','Any'),L('等于','='),L('至少','≥'),L('至多','≤')]).pack(side='left')
                ttk.Spinbox(cell,from_=0,to=31,textvariable=val,width=4,font=('Consolas',11)).pack(side='left',padx=4)
                for var in (mode,val):var.trace_add('write',self.changed)
        bar=tk.Frame(w,bg=G.PANEL)
        bar.pack(fill='x',pady=(6,4))
        self.summary=tk.Label(bar,bg=G.PANEL,fg=G.MUTED,font=(G.FONT,10))
        self.summary.pack(side='left')
        ttk.Button(bar,text=L('重置筛选','Clear filters'),command=self.clear).pack(side='right')
        holder=tk.Frame(w,bg=G.PANEL)
        holder.pack(fill='both',expand=True,pady=6)
        cols=[('wait',L('领取帧','Pickup frame'))]+list(G.STATS)
        t=self.table=ttk.Treeview(holder,columns=[k for k,_ in cols],show='headings',selectmode='browse',height=9)
        for key,label in cols:
            t.column(key,width=130 if key=='wait' else 84,anchor='center')
            t.heading(key,text=label,anchor='center')
        sb=ttk.Scrollbar(holder,orient='vertical',command=t.yview)
        sb.pack(side='right',fill='y')
        t.configure(yscrollcommand=sb.set)
        t.pack(side='left',fill='both',expand=True)
        t.tag_configure('even',background=G.PANEL_HD)
        t.bind('<<TreeviewSelect>>',self.selected)
        footer=tk.Frame(w,bg=G.PANEL)
        footer.pack(fill='x',pady=(8,0))
        self.prev=ttk.Button(footer,text=L('上一页','Previous'),command=self.back_page)
        self.next=ttk.Button(footer,text=L('下一页','Next'),command=self.next_page)
        for b in (self.prev,self.next):b.pack(side='left',padx=(0,6))
        self.confirm=G.flat_button(footer,L('确认领取','Collect egg'),self.collect,'primary')
        self.confirm.pack(side='right')
        G.flat_button(footer,L('返回重选','Back') if self.preview else L('暂不领取','Cancel'),self.close).pack(side='right',padx=10)
        self.refresh()
        w.update_idletasks()
        x=page.root.winfo_rootx()+(page.root.winfo_width()-w.winfo_reqwidth())//2
        y=page.root.winfo_rooty()+(page.root.winfo_height()-w.winfo_reqheight())//2
        w.geometry('+%d+%d'%(max(0,x),max(0,y)))
        w.deiconify()
        w.grab_set()
        t.focus_set()

    def stop_scan(self):
        if self.after_id is not None:self.win.after_cancel(self.after_id)
        self.after_id=None
        self.table.delete(*self.table.get_children())
        self.page.G.run_button_state(self.confirm,False)
        self.prev.configure(state='disabled')
        self.next.configure(state='disabled')

    def changed(self,*args):
        self.start=0
        self.history.clear()
        self.stop_scan()
        self.summary.config(text=L('正在筛选…','Filtering…'))
        self.after_id=self.win.after(150,self.refresh)

    def clear(self):
        if hasattr(self.stats,'reset'):return self.stats.reset()
        for mode,val in self.stats.values():
            mode.set(L('不指定','Any'))
            val.set('31')

    def refresh(self):
        self.stop_scan()
        try:
            rules=self.stats.rules() if hasattr(self.stats,'rules') else self.page.iv_rules(True,self.stats)
        except ValueError as exc:
            self.summary.config(text=str(exc))
            return
        if rules is None:
            self.summary.config(text=L('个体值请输入 0 到 31 的整数。','Enter IVs from 0 to 31.'))
            return
        self.summary.config(text=L('正在筛选…','Filtering…'))
        self.prev.configure(state='normal' if self.history else 'disabled')
        self.scan(self.start,rules,0)

    def scan(self,start,rules,n):
        # Chunk rare IV combinations so the dialog remains responsive at 5M.
        self.after_id=None
        stop=min(start+8192,len(self.rows),self.count)
        for i,(frame,mon) in self.rows.visible(self.count,0,0,False,0,rules,start,stop):
            if n==self.limit:
                self.next_start=i
                self.next.configure(state='normal')
                break
            self.table.insert('','end',iid=str(i),values=(frame,*describe(mon)[2]),tags=('even' if n%2 else 'odd',))
            n+=1
        else:
            if stop<min(len(self.rows),self.count) and self.rows[stop][0]<self.count:
                self.after_id=self.win.after(1,lambda:self.scan(stop,rules,n))
                return
        self.summary.config(text=L('第 %d 页，共显示 %d 组','Page %d  ·  %d shown')%(len(self.history)+1,n)
                            if n else L('没有符合条件的结果。请放宽个体值要求。','No match. Relax the filters or go back.'))

    def next_page(self):
        self.history.append(self.start)
        self.start=self.next_start
        self.refresh()

    def back_page(self):
        self.start=self.history.pop()
        self.refresh()

    def selected(self,*args):
        self.page.G.run_button_state(self.confirm,bool(self.table.selection()))

    def close(self):
        self.stop_scan()
        self.win.destroy()
        self.page.iv_picker=None
        self.page.tree.focus_set()
        self.page.note.config(text=L('还没领蛋。双击一行，重新选择个体值。','Not collected. Double-click a generation to choose IVs again.') if self.preview else L('尚未领取。双击待领蛋可查看个体值。','Not collected. Double-click the pending egg to choose IVs.'))

    def collect(self):
        selected=self.table.selection()
        if not selected:return
        row=self.rows[int(selected[0])]
        p=self.page
        self.close()
        if not p.active() or p.ready!=self.token:
            return p.message(L('位置已变化，请重新点「一键刷蛋」。','Position changed. Click Find eggs again.'),'err')
        p.submit('pickup',row,self.preview)
