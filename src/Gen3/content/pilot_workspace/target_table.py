"""Black/gold result view for the three-generation desktop program.

The hunt owns the original Treeview and its stable row ids. Only paint the
visible rows, forwarding tree input to the original selection and safety
handlers. Sorting changes view order, never the runner's prediction sequence.
"""
import tkinter as tk
from tkinter import ttk
from time import monotonic

LABELS = '帧数 Seed PID 性格 性别 异色 HP 攻击 防御 特攻 特防 速度 PSV 特性 种类 等级'.split()
INK, GOLD, DARK = '#25272d', '#ffcd42', '#30333a'
WHITE, EDGE = '#ffffff', '#e7e8ec'
BOLD, BODY = ('Microsoft YaHei UI',-13,'bold'), ('Microsoft YaHei UI',-13)
NUMBER, MONO = ('Consolas',-14,'bold'), ('Consolas',-14)
SEX = ('Segoe UI Symbol',-16,'bold')


def hex8(x):
    if x is None or x == '': return '—'
    if isinstance(x,int): return f'{x:08X}'
    return str(x).upper().removeprefix('0X').zfill(8)


def psv(pid):
    try:
        v=pid if isinstance(pid,int) else int(str(pid),16)
        if 0<=v<1<<32:return f'{((v>>16)^(v&65535))>>3:04d}'
    except (TypeError,ValueError):
        pass
    return '—'


def stat_groups(row, fallback=''):
    # A complete horizontal line is one possible outcome. Keep correlated
    # alternatives together, even when different groups share some values.
    opts = row.get('iv_options') or (row.get('ivs'),)
    groups = tuple(dict.fromkeys(tuple(map(str,v)) for v in opts
                                if isinstance(v,(tuple,list)) and len(v)==6))
    if groups:return groups
    fields=tuple(str(fallback).split('/'))
    return (fields if len(fields)==6 and all(v.isdecimal() for v in fields) else ('—',)*6,)


