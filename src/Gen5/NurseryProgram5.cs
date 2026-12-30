static class NurseryProgram5 {
 internal const string Lua=@"-- Private nursery checkpoints never use a numbered quicksave slot. All state
-- changes go through the ordinary DS buttons or a verified emulator checkpoint.
local nursery
do
 local pos=id+(bw and 0x1A94C or 0x1CA4C)
 local held,staged
 local function centered()
  return rw(pos+4)==32768 and rw(pos+12)==32768
 end
 local function route()
  return rw(pos)==321 and rw(id+(bw and 0x1B020 or 0x1CDA0))==321
 end
 local function facing()
  if not route() or not centered() then return false end
  local x,y,d=rw(pos+6),rw(pos+14),rw(pos+24)
  return x==747 and y==556 and d==49152 or
         x==749 and y==556 and d==16384 or
         x==748 and y==557 and d==0
 end
 local function ready() return rb(day+456)%2==1 end
 local function partyNow()
  local result={}
  for j=0,rb(party-4)-1 do
   local at=party+j*220
   if rw(at+4)%4~=0 then return ""-"" end
   result[#result+1]=raw(at,220)
  end
  return table.concat(result,"" "")
 end
 local function save(point)
  local s=point and point.state or savestate.create()
  savestate.save(s)
  return {state=s,key=seed(),idx=rd(mt+2496),size=rb(party-4),egg=raw(day+456,bw and 4 or 12)}
 end
 local function load(point)
  assert(point,""NUR_CHECKPOINT"")
  savestate.load(point.state)
  assert(seed()==point.key and point.idx==rd(mt+2496) and point.size==rb(party-4)
     and point.egg==raw(day+456,bw and 4 or 12),""DESYNC"")
 end
 local function home()
  assert(facing(),""NUR_STAND"")
  return {x=rw(pos+6),y=rw(pos+14),face=rw(pos+24),id=rd(id),size=rb(party-4)}
 end
 local function walk(start,maxSteps,untilReady)
  local total,frames,idle=0,0,0
  local allowHatch=true
  local function drive(axis,target)
   local delta=target-rw(pos+axis+2)
   if delta==0 and rw(pos+axis)==32768 then return end
   local dir=delta>0 and 1 or -1
   local key=axis==4 and (dir>0 and ""right"" or ""left"") or (dir>0 and ""down"" or ""up"")
   local function diff() return dir*((target-rw(pos+axis+2))*65536+32768-rw(pos+axis)) end
   local moved=0
   while diff()>0 do
    if frames%12==0 then check() end
    assert(route() and rd(id)==start.id and rb(party-4)==start.size,""NUR_ROUTE"")
    local prior=diff()
    local k={}
    -- Release before the next step is buffered. Alternate neutral frames
    -- and B during a hatch. Never confirm the naming dialog with A.
    if idle>=44 then
     if not allowHatch or idle>=1750 then error(""NUR_BLOCKED"") end
     if idle%32<3 then k.B=true end
     if idle%36>=26 and prior>=65536 then k[key]=true end
    else
     if prior>32768 then k[key]=true end
     k.B=true
    end
    frame(k)
    frames=frames+1
    local after=diff()
    if after~=prior then
     idle=0
     if after==0 or after%65536==0 then
      moved=moved+1;total=total+1
      if total%32==0 then put(""beat"",""NURSERY ""..total.."" ""..maxSteps) end
     end
    else idle=idle+1 end
    if after<0 or moved>24 or frames>maxSteps*48+12000 then error(""NUR_ROUTE"") end
   end
   assert(centered() and route(),""NUR_ROUTE"")
  end
  drive(12,558)
  local right=false
  while total<maxSteps and not (untilReady and ready()) do
   drive(4,right and 751 or 739)
   right=not right
  end
  if start.x==747 and start.y==556 then
   -- Old guide fixtures started on the sign. Return to a reachable tile.
   start.x,start.y,start.face=748,557,0
  end
  drive(4,start.x)
  drive(12,start.y)
  for i=1,8 do frame() end
  if rw(pos+24)~=start.face then
   local key=start.face==16384 and ""left"" or start.face==49152 and ""right"" or ""up""
   for i=1,3 do frame({[key]=true}) end
   for i=1,16 do frame() end
  end
  assert(facing() and rw(pos+6)==start.x and rw(pos+14)==start.y and
    rd(id)==start.id and rb(party-4)==start.size,""NUR_STAND"")
  return total
 end
 nursery=function(op)
  if op:sub(1,5)==""BOOT "" then
   assert(emu.stableBoot and plannedBoot and savedSeed,""NUR_BOOT"")
   local original=plannedBoot
   plannedBoot=1
   local ok,result=pcall(runClock5,""TIME5 ""..op:sub(6))
   plannedBoot=original
   if not ok then error(result) end
   return result
  end
  if op==""IDLE"" then
   restore()
   local prev=seed()
   speed(true)
   for i=1,150 do
    if i%12==0 then check() end
    frame()
    if prev~=seed() then return ""MOVING"" end
   end
   return ""STILL""
  end
  if op==""HERE"" then return facing() and ""OK"" or ""AWAY"" end
  if op==""TEAM"" then return partyNow() end
  if op==""PIN"" then
   -- Never overwrite the last verified point with an incomplete state.
   local fresh=save(staged)
   staged,held=held,fresh
   return held.key
  end
  if op==""ROLLBACK"" then load(held);return seed() end
  if op==""RELEASE"" then held=nil;staged=nil;return ""OK"" end
  if op==""CLOSE"" then
   speed(true)
   for j=1,295 do
    if j%16==0 then check() end
    frame({B=j%14<3})
   end
   for j=1,12 do frame() end
   assert(facing() and not ready(),""NUR_CLAIM"")
   return partyNow()
  end
  local mode,n=op:match(""^(%u+) (%d+)$"")
  n=tonumber(n)
  assert(n and n>=1 and n<=2048 and (mode==""MAKE"" or mode==""WALK""),""NUR_COMMAND"")
  local start=home()
  if mode==""MAKE"" then
   assert(rd(day)==1 and rd(day+228)==1 and start.size<6,""NUR_PARENTS"")
   if ready() then return ""0 1"" end
  end
  staged=save(staged)
  speed(true)
  local ok,steps=pcall(walk,start,n,mode==""MAKE"")
  if not ok then load(staged);error(steps) end
  return steps.."" ""..(ready() and ""1"" or ""0"")
 end
end

-- A short Route 7 retry from the room snapshot. The exact wanted PID can
-- sit between two consecutive rain ticks. Only wait for live actor draws
-- indoors, then use the normal down/A exit and measure the outdoor timing.
local function rainWindow5(op)
 local key,trainer,hold,press,cycle=op:match(""^RAIN (%x+) (%x+) (%d+) (%d+) (%d+)$"")
 hold,press,cycle=tonumber(hold),tonumber(press),tonumber(cycle)
 assert(key and trainer and hold<=128 and press<=1750 and cycle>=4 and cycle<=20,""DESYNC"")
 if not bw or not storm or not roam or not origin or origin~=key or birds then return ""NONE"" end
 check();active=true;speed(true);restore()
 local pos=id+0x1A94C
 if rw(pos)~=344 or hex(rd(id))~=trainer or seed()~=key or rb(roam+18)==1 then return ""NONE"" end
 local tile=raw(pos,16)..rw(pos+24)
 local count,index=rb(party-4),rd(mt+2496)
 local n,t,low=0,0,rd(rng)
 local function advance(input)
  if t%16==0 then check() end
  if t%120==0 then put(""beat"",""CHECK ""..n) end
  t=t+1;frame(input or {})
  if low~=rd(rng) then
   local limit=n+2048
   repeat low=nextlow(low);n=n+1 until low==rd(rng) or n>=limit
   assert(low==rd(rng),""DESYNC"")
  end
 end
 local indoors
 local saved=storm.rainHold
 if saved and saved.key==key and saved.trainer==trainer and saved.hold==hold and saved.tile==tile then
  check();savestate.load(saved.state)
  if seed()~=saved.seed then error(""DESYNC"") end
  n,t,low,indoors=saved.n,saved.t,rd(rng),saved.room
 else
  while n<hold and t<4500 do advance() end
  if n<hold or raw(pos,16)..rw(pos+24)~=tile or hex(rd(id))~=trainer or
     rb(party-4)~=count or rd(mt+2496)~=index then return ""STATIC"" end
  indoors=n
  for tick=1,1052 do
   advance(tick<=30 and {down=true} or (tick-31)%14<3 and {A=true} or nil)
  end
  if rb(roam+18)==1 or hex(rd(id))~=trainer or rb(party-4)~=count or rd(mt+2496)~=index then return ""NONE"" end
  local state=savestate.create()
  check();savestate.save(state)
  storm.rainHold={key=key,trainer=trainer,hold=hold,room=indoors,tile=tile,n=n,t=t,state=state,seed=seed()}
 end
 local anchor=n
 if rb(roam+18)==1 or hex(rd(id))~=trainer or rb(party-4)~=count or rd(mt+2496)~=index then return ""NONE"" end
 for i=1,2600 do
  if n>=press then break end
  advance()
 end
 if n<press then return ""NONE"" end
 local before,start=n,seed()
 for tick=1,1678 do
  advance((tick-1)%cycle<3 and {A=true} or nil)
  if rb(roam+18)==1 and rd(roam+8)~=0 then
   assert(hex(rd(id))==trainer and rb(party-4)==count,""DESYNC"")
   return ""AT ""..before.."" ""..indoors.."" ""..anchor.."" ""..start.."" ""..tick.."" ""..raw(roam,20)
  end
 end
 return ""NONE""
end

-- A dense field may advance ten or more RNG calls in one input frame.
-- Use measured, in-place turns from an earlier checkpoint. A replacement
-- route can enter the interaction only on the EXACT selected full seed.
-- At Aspertia's lookout, NPCs get a short interval between Bianca's
-- dialogue and the starter picker. Project it on the real idle timeline
-- and press A earlier. Replay the actual dialogue and still verify the
-- received Pokemon. Never cache an interaction as a field checkpoint.
local function starterWindow5(op)
 local need,owner=op:match(""^START (%d+) (%x+)$"")
 local goal=tonumber(need)
 assert(goal and owner and #owner==8,""DESYNC"")
 if bw or not origin or birds or storm or goal<1 then return ""NONE"" end
 clearBranch();active=true;speed(true);check()
 local base=math.max(0,goal-20)
 local n=restore(base)
 local fp=id+0x1CA4C
 if hex(rd(id))~=owner or rb(party-4)~=0 or rw(fp)~=427 then return ""NONE"" end
 if n<base then
  local ok,e=pcall(approach,base,0,n,false,true,false)
  if not ok then
   n=tonumber(tostring(e):match(""OVER@(%d+)""))
   if not n then error(e) end
  else n=base end
 end
 if n>=goal then return ""NONE"" end
 local previous,t,still=rd(rng),0,0
 local loc,ix=raw(fp,16)..rw(fp+24),rd(mt+2496)
 local steps={{t=0,n=n}}
 while n<goal or n==goal and still<12 do
  if t%16==0 then check() end
  if t%120==0 then put(""beat"",""WAIT ""..n.."" / ""..goal..""   ""..t) end
  frame();t=t+1;still=still+1
  if previous~=rd(rng) then
   local b=n
   repeat previous=nextlow(previous);n=n+1 until previous==rd(rng) or n-b>=2048
   assert(previous==rd(rng),""DESYNC"")
   steps[#steps+1]={t=t,n=n}
   if n<=goal and (t>=80 or goal-n<=3) then remember(n) end
   still=0
  end
  if still>=1300 then return ""NONE"" end
 end
 if raw(fp,16)..rw(fp+24)~=loc or rd(mt+2496)~=ix or rb(party-4)~=0 or hex(rd(id))~=owner then return ""NONE"" end
 local reach=steps[#steps-(n>goal and 1 or 0)]
 if not reach or reach.n~=goal then return ""NONE"" end
 -- Center the input in the measured interval. Timeline and phase are in
 -- video frames. Both the effective start and the result use RNG calls.
 local lead=14
 local desired=reach.t+math.min(6,math.floor((t-reach.t)/2))-lead
 if desired<0 then return ""NONE"" end
 for k=#steps,1,-1 do
  local at=steps[k]
  if at.t<=desired then return ""WINDOW ""..at.n.."" ""..(desired-at.t) end
 end
 return ""NONE""
end

-- A single, proved landing tile. Only used after a skipped bite on a
-- fishing bank. Do not cross a map boundary or retain a speculative path.
local function shoreTurns5(op)
 local g,b,key,owner,mask=op:match(""^SHORE (%d+) (%d+) (%x+) (%x+) ([01]+)$"")
 local goal,head=tonumber(g),tonumber(b)
 assert(goal and head and goal-head>=8 and goal-head<=64 and #mask==goal-head and #key==16 and #owner==8,""DESYNC"")
 clearBranch();active=true;speed(true);check()
 if bw or not origin or birds or storm or idleWater then return ""NONE"" end
 local n=restore(head)
 if goal-n>260 then return ""NONE"" end
 if n<head then
  local ok,err=pcall(approach,head,0,n,false,true,false)
  if ok then n=head else
   local over=tonumber(tostring(err):match(""OVER@(%d+)""))
   if over then n=over
   elseif tostring(err):find(""STILL"",1,true) then return ""NONE""
   else error(err,0) end
  end
 end
 if n>goal-8 or rodShortcuts()~=1 or hex(rd(id))~=owner then return ""NONE"" end
 local fp=id+0x1CA4C
 local tile,pose,map=raw(fp,16),rw(fp+24),rw(fp)
 local oldX,oldY=rw(fp+6),rw(fp+14)
 if pose%16384~=0 or rw(fp+4)~=32768 or rw(fp+12)~=32768 then return ""NONE"" end
 local dir=pose/16384
 local names={""up"",""left"",""down"",""right""}
 local dx,dy=({0,-1,0,1})[dir+1],({-1,0,1,0})[dir+1]
 local forward,turn,back=names[dir+1],names[(dir+3)%4+1],names[(dir+2)%4+1]
 local player,count,slot,trainer=rd(id),rb(party-4),rd(mt+2496),rd(foe)
 if count<1 or count>6 then return ""NONE"" end
 local function here()
  if rw(fp)~=map or rd(id)~=player or rb(party-4)~=count or rd(mt+2496)~=slot or rd(foe)~=trainer then return -1 end
  local x,y=rw(fp+6)-oldX,rw(fp+14)-oldY
  if x*dy~=y*dx then return -1 end
  return x*dx+y*dy
 end
 local low,t=rd(rng),0
 local function update(btn,stay)
  if t%16==0 then check() end
  if t%112==0 then put(""beat"",""CAST ""..n.."" / ""..goal) end
  t=t+1
  frame(btn and {[btn]=true} or {})
  local cell,v=here(),rd(rng)
  if cell<0 or cell>2 or (stay and cell~=stay) then return false end
  while low~=v and n<=goal do low=nextlow(low);n=n+1 end
  return n<=goal
 end
 local function go(btn,duration,press,stay)
  for i=1,duration do if not update(i<=press and btn or nil,stay) then return false end end
  return true
 end
 local function home()
  return here()==0 and raw(fp,16)==tile and rw(fp+24)==pose
 end
 local function retain()
  if n~=goal or seed()~=key or not home() then return false end
  check()
  plainPath=marks;marks={};branchFloor=n;remember(n)
  return true
 end
 local function save()
  local s=savestate.create()
  savestate.save(s)
  return {s=s,n=n,key=seed()}
 end
 local function loadPoint(a)
  check();savestate.load(a.s);n=a.n;low=rd(rng)
  assert(seed()==a.key,""DESYNC"")
 end
 local first=save()
 local function align()
  -- A real rod encounter at this spot proved that water was in front.
  -- Stop pressing A on the very first water tile. No direction is held
  -- through the dialog or while turning.
  for i=1,610 do
   if not update(i%12<3 and ""A"" or nil) then return ""GAP"" end
   if here()==2 then break end
  end
  if here()~=2 then return ""BLOCKED"" end
  local water=save()
  local function ride(times,settle)
   loadPoint(water)
   if not go(nil,15,0,2) then return false end
   for i=1,times do
    if not go(i%2==1 and turn or forward,10,2,2) then return false end
   end
   for j=1,100 do
    if not update(back) then return false end
    if here()==0 then break end
   end
   if here()~=0 or not go(nil,settle or 12,0,0) or not go(forward,8,3,0) or not home() then return false end
   local at=n
   for j=1,210 do
    if n==goal then break end
    if not update(nil,0) then return false,at end
   end
   return retain(),at
  end
  local tested={}
  local near,deficit
  local function attempt(countTurns)
   if countTurns<1 or countTurns>8 or tested[countTurns] then return false end
   tested[countTurns]=true
   local ok,at=ride(countTurns)
   if not ok and at and at<goal and (not deficit or goal-at<deficit) then
    near,deficit=countTurns,goal-at
   end
   return ok,at
  end
  local ok,seen=attempt(2)
  if ok or seen and attempt(2+goal-seen) then return ""OK"" end
  for _,k in ipairs({1,3,4,5,6,7,8}) do
   if attempt(k) then return ""OK"" end
  end
  -- Adjust only the idle interval after stepping onto land. Keep the completed
  -- shore turn so that Y is accepted on the selected draw.
  if near and near+deficit<=8 and deficit<=3 then
   if ride(near+deficit,8) then return ""OK"" end
  end
  return ""GAP""
 end
 local result=align()
 if result==""OK"" then return ""BRANCH ""..first.n.."" ""..goal end
 loadPoint(first)
 if result==""BLOCKED"" or not home() then return ""NONE"" end
 -- If two events share a tick, try one verified empty cast from the
 -- first reachable gate. It must leave the IV stream unchanged.
 for i=1,180 do
  if goal-n<10 then return ""NONE"" end
  if mask:sub(n-head+1,n-head+1)==""1"" then
   local expected=nextlow(nextlow(low))
   local ok,why=pcall(cast,true)
   if not ok then
    if tostring(why):find(""ROD_MENU"",1,true) or tostring(why):find(""EMPTY_FISH"",1,true) then return ""NONE"" end
    error(why,0)
   end
   if not home() or rd(rng)~=expected or not go(""B"",12,3,0) or not home() then return ""NONE"" end
   if align()==""OK"" then return ""BRANCH ""..first.n.."" ""..goal end
   break
  end
  if not update(nil,0) or not home() then return ""NONE"" end
 end
 loadPoint(first)
 return ""NONE""
end

local function precision5(op)
 if op:sub(1,6)==""SHORE "" then return shoreTurns5(op) end
 if op:sub(1,5)==""RAIN "" then return rainWindow5(op) end
 if op:sub(1,6)==""START "" then return starterWindow5(op) end
 if op:sub(1,5)==""BANK "" then
  -- Only cache the just-measured STILL result for this particular anchor
  -- and an actual dry cast. SNAP and RETURN5 own this flag's lifetime.
  if not origin or birds or storm or not missedCast or missedCast.seed~=origin then return ""NONE"" end
  check();restore(0)
  if op:sub(6)~=hex(rd(id)) or seed()~=origin then return ""NONE"" end
  idleWater=true
  return ""BANK""
 end
 local g0,index,key,owner=op:match(""^(%d+) (%d+) (%x+) (%x+)$"")
 local goal,i=tonumber(g0),tonumber(index)
 assert(goal and #key==16 and #owner==8,""DESYNC"")
 clearBranch();active=true;speed(true);check()
 if not origin or birds or storm or goal<8 then return ""NONE"" end
 -- The first route shifts the NPC phase about eighty draws before the
 -- event. For a shorter wait, use only local checkpoints and the last
 -- few released turns. Never repeat a long walk from the initial save.
 local paths={{80,2,17},{28,3,12},{64,4,17},{40,2,12},{80,3,17},{16,2,11},{112,4,12},{64,3,12}}
 local mode=paths[i]
 if not mode or (i>1 and mode[1]>goal) then return ""NONE"" end
 local before=math.max(0,goal-mode[1])
 local base=restore(before)
 if goal-base>260 then return ""NONE"" end
 if base<before then
  local ok,err=pcall(approach,before,0,base,false,true,false)
  if ok then base=before
  else
   base=tonumber(tostring(err):match(""OVER@(%d+)""))
   if not base then error(err) end
  end
 end
 if base>=goal then return ""NONE"" end
 local pos=id+(bw and 0x1A94C or 0x1CA4C)
 local tile,angle,slot,count=raw(pos,16),rw(pos+24),rd(mt+2496),rb(party-4)
 local function safe()
  return hex(rd(id))==owner and rd(mt+2496)==slot and rb(party-4)==count and raw(pos,16)==tile
 end
 if not safe() or angle%16384~=0 or rw(pos+4)~=32768 or rw(pos+12)~=32768 then return ""NONE"" end
 if not marks.fixed or marks.fixed.goal~=goal then
  local s=marks.fixed and marks.fixed.state or savestate.create()
  savestate.save(s)
  marks.fixed={state=s,n=base,seed=seed(),goal=goal}
 end
 local directions={""up"",""left"",""down"",""right""}
 local prev=rd(rng)
 local n=base
 local function tick(btn)
  frame(btn)
  local v=rd(rng)
  if v~=prev then
   local last=n
   repeat prev=nextlow(prev);n=n+1 until prev==v or n-last>=2048
   assert(prev==v,""DESYNC"")
  end
  return n<=goal
 end
 for turn=1,mode[2] do
  check()
  local wanted=(angle+(turn==mode[2] and 0 or turn*16384))%65536
  local k=directions[1+wanted/16384]
  for t=1,mode[3] do
   if not tick(t<=2 and {[k]=true} or {}) then return ""GAP"" end
  end
  if not safe() or rw(pos+24)~=wanted then return ""NONE"" end
 end
 -- Cache nothing from a miss. Waiting here cannot overwrite any of the
 -- original nearby marks or take us to the next target on the list.
 local wait=0
 while n<goal and wait<720 do
  if wait%16==0 then check() end
  if not tick() then return ""GAP"" end
  wait=wait+1
 end
 if n<goal then return ""SLOW"" end
 if not safe() or rw(pos+24)~=angle or seed()~=key then return ""NONE"" end
 check()
 plainPath=marks;marks={};branchFloor=n
 remember(n)
 return ""BRANCH ""..base.."" ""..n
end

-- A dry cast can shift two RNG draws without moving the IV cursor.
-- The original helper waits 148 video frames after the text. On a busy
-- river bank that is already beyond the selected target. Use a verified
-- chain, or one earlier dry cast followed by measured passive draws.
local function precisionRod5(op)
 local kind,at,head,key,trainer,casts=op:match(""^(%u+) (%d+) (%d+) (%x+) (%x+) (%d+)$"")
 local n,b,m=tonumber(at),tonumber(head),tonumber(casts)
 assert(kind==""ROD"" and n and b and m and m>=1 and m<=4 and b+2*m<=n and n-b<=48 and #key==16 and #trainer==8,""DESYNC"")
 clearBranch();active=true;speed(true);check()
 if birds or storm or idleWater then return ""NONE"" end
 local base=restore(b)
 if n-base>260 then return ""NONE"" end
 if base<b then
  local ok,err=pcall(approach,b,0,base,false,true,false)
  if not ok then
   local after=tostring(err):match(""OVER@(%d+)"")
   if after then return ""NEXT ""..after end
   if tostring(err):find(""STILL"",1,true) then return ""STATIC"" end
   error(err)
  end
 end
 local fp=id+(bw and 0x1A94C or 0x1CA4C)
 local loc=raw(fp,16)..rw(fp+24)
 local mt0,party0=rd(mt+2496),rb(party-4)
 local function ready()
  return hex(rd(id))==trainer and rd(mt+2496)==mt0 and rb(party-4)==party0 and raw(fp,16)..rw(fp+24)==loc
 end
 if not ready() then return ""NONE"" end
 local last=b+2*m
 for draw=b,last-2,2 do
  check()
  put(""beat"",""CAST ""..draw.."" / ""..n)
  local expect=nextlow(nextlow(rd(rng)))
  local ok,err=pcall(cast,true)
  if not ok then
   if tostring(err):find(""EMPTY_FISH"",1,true) or tostring(err):find(""ROD_MENU"",1,true) then return ""EARLY"" end
   error(err)
  end
  if not ready() or rd(rng)~=expect then return ""MOVED"" end
  -- Use B only on the verified result text. No long wait or second B.
  local finish=draw+2==last
  local elapsed=draw+2
  local limit=finish and last<n and 720 or 12
  for f=1,limit do
   if f%16==1 then check() end
   frame(f<=3 and {B=true} or {})
   if rd(rng)~=expect then
    if not finish then return ""GAP"" end
    repeat expect=nextlow(expect);elapsed=elapsed+1 until expect==rd(rng) or elapsed>n
   end
   if elapsed>n then return ""GAP"" end
   if finish and elapsed==n and f>=(last<n and 7 or 12) then break end
  end
  if not ready() then return ""MOVED"" end
  if finish and elapsed~=n then return ""SLOW"" end
 end
 if seed()~=key then return ""MOVED"" end
 check()
 plainPath=marks;marks={};branchFloor=n;remember(n)
 return ""BRANCH ""..b.."" ""..n
end
";
}
