"""Shared desktop filters. Preserve the search engine's stat keys and nature IDs."""
import tkinter as tk
from tkinter import ttk

from . import BG, GOLD, INK, MUTED, PAPER, font, text


class IVRanges(dict):
    """Pairs of inclusive bounds. Both the list and the worker use the same rules."""
    def __init__(self, parent, stats, wide=False):
        super().__init__()
        self.labels = dict(stats)
        self.shortcuts = {}
        for group in range(2 if wide else 1):
            start = group * 5
            for i, title in enumerate(('个体值', '最小值', '最大值', '满值')):
                parent.columnconfigure(start+i, weight=int(i in (1, 2)),
                                       uniform='limits' if i in (1, 2) else '')
                text(parent, title, 13, MUTED if i else INK, bold=not i, anchor='center' if i else 'w').grid(
                    row=0, column=start+i, sticky='ew', padx=4, pady=(0, 3))
            if wide and not group:
                parent.columnconfigure(4, minsize=28)
        for i, (key, name) in enumerate(stats):
            row, col = (i % 3 + 1, i // 3 * 5) if wide else (i+1, 0)
            text(parent, name, 14, anchor='w').grid(row=row, column=col, sticky='ew', padx=(4, 10))
            pair = self[key] = (tk.StringVar(parent, '0'), tk.StringVar(parent, '31'))
            for j, var in enumerate(pair):
                box = ttk.Spinbox(parent, from_=0, to=31, textvariable=var, width=4,
                                  justify='center', font=('Consolas', -15), style='IV.TSpinbox')
                box.grid(row=row, column=col+1+j, padx=4, pady=1, sticky='ew', ipady=1)
                box.bind('<FocusIn>', lambda e: e.widget.selection_range(0, 'end'))
            btn = self.shortcuts[key] = tk.Button(
                parent, text='31', font=font(13, True), fg=INK, bg=BG, activebackground=GOLD,
                bd=0, width=4, pady=0, highlightthickness=0, cursor='hand2', command=lambda k=key: self.full(k))
            btn.grid(row=row, column=col+3, padx=(6, 2), pady=1, sticky='nsew')
            for var in pair:
                var.trace_add('write', lambda *args, k=key: self.highlight(k))
        if not wide:
            tk.Button(parent, text='重置个体值', font=font(13), fg=MUTED, bg=PAPER,
                      activebackground=BG, bd=0, cursor='hand2', command=self.reset
                      ).grid(row=7, column=0, columnspan=4, sticky='e', pady=(4, 0))

    def highlight(self, key):
        low, high = self[key]
        self.shortcuts[key].config(bg=GOLD if low.get() == high.get() == '31' else BG)

    def full(self, key):
        low, high = self[key]
        low.set('0' if low.get() == high.get() == '31' else '31')
        high.set('31')

    def reset(self):
        for low, high in self.values():
            if low.get() != '0':
                low.set('0')
            if high.get() != '31':
                high.set('31')

    def rules(self):
        # Egg and hunt workers use 0 = exact, 1 = lower bound, 2 = upper bound.
        result = []
        for key, (low, high) in self.items():
            try:
                a, b = int(low.get()), int(high.get())
                if not (0 <= a <= 31 and 0 <= b <= 31):
                    raise ValueError
            except ValueError:
                raise ValueError(f'{self.labels[key]}的个体值请填 0 到 31 的整数。') from None
            if a > b:
                raise ValueError(f'{self.labels[key]}的最小值不能大于最大值。')
            if a == b:
                result.append((key, 0, a))
            else:
                if a > 0:
                    result.append((key, 1, a))
                if b < 31:
                    result.append((key, 2, b))
        return tuple(result)


# The game encodes Speed third. Display it last, as in the IV editor.
AXES = ('攻击', '防御', '速度', '特攻', '特防')
ORDER = (0, 1, 3, 4, 2)


class NatureField(ttk.Button):
    """Picker with the same 1-based current() and selection event used by the egg page."""
    def __init__(self, parent, variable, names, english):
        self.names = names
        self.var = variable
        self.values = ['任意'] + [z+' '+e for z, e in zip(names, english)]
        self.window = None
        super().__init__(parent, width=13, command=self.open, style='Nature.TButton')
        self.var.trace_add('write', self.update_label)
        self.update_label()
        self.bind('<Return>', lambda e: self.invoke())

    def current(self):
        return self.values.index(self.var.get())

    def update_label(self, *args):
        index = self.current()-1
        self.config(text='任意' if index < 0 else self.names[index])

    def choose(self, index):
        self.var.set(self.values[index+1])
        self.window.destroy()
        self.event_generate('<<ComboboxSelected>>')

    def open(self):
        if self.window is not None and self.window.winfo_exists():
            self.window.lift()
            return
        root = self.winfo_toplevel()
        w = self.window = tk.Toplevel(root, bg=PAPER, padx=14, pady=14)
        w.withdraw()
        w.title('选择性格')
        w.resizable(False, False)
        w.transient(root)
        w.bind('<Escape>', lambda e: w.destroy())
        # Each cell shares one border with its neighbours, including the headers.
        grid = tk.Frame(w, bg='#ced2d8', padx=1, pady=1)
        grid.pack(fill='x')
        for i in range(6):
            grid.columnconfigure(i, uniform='col', minsize=82)
            grid.rowconfigure(i, uniform='row', minsize=38)

        def place(widget, row, col):
            widget.grid(row=row, column=col, sticky='nsew',
                        padx=(int(col > 0), 0), pady=(int(row > 0), 0))

        def header(title, row, col):
            place(text(grid, title, 14, bg=BG), row, col)

        header('加 / 减', 0, 0)
        for i, stat in enumerate(ORDER, 1):
            header('− ' + AXES[stat], 0, i)
            header('+ ' + AXES[stat], i, 0)

        selected = self.current()-1
        cells = self.cells = {}
        for r, up in enumerate(ORDER, 1):
            for c, down in enumerate(ORDER, 1):
                n = up*5 + down
                cell = cells[n] = tk.Button(
                    grid, text=self.names[n], font=font(14), cursor='hand2',
                    bg=PAPER, fg=INK, activebackground=PAPER, activeforeground=INK,
                    bd=0, relief='flat', highlightthickness=0, padx=0, pady=0,
                    command=lambda i=n: self.choose(i))
                place(cell, r, c)
                cell.bind('<Return>', lambda e: e.widget.invoke())
                if n == selected:
                    mark = text(cell, '✓', 14, cursor='hand2')
                    mark.place(x=5, rely=0.5, anchor='w')
                    mark.bind('<ButtonRelease-1>', lambda e: self.choose(selected))
        self.any_button = ttk.Button(w, text='任意性格', style='NatureReset.TButton',
                                     width=7, command=lambda: self.choose(-1))
        self.any_button.pack(anchor='e', pady=(12, 0))
        self.any_button.bind('<Return>', lambda e: self.any_button.invoke())
        w.update_idletasks()
        x = root.winfo_rootx() + (root.winfo_width()-w.winfo_reqwidth())//2
        y = root.winfo_rooty() + (root.winfo_height()-w.winfo_reqheight())//2
        w.geometry(f'+{max(0,x)}+{max(0,y)}')
        w.deiconify()
        w.grab_set()
        cells.get(selected, self.any_button).focus_set()