def widths(room):
    base=[76,90,82,56,46,54]+[40]*6+[58,80,86,48]
    scroll=sum(base)>room
    if scroll:
        base=([70,92,88,51,42,53]+[36]*6+[57,72,72,40] if room<724 else
              [76,101,97,56,46,58]+[44]*6+[57,72,72,41])
    count=12 if scroll else len(base)
    extra=max(0,room-sum(base[:count]))
    iv=extra//count
    for k in range(6,12):
        base[k]+=iv
    extra-=iv*6
    divide=count-6
    for k in range(count):
        if 6<=k<12: continue
        add=extra//divide
        base[k]+=add
        extra-=add
        divide-=1
    if scroll:
        tail=base[1]+base[2]-sum(base[12:])
        for k in range(3,6):
            if tail>=0:break
            tail+=base[k]
        if tail>0:
            base[13]+=tail*2//5
            base[14]+=tail*2//5
            base[15]+=tail-2*(tail*2//5)
    return base


class PredictionView:
    def __init__(self,owner,egg):
        self.owner=owner
        self.egg=egg
        tree=self.tree=owner.tree
        wrap=tree.master
        self.offset=self.maximum=0
        self.drag=self.pending=self.over=None
        self.sort_by=-1
        self.reverse=False
        self.hot=-1
        self.cols=list(tree['columns'])
        self.popup=self.delay=None
        self.last_press=None
        self.sizes=widths(740)
        for c in wrap.pack_slaves(): c.pack_forget()
        wrap.configure(bg=WHITE,highlightthickness=1,highlightbackground='#dedfe2')
        self.group_count=1
        self.style='Prediction'+str(id(tree))+'.Treeview'
        self.theme=ttk.Style(tree)
        self.theme.configure(self.style,rowheight=34,borderwidth=0,
                                  bordercolor=WHITE,relief='flat',padding=0)
        # Leave an actual single, full-width hit area under the drawing layer.
        tree.configure(style=self.style,displaycolumns=('wait',),show='',
                       xscrollcommand='',yscrollcommand=self.scrolled)
        tree.column('wait',width=1,minwidth=1,stretch=True)
        self.head=tk.Canvas(wrap,bg=DARK,highlightthickness=0,bd=0,height=35,width=1,cursor='hand2')
        self.head.pack(side='top',fill='x')
        self.rail=tk.Canvas(wrap,bg='#f4f5f6',highlightthickness=0,bd=0,height=17,width=1,cursor='hand2')
        self.vert=ttk.Scrollbar(wrap,orient='vertical',command=tree.yview)
        self.vert.pack(side='right',fill='y')
        tree.pack(fill='both',expand=True)
        body=self.body=tk.Canvas(tree,bg=WHITE,highlightthickness=0,bd=0)
        body.place(x=0,y=0,relwidth=1,relheight=1)
        body.bind('<Configure>',self.fit)
        body.bind('<Map>',self.redraw)
        self.head.bind('<Button-1>',self.sort)
        self.head.bind('<Motion>',self.header_hover)
        self.head.bind('<Leave>',lambda e:self.header_hover(None))
        self.rail.bind('<Button-1>',self.begin_drag)
        self.rail.bind('<B1-Motion>',self.move_drag)
        self.rail.bind('<ButtonRelease-1>',self.end_drag)
        tree.bind('<<TreeviewSelect>>',self.redraw,add='+')
        tree.bind('<Left>',lambda e:self.shift(-72))
        tree.bind('<Right>',lambda e:self.shift(72))
        for widget in (body,tree):
            widget.bind('<Shift-MouseWheel>',lambda e:self.shift(-e.delta))
        body.bind('<MouseWheel>',self.wheel)
        body.bind('<Motion>',self.hover)
        body.bind('<Leave>',self.leave)
        body.bind('<ButtonPress-1>',lambda e:self.send(e,'<ButtonPress-1>'))
        body.bind('<Double-Button-1>',self.activate_row)
        body.bind('<ButtonRelease-1>',lambda e:self.send(e,'<ButtonRelease-1>'))
        body.bind('<Unmap>',self.leave)
        self.rail.bind('<Configure>',self.draw_slider)
        # Clear sort state only for a new search / new filter, including the
        # case when the number of matching items happens to stay the same.
        for method in ('delete','set_children','insert'):
            setattr(tree,method,self.notify_change(getattr(tree,method)))

    def notify_change(self,method):
        def change(*args,**kwargs):
            self.last_press=None
            result=method(*args,**kwargs)
            if not self.egg:
                if method.__name__=='insert':
                    row=self.owner.rows[int(result)]
                    count=len(row.get('iv_options') or ()) or 1
                    if count>self.group_count:self.set_lines(count)
                elif method.__name__=='delete' and self.group_count!=1:
                    self.set_lines(1)
            if self.sort_by!=-1:
                self.sort_by=-1
                self.redraw()
            return result
        return change

    def set_lines(self,count):
        self.group_count=count
        self.theme.configure(self.style,rowheight=max(34,18*count+8))
        self.redraw()

    def send(self,e,action):
        self.hide_tip()
        if action=='<ButtonPress-1>':
            self.tree.focus_set()
            item=self.tree.identify_row(e.y)
            previous,self.last_press=self.last_press,None
            if not item:return 'break'
            now=monotonic()
            if previous and previous[0]==item and now-previous[1]<0.45 and abs(previous[2]-e.x)<=5 and abs(previous[3]-e.y)<=5:
                return self.activate_row(e)
            self.last_press=(item,now,e.x,e.y)
        self.tree.event_generate(action,x=9,y=e.y,state=e.state,time=e.time)
        self.redraw()
        return 'break'

    def activate_row(self,e):
        self.last_press=None
        self.hide_tip()
        item=self.tree.identify_row(e.y)
        # The first press must have selected this exact item. Changing the
        # filter or scrolling between clicks must never run a different row.
        if not item or self.tree.selection()!=(item,) or 'unavailable' in self.tree.item(item,'tags'):
            return 'break'
        if self.egg:
            self.owner.double_click(e)
        elif hasattr(self.owner,'double_click_row'):
            self.owner.double_click_row(e)
        else:
            self.owner.run_selected()
        return 'break'

    def wheel(self,e):
        self.tree.yview_scroll(-max(1,abs(e.delta)//120)*3 if e.delta>0 else max(1,abs(e.delta)//120)*3,'units')
        return 'break'

    def scrolled(self,first,last):
        self.vert.set(first,last)
        self.hide_tip()
        self.redraw()

    def fit(self,e):
        at_end=self.maximum>0 and self.offset==self.maximum
        self.sizes=widths(e.width)
        self.maximum=max(0,sum(self.sizes)-e.width)
        self.offset=self.maximum if at_end else min(self.offset,self.maximum)
        if self.maximum and not self.rail.winfo_manager():
            self.rail.pack(side='bottom',fill='x',before=self.tree)
        elif not self.maximum:
            self.rail.pack_forget()
        self.redraw()

    def redraw(self,event=None):
        if self.pending is None and self.body.winfo_ismapped():
            self.pending=self.body.after_idle(self.paint)

    def shift(self,dx):
        self.offset=min(self.maximum,max(0,self.offset+dx))
        self.hide_tip()
        self.redraw()
        return 'break'

    def slider(self):
        width=max(1,self.rail.winfo_width()-self.sizes[0])
        size=max(16,round(width*width/(width+self.maximum)))
        start=self.sizes[0]+round((width-size)*self.offset/max(1,self.maximum))
        return start,size,width-size

    def draw_slider(self,event=None):
        c=self.rail
        c.delete('all')
        if not self.maximum:return
        x,size,_=self.slider()
        c.create_rectangle(0,0,self.sizes[0],18,fill=WHITE,width=0)
        c.create_line(x+7,8,x+size-7,8,width=9,capstyle='round',
                      fill='#abb0b9' if self.drag is None else '#d49a14')

    def begin_drag(self,e):
        x,size,_=self.slider()
        if x<=e.x<=x+size:self.drag=e.x-x;self.draw_slider()
        else:self.shift(self.maximum if e.x>x else -self.maximum)

    def move_drag(self,e):
        if self.drag is not None:
            _,_,travel=self.slider()
            self.shift(round((e.x-self.drag-self.sizes[0])*self.maximum/max(1,travel))-self.offset)

    def end_drag(self,e):
        self.drag=None
        self.draw_slider()

    def column(self,x):
        if not 0<=x<self.body.winfo_width():return -1
        if x<self.sizes[0]:return 0
        x+=self.offset
        for k,v in enumerate(self.sizes):
            x-=v
            if x<0:return k
        return -1

    def header_hover(self,e):
        hot=self.column(e.x) if e else -1
        if self.hot!=hot:self.hot=hot;self.paint_heading()

    def values(self,item):
        t=self.tree
        shown=dict(zip(self.cols,t.item(item,'values')))
        row=self.owner.rows[int(item)]
        if self.egg:
            wait,mon=row
            data={'wait':wait,'pid':mon.get('pid')}
            stats=stat_groups({},shown.get('ivs',''))[0]
        else:
            data=row
            stats=stat_groups(row,shown.get('ivs',''))[0]
        name=str(shown.get('species',''))
        shiny=name.startswith('★') if self.egg else bool(data.get('shiny'))
        seed=data.get('press',data.get('press_seed'))
        text=str(shown.get('wait',''))
        wait=(f"{data['wait']:,}" if text.replace(',','').isdecimal() else text)
        return [wait,hex8(seed),hex8(data.get('pid')),str(shown.get('nature') or '—'),
                str(shown.get('gender') or '—'),'闪光' if shiny else '普通',*stats,psv(data.get('pid')),
                str(shown.get('ability') or '—'),name.removeprefix('★ '),
                str(shown.get('lv') or '—')]

    def sort(self,e):
        col=self.column(e.x)
        if col<0 or getattr(self.owner,'proc',None):return
        tree=self.tree
        ids=tree.get_children()
        if not ids:return
        def by(item):
            row=self.owner.rows[int(item)]
            if col==0:return int(row[0] if self.egg else row['wait'])
            if not self.egg:
                if col==1:return hex8(row.get('press',row.get('press_seed')))
                if col==2:return hex8(row['pid'])
                if col==3:return str(row['nature'])
                if col==4:return str(row.get('gender',''))
                if col==5:return 0 if row['shiny'] else 1
                if 6<=col<=11:
                    choices=row.get('iv_options') or (row['ivs'],)
                    return tuple(sorted(set(int(v[col-6]) for v in choices)))
                if col==15:return int(row.get('level') or 0)
            value=self.values(item)[col]
            if 6<=col<=12:return int(value) if value.isdecimal() else -1
            return value
        reverse=self.sort_by==col and not self.reverse
        selected=tree.selection()
        ordered=sorted(ids,key=by,reverse=reverse)
        tree.set_children('',*ordered)
        self.sort_by,self.reverse=col,reverse
        if selected:
            tree.selection_set(*selected)
            tree.focus(selected[0])
            tree.see(selected[0])
        else:tree.yview_moveto(0)
        self.hide_tip()
        self.redraw()

    def hide_tip(self):
        if self.delay is not None:self.body.after_cancel(self.delay);self.delay=None
        if self.popup is not None:self.popup.destroy();self.popup=None

    def leave(self,event):
        self.hide_tip()
        self.over=None
        self.redraw()

    def hover(self,e):
        item=self.tree.identify_row(e.y)
        if item==self.over:return
        self.over=item
        self.hide_tip()
        self.redraw()
        if item:self.delay=self.body.after(680,lambda:self.tip(item,e.x_root,e.y_root))

    def tip(self,item,x,y):
        self.delay=None
        if self.over!=item or not self.body.winfo_ismapped() or not self.tree.exists(item):return
        cells=self.values(item)
        hidden=dict(zip(self.cols,self.tree.item(item,'values')))
        iv=str(hidden.get('ivs') or '—')
        if self.egg and iv=='—':iv='领蛋时确定个体值'
        msg='    '.join([cells[14],cells[3],cells[13],cells[5]])+'\nPID  '+cells[2]+'    PSV  '+cells[12]
        if cells[1]!='—':msg+='    Seed  '+cells[1]
        msg+='\n'+iv
        if 'unavailable' in self.tree.item(item,'tags'):
            msg+='\n'+str(hidden.get('status') or '该目标暂时无法执行')
        pop=self.popup=tk.Toplevel(self.tree)
        pop.overrideredirect(True)
        pop.transient(self.tree.winfo_toplevel())
        pop.configure(background='#d9dce0')
        tk.Label(pop,text=msg,justify='left',font=BODY,wraplength=465,fg=INK,
                 bg='#fffdf5',padx=10,pady=8).pack(padx=1,pady=1)
        pop.update_idletasks()
        left=min(x+12,pop.winfo_screenwidth()-pop.winfo_reqwidth()-10)
        top=y+18
        if top+pop.winfo_reqheight()>pop.winfo_screenheight()-45:top=y-pop.winfo_reqheight()-12
        pop.geometry(f'+{max(0,left)}+{max(0,top)}')

    def columns(self):
        left=self.sizes[0]-self.offset
        w=self.body.winfo_width()
        for i,span in enumerate(self.sizes[1:],1):
            if left<w and left+span>self.sizes[0]:yield i,left,span
            left+=span
        yield 0,0,self.sizes[0]  # painted last, so scrolled cells are clipped

    def paint_heading(self):
        c=self.head
        c.delete('all')
        for i,x,size in self.columns():
            shade=(GOLD if not i else '#505664' if self.hot==i else
                   '#40444d' if 6<=i<=11 else DARK)
            c.create_rectangle(x,0,x+size,36,fill=shade,width=0)
            cx=x+size//2
            if i==self.sort_by:
                d=1 if self.reverse else -1
                right=x+size-7
                c.create_polygon(right-3,17-d*2,right+3,17-d*2,right,17+d*2,fill=GOLD if i else INK)
                if size<50:cx-=3
            c.create_text(cx,17,text=LABELS[i],font=BOLD,fill=WHITE if i else INK)
            if i in (0,1,2,5,11):c.create_line(x+size-1,0,x+size-1,35,fill='#535761' if i else GOLD)

    def paint(self):
        self.pending=None
        c=self.body
        if not c.winfo_ismapped():return
        c.delete('all')
        self.paint_heading()
        self.draw_slider()
        tree=self.tree
        key=tree.identify_row(6)
        chosen=tree.selection()
        ordinal=0
        while key and ordinal<=c.winfo_height()//30+1:
            bbox=tree.bbox(key)
            if not bbox:break
            _,y,_,height=bbox
            if y>=c.winfo_height():break
            if height<1:break
            selected=key in chosen
            disabled='unavailable' in tree.item(key,'tags')
            bg=('#fff1bf' if selected else '#fff8e3' if key==self.over else
                '#f7f8fa' if ordinal%2 else WHITE)
            c.create_rectangle(0,y,c.winfo_width(),y+height,fill=bg,width=0)
            vals=self.values(key)
            groups=(vals[6:12],) if self.egg else stat_groups(self.owner.rows[int(key)])
            for i,x,size in self.columns():
                val=vals[i]
                cx=x+size//2
                align='center'
                color,face=INK,BODY
                if i==0:
                    c.create_rectangle(0,y,size,y+height,width=0,fill='#ffde78' if selected else bg)
                    if val.replace(',','').isdecimal():
                        face=NUMBER if len(val)<=7 else MONO
                        align='e'
                        cx=size-(max(5,(size-55)//2) if len(val)<=7 else 2)
                elif i in (1,2):
                    face,color=MONO,'#434856'
                elif i==4:
                    face=SEX
                    color='#336dad' if val=='♂' else '#ab4868' if val=='♀' else INK
                elif i==5:
                    color='#905b00' if val!='普通' else '#646c77'
                elif 6<=i<=11:
                    for idx,group in enumerate(groups):
                        v=group[i-6]
                        yy=y+(height-18*(len(groups)-1))//2+18*idx
                        shade='#13784e' if v=='31' else INK
                        c.create_text(cx,yy,text=v,font=NUMBER if v=='31' else MONO,
                                      fill='#898d96' if disabled else shade)
                    if i==11:c.create_line(x+size-1,y,x+size-1,y+height,fill=EDGE)
                    continue
                elif i in (12,15):face=MONO
                elif i in (13,14) and len(val)*13>size-2:
                    val=val[:max(1,(size-2)//13-1)]+'…'
                if disabled:color='#898d96'
                c.create_text(cx,y+height//2,text=val,font=face,fill=color,anchor=align)
                if i in (0,1,2,5,11):
                    c.create_line(x+size-1,y,x+size-1,y+height,fill=EDGE)
            if self.group_count>1:
                c.create_line(0,y+height-1,c.winfo_width(),y+height-1,fill=EDGE)
            key=tree.next(key)
            ordinal+=1
