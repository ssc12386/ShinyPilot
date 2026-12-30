from struct import unpack_from
from automation.static_hunt import StaticRunner
from i18n import L

SUPPORTED=frozenset(('AXVJ','AXPJ','AXVE','AXPE','BPRJ','BPGJ','BPRE','BPGE'))

def route(s):
    # Walk down the gap first, then shuttle on the path. The egg check can
    # occur on either of those first steps, including the very first one.
    return (47,7,0,32,3) if s.rs or s.em else (16,15,3,15,1)

def position(s):
    return unpack_from('<hhBB',s.c.read(s.block('sb1'),6))

def check_position(s,pending,turn=False):
    x,y,g,num,lid=route(s)
    px,py,group,number=position(s)
    if (group,number)==(g,num):
        actors={o['local']:o for o in StaticRunner.objects(s) if o['local']==255 or o['map']==(g,num)}
        me,man=actors.get(255),actors.get(lid)
        if (me and man and (me['x'],me['y'])==(px,py)
                and px==man['x']==x and py==man['y']+1):
            if me['facing']==2:return
            if turn:
                # Continue normally resets the player's facing to down. Only
                # turn into a verified occupied tile, never interact with A.
                s.c.chain('PASS 0','MSAVE eggFacing')
                try:
                    s.c.inputs('UP:3,_:30')
                    return check_position(s,pending)
                except Exception:
                    s.c.call('MLOAD','eggFacing')
                    raise
                finally:s.c.chain('RELEASE','PASS 1')
        # Keep the previous walking positions usable for existing saves.
        if not pending and py==y and px in (x-1,x) and man and man['x']==x:
            return
    raise ValueError(L('请下车，关闭菜单，站在培育屋爷爷正下方紧挨着他，面朝上，不要按 A。',
                       'Dismount, close menus and face the Day-Care Man from directly below. Do not press A.'))

def next_step(s):
    x,y,g,num,_=route(s)
    px,py,group,number=position(s)
    if (group,number)==(g,num):
        if px==x and y-2<=py<y:
            return 'DOWN',(x,py+1,g,num)
        if py==y and px in (x-1,x):
            return ('LEFT' if px==x else 'RIGHT'),(2*x-1-px,y,g,num)
    raise ValueError(L('偏离等蛋路线，请下车并关闭菜单。','Off route. Dismount and close menus.'))

def walk_to_man(s,cancel):
    c=s.c
    x,y,g,num,lid=route(s)
    c.inputs('_:60')
    if position(s)==(x-1,y,g,num):c.inputs('RIGHT:12,_:23')
    for _ in range(5):
        if cancel is not None and cancel.is_set():return False
        actors={o['local']:o for o in StaticRunner.objects(s) if o['local']==255 or o['map']==(g,num)}
        me,man=actors.get(255),actors.get(lid)
        if not me or not man or me['x']!=x or man['x']!=x or not man['y']<me['y']<=y:break
        if man['y']==me['y']-1 and me['facing']==2:
            check_position(s,True)
            return True
        c.inputs('UP:12,_:23')
    raise ValueError(L('无法走回爷爷面前，请下车并关闭菜单。','Cannot return to the Day-Care Man. Dismount and close menus.'))

def walk_to_egg(session,cancel,progress):
    if session.code not in SUPPORTED:raise ValueError(L('当前版本不支持该步行路线。','Walking route not available for this game.'))
    pp,team,pending,tid,sid,left=session.info()
    if not all(pp) or len(team)>=6 or pending:
        raise ValueError(L('需要两只亲代、队伍空位且没有待领蛋。','Two parents, a free party slot and no pending egg required.'))
    check_position(session,False)
    c=session.c
    base=session.block('sb1')
    dc=base+session.offset+276
    def run():
        for j in range(left):
            if cancel.is_set():return False
            progress(L('步行至生蛋判定','Walking to egg check'),j+1,left)
            direction,dest=next_step(session)
            move='INPUTS '+direction+':12,_:23'
            if j==left-1:break
            c.call(move)
            if position(session)!=dest or c.read(dc,1)[0]!=(256-left+j)%256:
                raise ValueError(L('未能正常步行，请下车并关闭菜单。','Unable to walk. Dismount and close menus.'))
        c.call('MSAVE routeRoll')
        for j in range(128):
            if cancel.is_set():return False
            progress(L('检查生蛋时机','Checking egg timing'),j+1,128)
            data=c.chain('MLOAD routeRoll','MSAVE routeTry','IDLE 1','MSAVE routeRoll','MLOAD routeTry',move,'READ %08X 6'%dc)
            b=bytes.fromhex(data[-1]['_raw'])
            if b[0]!=255:raise ValueError(L('生蛋步数不符，请重新定位。','Unexpected step count. Reposition and retry.'))
            if any(b[4:6]):break
        else:raise ValueError(L('未生成蛋，请检查亲代是否可以生蛋。','No egg. Check parent compatibility.'))
        if not walk_to_man(session,cancel):return False
        c.call('SAVE',9)
        return True
    session.mark=None
    c.chain('PASS 0','MSAVE eggStart')
    done=False
    try:
        c.set_fast(True)
        done=run()
        return done
    finally:
        if not done:session.restore()
        else:
            try:c.chain('RELEASE','PASS 1')
            finally:c.set_fast(False)
