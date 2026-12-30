"""Private breeding checkpoints. The GUI owns VBA; cancellable workers own one operation."""
import hashlib,json,os,re,shutil,sys,time,uuid
from pathlib import Path
from app_paths import ROOT,short_path
from frame_range import MAX_FRAMES
from egg_session import EggSession, matches_ivs
from egg_predict import Forecast, offspring_base, egg_species, parent_traits
from egg_routes import check_position, walk_to_man, walk_to_egg
from rng.rom_data import RomData
from rng.pokemon import gender_of
import ability_names as abilities
from egg_data import is_shiny
from emulator.controller import Controller,BASE
from i18n import L,child_env
import worker_control

def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def put(path,data):
    temp=path.with_suffix('.'+uuid.uuid4().hex+'.tmp')
    temp.write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')),encoding='utf8')
    os.replace(str(temp),str(path))

def get(path):
    return json.loads(path.read_text(encoding='utf8'))

def invalid():
    return ValueError(L('位置记录已变化或损坏，请重新点「一键刷蛋」。','Position expired or damaged. Search for eggs again.'))

def slot(s,n):
    return s.folder/'vba-rr'/'save'/(s.rom.stem+str(n)+'.sgm')

def identity(s):
    return hashlib.sha256(repr(s.identity()).encode()).hexdigest()

def index(s):
    return s.folder.parent/('last_'+s.code+'_'+digest(s.save)+'.json')

def clear(s):
    path=index(s)
    if path.exists() and get(path).get('session')==s.folder.name:path.unlink()

def slots(m):
    return (7,8,6) if m.get('batch') else (7,8)

def checkpoint(s,phase,data,rows,req,batch=None):
    key='eggStep' if phase=='generate' else 'eggFinal'
    if not s.mark or s.identity()!=s.mark:raise invalid()
    try:
        s.c.chain('PASS 0','MLOAD eggStart','SAVE 7','MLOAD '+key,'SAVE 8',
                  *(['MLOAD eggStep','SAVE 6'] if batch else []))
    finally:s.restore()
    meta=dict(version=2,code=s.code,session=s.folder.name,source=digest(s.save),
              ready=uuid.uuid4().hex,identity=identity(s),phase=phase,count=req['count'],
              data=data,rows=rows.dump(),move=getattr(s,'move',None),batch=batch,
              measured=getattr(s,'measured',False))
    meta['slots']=[digest(slot(s,n)) for n in slots(meta)]
    put(s.folder/'ready.json',meta)
    put(index(s),dict(session=s.folder.name,ready=meta['ready'],checksum=digest(s.folder/'ready.json')))
    return meta

def previous(s):
    ref=get(index(s))
    if not isinstance(ref,dict):raise invalid()
    if not re.fullmatch('[0-9a-f]{12}',ref['session']):raise invalid()
    root=s.folder.parent/ref['session']
    path=root/'ready.json'
    if digest(path)!=ref['checksum']:raise invalid()
    m=get(path)
    if not isinstance(m,dict):raise invalid()
    if (m['version']!=2 or m['code']!=s.code or m['source']!=digest(s.save)
            or m['session']!=root.name or m['ready']!=ref['ready'] or m['phase'] not in ('pickup','generate')):raise invalid()
    return m,root

def bind(s,m):
    if m['slots']!=[digest(slot(s,n)) for n in slots(m)] or identity(s)!=m['identity']:raise invalid()
    s.mark=s.identity()
    if m['phase']=='generate' or m.get('batch'):
        if not s.em or m['move'] not in ('INPUTS B:2,LEFT:21,_:23','INPUTS B:2,RIGHT:21,_:23','INPUTS B:2,DOWN:21,_:23'):raise invalid()
        s.move=m['move']
    if m['phase']=='pickup':
        s.expected=m['data'][2]
        s.addr=s.ram['party']+100*len(m['data'][1])

def checked_position(s):
    # Verify all snapshots before opening the emulator or copying slots.
    try:
        m,root=previous(s)
        if type(m['slots']) is not list or len(m['slots'])!=len(slots(m)):raise invalid()
        for n,h in zip(slots(m),m['slots']):
            src=root/'vba-rr'/'save'/slot(s,n).name
            if not src.stat().st_size or digest(src)!=h:raise invalid()
        return m,root
    except (OSError,ValueError,KeyError,TypeError):
        raise invalid() from None

def resume(s):
    m,root=checked_position(s)
    if root!=s.folder:
        for n in slots(m):
            shutil.copyfile(str(root/'vba-rr'/'save'/slot(s,n).name),str(slot(s,n)))
    key='eggStep' if m['phase']=='generate' else 'eggFinal'
    try:
        s.c.chain('PASS 0',*(['LOAD 6','MSAVE eggStep'] if m.get('batch') else []),
                  'LOAD 8','MSAVE '+key,'LOAD 7','MSAVE eggStart','RELEASE','PASS 1')
    finally:s.c.set_fast(False)
    bind(s,m)
    m['session']=s.folder.name
    put(s.folder/'ready.json',m)
    put(index(s),dict(session=s.folder.name,ready=m['ready'],checksum=digest(s.folder/'ready.json')))
    return m

