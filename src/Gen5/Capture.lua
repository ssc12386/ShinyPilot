-- One capture session owns exactly one in-memory snapshot of the command
-- menu. The user's save, quick save and the hunt's return point stay separate.
local catchCommand=(function()
 local fourth=g.obj~=nil
 local current=nil
 local function foeKey()
  if fourth then
   local value=enemy()
   if not value or rd(rd(g.obj)+g.enemy-4)~=1 then return nil end
   return value:sub(1,8)
  end
  if rd(foe)==0 or rw(foe+6)==0 or rb(foe-4)~=1 then return nil end
  return raw(foe,4)
 end
 local function cancelled()
  local file=io.open(root.."catch.stop","rb")
  if file then file:close();error("CANCEL",0) end
 end
 local function step(n,x,y)
  for i=1,n do
   if i%12==1 then cancelled() end
   joypad.set({})
   stylus.set({touch=x~=nil and i<=4,x=x or 0,y=y or 0})
   if i>=n-3 then emu.speedmode("nothrottle") end
   emu.frameadvance()
  end
  emu.speedmode("maximum")
  local image=gui.gdscreenshot()
  if view then
   if fourth then pcall(sendView) else pcall(paint) end
  end
  return image
 end
 local function colors(img,red)
  local count=0
  for y=212,(red and 254 or 336),4 do
   for x=10,245,4 do
    local i=13+4*(y*256+x)
    local r,v,b=img:byte(i,i+2)
    if red and r>132 and v<107 and r>v+70 and b<117 or not red and r>=175 and v>=107 and b<100 then count=count+1 end
   end
  end
  return count
 end
 local function menu(img)
  local c=colors(img,true)
  if fourth then return c>=210 and c<=320 end
  return c>=480 and c<=700
 end
 -- The same 10x10 centre of the inventory sprite is used on the list
 -- and confirmation views. Identify both independently, never by slot.
 local icons={
  [199295214]=4,[509828381]=2,[148992173]=3,[347867622]=6,
  [105992551]=7,[447378481]=8,[68687715]=9,[878507692]=10,
  [341002190]=11,[128307692]=12,[574112481]=13,[665797586]=14,
  [394876223]=15,[188011928]=1,[987717306]=492,[874202758]=493,
  [881769353]=494,[109015352]=495,[25588456]=496,[18416771]=497,[330423758]=498
 }
 local function ball(img,cx,cy)
  local sum=0
  for y=cy-5,cy+4 do
   for x=cx-5,cx+4 do
    local k=13+4*(y*256+x)
    local a,b,c=img:byte(k,k+2)
    sum=(sum*131+math.floor(a/8)*1024+math.floor(b/8)*32+math.floor(c/8))%1000000007
   end
  end
  return icons[sum]
 end
 -- Only the positive in-game catch banner qualifies. Losing the foe
 -- (including a flee, faint, or an ejection) cannot indicate a catch.
 local function caught(img)
  local sum=0
  for y=153,165 do
   for x=(fourth and 16 or 8),(fourth and 61 or 59) do
    local k=13+4*(y*256+x)
    local r,v,b=img:byte(k,k+2)
    local ink=fourth and math.max(r,v,b)<145 or not fourth and math.min(r,v,b)>220
    sum=(sum*31+(ink and 1 or 0))%1000000007
   end
  end
  if fourth then return sum==809700953 or sum==635859609 end
  -- Gen V English uses the Gotcha! banner. Require the game-specific text.
  if code=="IRBO" or code=="IRAO" or code=="IREO" or code=="IRDO" then return sum==13201505 end
  return sum==141323007
 end
 local function countBall(idWanted)
  local start,slots
  if fourth then
   start=data()+(g.hg and 0xd14 or g.dp and 0xef4 or 0xd00)
   slots=g.hg and 24 or 15
  else start=bag;slots=310 end
  for j=0,slots-1 do
   if memory.readword(start+j*4)==idWanted then return memory.readword(start+j*4+2) end
  end
  return 0
 end
 -- The inventory has already confirmed a positive count. A slow transition,
 -- an animated page or an unrecognised icon must not be reported as zero stock.
 local function fifthPocket(id)
  local function check()
   cancelled()
   if foeKey()~=current.key then error("CHANGED",0) end
  end
  local function itemPage(img)
   local ids={}
   local pos
   for j=0,5 do
    local which=ball(img,32+128*(j%2),233+48*math.floor(j/2))
    ids[j+1]=which or 0
    if which==id then pos=j end
   end
   if not pos and not (ids[1]>0 or ids[2]>0 or ids[3]>0 or ids[4]>0 or ids[5]>0 or ids[6]>0) then return end
   return table.concat(ids,":"),pos
  end
  local img=step(72,36,168)
  for n=0,12 do
   check()
   if colors(img,true)<=120 and colors(img,false)>=12 then break end
   if n==12 then error("BAG",0) end
   img=step(12)
  end
  check()
  img=step(66,188,43)
  local seen,prior,reverse={},nil,false
  for page=1,7 do
   local key,pos
   for n=0,8 do
    check()
    key,pos=itemPage(img)
    if key and key~=prior then break end
    if n<8 then img=step(12) end
   end
   if not key then error("LIST5",0) end
   if pos then
    check()
    img=step(58,60+128*(pos%2),32+48*math.floor(pos/2))
    for n=0,8 do
     check()
     if ball(img,36,232)==id then return end
     if n<8 then img=step(12) end
    end
    error("SELECT",0)
   end
   -- A remembered pocket may open on a middle or last page. Try both
   -- directions without assuming that the menu wraps around.
   if seen[key] then
    if reverse then break end
    reverse=true
    seen={}
   end
   seen[key]=true
   prior=key
   if page<7 then check();img=step(50,reverse and 20 or 59,173) end
  end
  error("LIST5",0)
 end
 local function pocket(id)
  if not fourth then return fifthPocket(id) end
  local img=step(72,36,168)
  -- In Platinum the lower screen can still be black after 84 frames.
  -- Poll the current menu without another touch, keeping cancellation
  -- and the original colour / icon tests on every path.
  if fourth then
   for wait=1,12 do
    if colors(img,true)<=120 and colors(img,false)>=800 then break end
    if foeKey()~=current.key then error("CHANGED",0) end
    img=step(12)
   end
  end
  if colors(img,true)>120 or colors(img,false)<(fourth and 800 or 12) then error("BAG",0) end
  -- Gen IV may reopen on a middle page. Wait out blank frames and
  -- stale previous pages before selecting a slot. Never infer zero stock
  -- from the number of recognised icons.
  local function check4()
   cancelled()
   if foeKey()~=current.key then error("CHANGED",0) end
  end
  local function page4(previous)
   local last
   for wait=0,6 do
    check4()
    local ids,any,pos={},false,nil
    for j=0,5 do
     local which=ball(img,40+128*(j%2),233+48*math.floor(j/2))
     ids[j+1]=which or 0
     if which then any=true end
     if which==id then pos=j end
    end
    local key=any and table.concat(ids,":") or nil
    if key and key==last and (key~=previous or wait>=4) then return key,pos end
    last=key
    if wait<6 then img=step(12) end
   end
   error("BAG",0)
  end
  check4()
  img=step(66,188,43)
  local seen,reverse,previous={},false,nil
  local limit=g.hg and 8 or 6
  for page=1,limit do
   local key,pos=page4(previous)
   if pos then
    check4()
    img=step(58,60+128*(pos%2),32+48*math.floor(pos/2))
    for wait=0,6 do
     check4()
     if ball(img,36,232)==id then return end
     if wait<6 then img=step(12) end
    end
    error("SELECT",0)
   end
   if seen[key] then
    if reverse then break end
    reverse=true
    seen={}
   end
   seen[key]=true
   previous=key
   if page<limit then
    check4()
    if reverse then img=step(42,20,174) else img=step(50,59,173) end
   end
  end
  error("BAG",0)
 end
 -- Capture checks use a battle stream. The field seed and the MT cursor
 -- can move independently. Observe the first real throw, then keep only
 -- a uniquely identified battle state for this opponent and this run.
 local function word(a) return memory.readdword(a)%4294967296 end
 local function beforeThrow()
  local words={}
  for i=1,1048576 do
   if i%32768==1 then cancelled() end
   words[i]=word(0x01fffffc+4*i)
  end
  return words
 end
 local function nextPair(l,h)
  -- The game's 64-bit step in base 65536, exact under Lua 5.1.
  local a,b,c,d=l%65536,math.floor(l/65536),h%65536,math.floor(h/65536)
  local u=a*0x8965+0x269ec3
  local v=b*0x8965+a*0x6c07+math.floor(u/65536)
  local w=c*0x8965+b*0x6c07+a*0x8b65+math.floor(v/65536)
  local t=d*0x8965+c*0x6c07+b*0x8b65+a*0x5d58+math.floor(w/65536)
  return u%65536+v%65536*65536,w%65536+t%65536*65536
 end
 local function distance(l,h,x,y,limit)
  for n=1,limit do
   if fourth then l=nextseed(l) else l,h=nextPair(l,h) end
   if l==x and h==y then return n end
  end
 end
 local function locate(words)
  local found
  for i=1,(fourth and 1048576 or 1048575) do
   if i%16384==1 then cancelled() end
   local addr,l=0x01fffffc+4*i,words[i]
   if l~=0 and addr~=(fourth and g.rng or rng) then
    local x=word(addr)
    if l~=x then
     local h,y=fourth and 0 or words[i+1],fourth and 0 or word(addr+4)
     if distance(l,h,x,y,24) then
      if found then return nil end
      found={addr=addr,low=l,high=h}
     end
    end
   end
  end
  return found
 end
 local function key(l,h) return hex(h)..hex(l) end
 local function listBalls()
  if fourth and (job or opening) then return "LIST 0 " end
  local key=foeKey()
  if not key then return "LIST 0 " end
  local order=fourth and (g.hg and {4,3,2,15,13,14,6,7,8,9,10,11,12,492,493,494,495,496,497,498,1}
   or {4,3,2,15,13,14,6,7,8,9,10,11,12,1})
   or {4,3,2,15,13,14,6,7,8,9,10,11,12,1}
  local out={}
  for _,id in ipairs(order) do
   local n=countBall(id)
   if n>0 and n<=999 then out[#out+1]=id..":"..n end
  end
  return "LIST 1 "..table.concat(out,",")
 end
 local function calibrate(c)
  if not c.stream then error("UNKNOWN_ROLL",0) end
  local r=c.stream
  local l,h=word(r.addr),fourth and 0 or word(r.addr+4)
  if not c.seen[key(l,h)] and distance(r.low,r.high,l,h,4096) then
   r.low,r.high=l,h
   return
  end
  -- Check progressive emulated-frame timing in bag; never bypass freeze protection.
  for stepIdx=1,240 do
   cancelled()
   local img=step(1)
   if ball(img,36,232)~=c.ball then error("SELECT",0) end
   if foeKey()~=c.key then error("CHANGED",0) end
   l,h=word(r.addr),fourth and 0 or word(r.addr+4)
   if not c.seen[key(l,h)] and distance(r.low,r.high,l,h,4096) then
    r.low,r.high=l,h
    return
   end
  end
  error("SAME_ROLL",0)
 end
 local function attempt(arg)
  if arg=="LIST" then return listBalls() end
  if arg=="RESET" then error("CANCEL",0) end
  local which,policy=arg:match("^(%d+) (%d)$")
  local id=tonumber(which)
  if id then
   if current then error("CANCEL",0) end
   if fourth and not ((id>=1 and id<=15 and id~=5) or (g.hg and id>=492 and id<=498)) then error("BLOCKED",0) end
   local key=foeKey()
   if not key or fourth and (job or opening) then error("BATTLE",0) end
   local img=step(6)
   for i=1,35 do
    if menu(img) then break end
    img=step(42)
   end
   if not menu(img) or foeKey()~=key then error("MENU",0) end
   current={key=key,ball=id,n=0,state=savestate.create(),stock=countBall(id),used=0,multi=policy=="1"}
   savestate.save(current.state)
   if current.stock==0 then error("EMPTY",0) end
   if fourth and current.stock>999 then error("STOCK",0) end
   local record=fourth and enemy() or raw(foe,136)
   local owner=fourth and ids() or hex(rd(party+0x60c))
   return "READY "..key.." "..current.stock.." "..owner.." "..record
  end
  if arg~="THROW" or not current then error("BATTLE",0) end
  local c=current
  -- Unified Spec 6.2: Always restore the SAME immutable base savestate (c.state),
  -- then wait progressive +0, +1, +2, +3... emulated frames from this same baseline.
  savestate.load(c.state)
  if foeKey()~=c.key then error("CHANGED",0) end
  local offset=c.n
  c.n=c.n+1
  local screen=step(1+offset)
  if not menu(screen) or foeKey()~=c.key then error("CHANGED",0) end
  if c.seen and c.stream then
   local r=c.stream
   local l,h=word(r.addr),fourth and 0 or word(r.addr+4)
   if c.seen[key(l,h)] or not distance(r.low,r.high,l,h,4096) then
    for extra=1,240 do
     cancelled()
     screen=step(1)
     c.n=c.n+1
     if not menu(screen) or foeKey()~=c.key then error("CHANGED",0) end
     l,h=word(r.addr),fourth and 0 or word(r.addr+4)
     if not c.seen[key(l,h)] and distance(r.low,r.high,l,h,4096) then break end
    end
   end
  end
  pocket(c.ball)
  if foeKey()~=c.key then error("CHANGED",0) end
  if c.seen then calibrate(c) end
  local stock=countBall(c.ball)
  -- Gen IV keeps a battle-local bag until battle end.
  if stock<=0 or c.used>=c.stock or (not fourth and stock~=c.stock-c.used)
   or (fourth and stock~=c.stock and stock~=c.stock-c.used) then error("STOCK",0) end
  local words=not c.seen and beforeThrow()
  cancelled()
  local img=step(68,103,172)
  if ball(img,36,232)==c.ball then
   img=step(40)
   if ball(img,36,232)==c.ball then error("SELECT",0) end
  end
  if words then
   c.stream=locate(words);words=nil
   c.seen={}
  end
  if c.stream then c.seen[key(c.stream.low,c.stream.high)]=true end
  c.misses=0
  c.used=c.used+1
  for tick=1,62 do
   img=step(36)
   if caught(img) then
    if not fourth and countBall(c.ball)~=c.stock-c.used then error("STOCK",0) end
    current=nil
    return "CAUGHT "..c.key
   end
   if tick>=9 and menu(img) then
    if foeKey()~=c.key then error("CHANGED",0) end
    if not fourth and countBall(c.ball)~=c.stock-c.used then error("STOCK",0) end
    if c.multi and c.used<c.stock and c.ball~=1 then
     if not c.turn then c.turn=savestate.create() end
     savestate.save(c.turn)
     return "NEXT "..c.key
    end
    break
   end
   if tick>=32 and (not c.multi or c.used>=c.stock or foeKey()~=c.key) then break end
  end
  if c.ball==1 then error("MASTER",0) end
  if c.multi and c.used>=c.stock then error("EXHAUST",0) end
  c.used=0;c.turn=nil
  savestate.load(c.state)
  if foeKey()~=c.key then error("CHANGED",0) end
  return "RETRY "..c.key
 end
 return function(arg)
  if arg=="LIST" then
   local ok,res=pcall(listBalls)
   return ok and res or "LIST 0 "
  end
  if fourth then setSpeed("maximum") else speed(true) end
  local ok,result=pcall(attempt,arg)
  -- A missed stylus press is safe to repeat only after rolling back.
  if not ok and current and current.n>0 and (result=="BAG" or result=="LIST5" or result=="SELECT" or result=="EMPTY") then
   local c=current
   c.misses=(c.misses or 0)+1
   if c.misses<=3 and pcall(savestate.load,c.state) and foeKey()==c.key then
    c.used=0;c.turn=nil
    ok=true;result="RESYNC "..c.key
   end
  end
  if not ok then
   if current then
    if tostring(result)=="CANCEL" then
     -- Unified Spec 6.4: Manual Stop keeps live screen without rolling back!
     current=nil
    else
     local restored=pcall(savestate.load,current.state)
     current=nil
     if not restored then result="RESTORE" end
    end
   end
   result="FAIL "..tostring(result)
  end
  if fourth then release() else reset() end
  return result
 end
end)()