def selector(s,req,data):
    shiny,nature,sex,ability=req['filters']
    rom=RomData(s.rom)
    base=offspring_base(rom,data[0])
    def matches(m,ivs=True):
        pid=m['pid']
        if shiny and not is_shiny(pid,data[3],data[4]):return False
        if nature is not None and pid%25!=nature:return False
        species=m.get('species') or egg_species(base,pid)
        if species:
            if sex and sex!={'M':'♂','F':'♀','-':'—'}[gender_of(pid,rom.gender_ratio(species))]:return False
            if ability and ability!=abilities.resolve(abilities.pair(rom,species),m.get('ability_bit',pid&1)):return False
        return not ivs or matches_ivs(m,req['rules'])
    return matches

def preview_ivs(s,m,req,cancel,progress):
    """Inspect one generation without consuming it or losing the first table."""
    c=s.c
    frame,mon=req['row']
    path=s.folder/'preview.json'
    # eggFinal is a single in-memory slot. Invalidate the old choice before
    # touching it, even if calibration of the new choice fails or is cancelled.
    put(path,{})
    c.chain('PASS 0','MLOAD eggStart','MSAVE eggOrigin')
    try:
        c.set_fast(True)
        progress(L('正在核对选中的生蛋帧','Checking selected generation'),1,1)
        if s._replay('eggStep',frame,[s.move],cancel) is None:return dict(stopped=True)
        if s.info()[2]!=mon['pid']:
            raise ValueError(L('生蛋结果与预测不符，已回到原位。请重选生蛋帧。','Egg mismatch. Position restored. Choose another frame.'))
        if not walk_to_man(s,cancel):return dict(stopped=True)
        data=s.info()
        s.page_size=min(65536,max(1,req.get('limit',500)))
        rows=s.search(req['count'],cancel,progress,locked=True)
    finally:
        c.chain('MLOAD eggOrigin','MSAVE eggStart')
        s.restore()
    if cancel.is_set():return dict(stopped=True)
    if not rows:
        return dict(message=L('没有可用的领取帧，请重选生蛋目标。','No pickup frames. Choose another egg.'))
    result=dict(ready=m['ready'],preview=uuid.uuid4().hex,phase='pickup',
                frame=frame,data=data,rows=rows.dump(),count=req['count'],measured=s.measured)
    put(path,result)
    return result

def run(s,req,cancel,progress):
    s.report=progress
    op=req['op']
    if op=='resume':
        try:return resume(s)
        except (OSError,ValueError,KeyError,TypeError):raise invalid()
    count=req['count']
    if type(count) is not int or not 1<=count<=MAX_FRAMES:raise invalid()
    if cancel.is_set():return dict(stopped=True)
    if op in ('generate','pickup'):
        try:m,root=previous(s)
        except (OSError,ValueError,KeyError,TypeError):raise invalid()
        if root!=s.folder or m['ready']!=req['ready']:raise invalid()
        bind(s,m)
        if req.get('preview'):
            if op!='pickup' or m['phase']!='generate' or not s.em:raise invalid()
            v=get(s.folder/'preview.json')
            if v.get('preview')!=req['preview'] or v['ready']!=m['ready']:raise invalid()
            m=v
            s.expected=m['data'][2]
            s.addr=s.ram['party']+100*len(m['data'][1])
        if m['phase']!=op or not Forecast.load(m['rows']).matches(req['row']):raise invalid()
        if cancel.is_set():return dict(stopped=True)
        if op=='generate':return preview_ivs(s,m,req,cancel,progress)
        progress(L('正在领取并核对结果','Verifying pickup'),1,1)
        released=s.take(req['row'],cancel)
        if released is None:return dict(stopped=True)
        clear(s)
        return dict(received=True,row=req['row'],data=m['data'])
    if op!='capture':raise invalid()
    data=s.info()
    pp,party,pid,tid,sid,steps=data
    if not all(pp) or len(party)>=6:
        raise ValueError(L('请寄存两只亲代，队伍至少留一个空位。','Deposit two parents and leave one free party slot.'))
    check_position(s,pid,turn=op=='capture')
    s.select_egg=selector(s,req,data)
    s.page_size=min(65536,max(1,req.get('limit',500)))
    if not pid and s.em:
        # Keep ordinary candidates too: changing "Shiny only" needs no new walk.
        rows=s.generate(count,cancel,progress,False,None)
        if cancel.is_set():return dict(stopped=True,data=data)
        if not rows:return dict(data=data,message=L('没有生蛋结果，请扩大搜索范围。','No eggs. Increase the range.'))
        return checkpoint(s,'generate',data,rows,req)
    if not pid:
        parent_traits(s.rom,pp)
        if not walk_to_egg(s,cancel,progress):return dict(stopped=True)
        data=s.info();pid=data[2]
        if not pid:raise ValueError(L('未识别到待领蛋，请检查亲代后重试。','No egg detected. Check the parents and retry.'))
    if s.em and req['filters'][0] and not is_shiny(pid,tid,sid):
        return dict(data=data,message=L('绿宝石这枚蛋已确定为普通蛋，已保留。可取消「仅闪光」刷个体值，或手动处理后再刷下一枚。','This Emerald egg is already non-shiny. Clear Shiny only to search IVs or handle this egg yourself first.'))
    rows=s.search(count,cancel,progress)
    if cancel.is_set():return dict(stopped=True,data=data)
    if not rows:return dict(data=data,message=L('范围内没有结果，请扩大搜索范围。','No results. Increase the range.'))
    return checkpoint(s,'pickup',data,rows,req)

class Cancellation:
    def __init__(self,folder):
        self.folder=folder
    def is_set(self):
        return (self.folder/'cancel').exists() or time.time()-(self.folder/'request.json').stat().st_mtime>30

class Attached:
    def __init__(self,c):self.c=c;self.proc=int((Path(c.ipc)/'vba.pid').read_text())
    def alive(self):return self.c._emulator_alive()
    def stop_wild_bridge(self):return False  # Only the GUI owns the verified window handle.

def worker(token):
    from gui import GAMES
    from emulator.controller import acquire_run_lock
    if not re.fullmatch('[0-9a-f]{12}',token):raise invalid()
    folder=Path(ROOT)/'egg_sessions'/token
    req=get(folder/'request.json')
    try:
        if not acquire_run_lock():raise RuntimeError(L('已有任务正在运行。','Another task is running.'))
        code=req['code']
        rom=next(g[2] for g in GAMES.values() if g[1]==code)
        s=EggSession(rom,code,folder/'input.sav')
        s.folder=folder;s.base=Path(BASE)/token
        ipc=s.base/'ipc'
        if (ipc/'vba.pid').read_text().strip()!=str(req['pid']) or digest(ipc/'bridge_instance.txt')!=req['bridge'] or digest(s.save)!=req['source']:raise invalid()
        s.c=Controller(timeout=8,ipc=short_path(str(ipc)))
        s.c.seq=int(req['id'][:7],16)+5000
        s.v=Attached(s.c)
        if not s.alive() or s.c.call('INFO')['code']!=code:raise invalid()
        last=[0,None]
        def progress(msg,n,total):
            now=time.monotonic()
            if now-last[0]>.15 or msg!=last[1] or n==total:
                last[:]=[now,msg]
                print('EGG '+json.dumps([msg,n,total]),flush=True)
        result=run(s,req,Cancellation(folder),progress)
    except Exception as exc:
        import traceback
        traceback.print_exc()
        result=dict(error=str(exc))
    put(folder/'result.json',dict(id=req['id'],result=result))

def dispatch(s,req,abort,progress):
    folder=s.folder
    cancel=folder/'cancel'
    if cancel.exists():cancel.unlink()
    req.update(id=uuid.uuid4().hex,pid=s.v.proc.pid,code=s.code,source=digest(s.save),bridge=digest(s.base/'ipc'/'bridge_instance.txt'))
    put(folder/'request.json',req)
    log=folder/(req['id']+'.log')
    log.touch()
    args = worker_control.command(log) + ['--egg-job', folder.name]
    proc=worker_control.spawn(args,cwd=ROOT,env=child_env(),creationflags=0x08000000)
    try:
        heartbeat=0;deadline=None
        with log.open('rb') as f:
            while proc.poll() is None:
                if abort.is_set() and not deadline:
                    cancel.touch();deadline=time.monotonic()+20
                if deadline and time.monotonic()>deadline:
                    worker_control.cancel(proc)
                    raise RuntimeError(L('已中止超时任务，请重新读取当前位置。','Timed out. Read position again.'))
                if time.monotonic()>heartbeat:
                    (folder/'request.json').touch();heartbeat=time.monotonic()+3
                for line in f:
                    if line.startswith(b'EGG '):
                        try:progress(*json.loads(line[4:]))
                        except ValueError:pass
                time.sleep(.06)
    finally:
        if proc.poll() is None:worker_control.cancel(proc)
        worker_control.finish(proc)
    if proc.returncode:raise RuntimeError(L('孵蛋任务异常退出，请重新读取当前位置。','Breeding worker exited. Read position again.'))
    reply=get(folder/'result.json')
    if reply['id']!=req['id']:raise invalid()
    result=reply['result']
    if 'error' in result:raise RuntimeError(result['error'])
    return result
