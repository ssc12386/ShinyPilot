-- Session-specific, read-only DS inspection. Work is serialized at frame boundaries.
local root = [==[__ROOT__/]==]
local test = __TEST__
local frameClock = __FRAMECLOCK__
local g = __GAME__
local rd = memory.readdword
local function hex(x) return string.format("%08X",x%4294967296) end
local function state()
 if test then return tostring(rd(0x02001000)).." "..memory.readword(0x02001004) end
 local p=rd(g.save)
 if p<0x02000000 or p>0x023EC000 or p%4~=0 then error("NOT_READY") end
 local count=memory.readbyte(p+g.count)
 local lang=memory.readbyte(p+g.id+9)
 local index=rd(g.idx)
 local ids=rd(p+g.id)
 if count>6 or (lang<1 or lang>8) or index>624 or (ids==0 and count==0) then error("NOT_READY") end
 local mt={}
 local has=false
 for i=0,623 do
  local v=rd(g.rng+4+i*4)
  mt[i+1]=hex(v)
  if v~=0 then has=true end
 end
 if not has then error("NOT_READY") end
 return table.concat({ids%65536,math.floor((ids%4294967296)/65536),count,hex(rd(g.rng)),index,rd(g.delay),memory.readword(p+g.map),table.concat(mt)}," ")
end

local job, failure, checkpoint, lab
local resumeScent, snapshotFrame
local view, nextView, currentSpeed = nil,0,"normal"
local function setSpeed(mode)
 currentSpeed=mode
 emu.speedmode(mode)
end
local function sendView()
 if not view:write(gui.gdscreenshot()) or not view:flush() then view:close();view=nil end
end
-- Maximum speed suppresses video rendering in DeSmuME. Render the next
-- scheduled frame unthrottled, then return to fast execution. Never insert
-- an extra frame: each input and RNG check still runs at the same boundary.
local function advanceFrame()
 if not view or os.clock()<nextView then emu.frameadvance();return end
 local fast=currentSpeed=="maximum"
 nextView=os.clock()+(fast and (job and job.fastPage and not job.input and 0.10 or 0.05) or 0.033)
 if fast then emu.speedmode("nothrottle") end
 emu.frameadvance()
 if fast then emu.speedmode("maximum") end
 if not pcall(sendView) then view=nil end
end
local function release()
 joypad.set({})
 stylus.set({x=0,y=0,touch=false})
 setSpeed("normal")
end
local function undo(reason)
 if job then savestate.load(7) end
 job=nil
 failure=reason
 os.remove(root.."stop-hunt")
 release()
end
local function party()
 local p=rd(g.obj)
 if p>=0x02000000 and p<=0x023F2000 and p%4==0 then
  return memory.readbyte(p+g.party-4),p+g.party
 end
end
local function rawmon(address)
 local bytes={}
 for i=0,135 do bytes[i+1]=string.format("%02X",memory.readbyte(address+i)) end
 return table.concat(bytes)
end
local function starter()
 local s=state()
 local _,_,count,_,_,_,map=s:match("^(%d+) (%d+) (%d+) (%x+) (%d+) (%d+) (%d+) ")
 if count~="0" or tonumber(map)~=(g.hg and 61 or g.dp and 311 or 342) or party()~=0 then error("STARTER_POSITION") end
 if rd(g.rng)==0 or (rd(g.rng)==rd(g.rng+4) and not g.hg) then error("NOT_READY") end
 return s
end
local function nextseed(seed)
 -- Split the multiply so the 32-bit result is exact in Lua 5.1 doubles.
 return ((seed%65536)*1103515245 + (math.floor(seed/65536)*20077%65536)*65536 + 24691)%4294967296
end

local function clock()
 local base=0x023FFDE8
 local function v(i) return memory.readbyte(base+i) end
 return string.format("%02X%02X%02X%02X%02X%02X",v(0),v(1),v(2),v(4)%64,v(5),v(6))
end
local function screenshot(name)
 local img=gui.gdscreenshot()
 local f=assert(io.open(root..name,"wb"))
 f:write(img);f:close()
end
local function data()
 local p=rd(g.save)
 if p<0x02000000 or p>0x023EC000 or p%4~=0 then error("NOT_READY") end
 return p
end
local function ids()
 return hex(rd(data()+g.id))
end
-- Some menus use the same arena as the battle party. Only accept a
-- complete PK4 record after the game has finished repurposing the buffer.
local function validRecord(addr)
 local flags=memory.readword(addr+4)
 local checksum=memory.readword(addr+6)
 if flags>3 or (rd(addr)==0 and checksum==0) then return false end
 local key,sum=checksum,0
 for i=8,134,2 do
  local word=memory.readword(addr+i)
  if flags<2 then
   key=nextseed(key)
   word=bit.bxor(word,math.floor(key/65536))
  end
  sum=sum+word
 end
 return sum%65536==checksum
end
local function parkInfo(p)
 local pos=p+g.map
 local col=math.floor(memory.readword(pos+8)/32)-1
 local row=math.floor(memory.readword(pos+12)/32)-1
 local active=bit.band(memory.readbyte(p+0x1200),128)~=0
 local balls=memory.readword(p+0x12bc)
 if not active or balls<1 or balls>30 or col<0 or col>2 or row<0 or row>1 then error("PARK_ENTRY") end
 local base=p+0xc14c
 local group=math.floor(memory.readbyte(base+0x5f9)/64)
 if group>1 then error("PARK_ENTRY") end
 local layout=base+744*group
 local here=layout+(row*3+col)*122
 local area=memory.readbyte(here)
 local count=memory.readbyte(here+1)
 if area>11 or count>30 then error("PARK_ENTRY") end
 local blocks={0,0,0,0}
 for i=0,count-1 do
  local id=memory.readbyte(here+2+4*i)
  if id>23 then error("PARK_ENTRY") end
  if id<12 then
   local t=1+math.floor(id/3)
   blocks[t]=blocks[t]+1
  end
 end
 return "PARK "..area.." "..memory.readbyte(layout+732+area).." "..table.concat(blocks," ")
end
local function snap(kind)
 if kind=="Id" then
  local s="ID "..rd(g.delay)
  savestate.save(7)
  return s.."|"..clock()
 end
 local wild=kind=="Grass" or kind=="Surf"
 local checkParty=wild or kind=="Fixed" or kind=="Gift" or kind=="Roamer" or kind:sub(-3)=="Rod"
 if checkParty or (kind=="Egg" and g.hg) then
  -- A field update can temporarily unseal a party member. Wait for a
  -- complete record and only then capture both the seed and the snapshot.
  for attempt=0,48 do
   local n,addr=party()
   local valid=n and n>=(wild and 1 or 0) and n<=6
   if valid then
    for i=0,n-1 do
     if not validRecord(addr+236*i) then valid=false;break end
    end
   end
   if valid then break end
   if attempt==48 then error("NOT_READY") end
   joypad.set({});advanceFrame()
  end
 end
 local s=kind=="Starter" and starter() or state()
 local p=data()
 local count,ptr=party()
 if count~=memory.readbyte(p+g.count) then error("NOT_READY") end
 if kind:sub(-3)=="Rod" then
  local registered=memory.readword(p+(g.hg and 0xdec or g.dp and 0xfa8 or 0xdb4))
  if registered~=({OldRod=445,GoodRod=446,SuperRod=447})[kind] then error("WRONG_ROD") end
 end
 local extra={s,clock(),count>0 and rawmon(ptr) or "-"}
 -- Keep team order, including eggs. Never change the lead or rearrange the save.
 local function reserves()
  local rows={}
  for i=1,count-1 do rows[i]=rawmon(ptr+236*i) end
  return table.concat(rows,",")
 end
 if checkParty and count>=2 then
  extra[4]=reserves()
  extra[5]=(rd(p+g.chatter)==1) and "1" or "0"
 end
 if kind=="Gift" and g.hg and g.code:sub(-1)=="J" and memory.readword(p+g.map)==158 then
  local q=p+g.map
  local mask=memory.readbyte(p+0x10+0x10c4+0x2b)
  local bits=""
  for i=1,3 do bits=bits..(bit.band(mask,2^i)~=0 and "1" or "0") end
  extra[#extra+1]=memory.readword(q+8)==12 and memory.readword(q+12)==12 and bits or "SPOT"
 end
 if kind=="Delivery" then
  -- DP general data starts at +0x214. Eleven slot markers follow
  -- the flag array at 0xa6d0+0x100. Only the first eight slots are PGT.
  local markers=g.dp and p+0xa9e4
  local area=markers and markers+44 or p+(g.hg and 0x9e4c or 0xb5d4)
  local n,first,mon=0,0,false
  for i=0,7 do
   local card=area+260*i
   local kindId=memory.readword(card)
   -- Deleted slots can still contain the old card payload.
   if markers and rd(markers+4*i)%4294967296~=0xedb88320 then kindId=0 end
   if kindId~=0 then
    n=n+1
    if n==1 then first=card end
    if kindId==1 or kindId==2 or kindId==7 or kindId==13 then mon=true end
   end
  end
  if n==0 then extra[4]="-"
  elseif not mon then extra[4]="OTHER"
  elseif n==1 and memory.readword(first)==7 then extra[4]="RANGER"
  elseif n==1 and memory.readword(first)==1 then extra[4]=rawmon(first+8)
  else extra[4]="?" end
 end
 if kind=="Egg" then
  extra[4]=rawmon(p+g.daycare)
  extra[5]=rawmon(p+g.daycare+236)
  extra[6]=hex(rd(p+g.daycare+472))
  if g.hg then
   extra[7]=count>=2 and rd(p+g.chatter)==1 and reserves() or "-"
   local q=p+g.map
   if memory.readword(q)==38 and memory.readword(q+8)==366 and memory.readword(q+12)==412
       and rd(p+g.daycare+468)%256<=250 then extra[8]="FOLLOW" end
  end
 end
 if g.hg and kind=="Grass" then
  local m=memory.readword(p+g.map)
  if m==315 or m==490 or m==491 or m==492 then
   extra[#extra+1]="ALPH "..bit.band(bit.rshift(memory.readword(p+0x10d4+0x12e),7),15)
  end
 end
 if g.hg and memory.readword(p+g.map)==357 and (kind=="Grass" or kind=="Surf" or kind:sub(-3)=="Rod") then
  extra[#extra+1]=parkInfo(p)
 end
 if kind=="Grass" and not g.hg and not g.dp then
  local area=memory.readword(p+g.map)
  if area>=504 and area<=509 then
   local active=bit.band(memory.readbyte(p+0x112c),128)~=0
   if hex(rd(p+0x133c))~="BEEFCAFE" then error("NOT_READY") end
   local balls=memory.readword(p+0x132c)
   if not active or balls==0 or balls>30 then error("MARSH_ENTRY") end
   extra[#extra+1]="MARSH "..(active and "1" or "0").." "..memory.readbyte(p+0x1655).." "..hex(rd(p+0x7f38))
  end
 end
 savestate.save(7)
 return table.concat(extra,"|")
end
local function enemy()
 local ptr=rd(g.obj)
 if ptr>=0x02000000 and ptr<=0x023A7000 then
  local addr=ptr+g.enemy
  if validRecord(addr) then return rawmon(addr) end
 end
end
-- Only changed records in known roamer slots qualify as a release.
local function roamers()
 local ptr=data()+(g.hg and 0x68c4 or g.dp and 0x75b4 or 0x8008)
 local set={}
 for i=0,(g.hg and 3 or g.dp and 2 or 5) do
  local q=ptr+i*20
  local species=memory.readword(q+12)
  if memory.readbyte(q+18)==1 and species>=1 and species<=493 then
   local raw={}
   for b=0,19 do raw[b+1]=string.format("%02X",memory.readbyte(q+b)) end
   set[i]=table.concat({species,hex(rd(q+8)),hex(rd(q+4)),memory.readbyte(q+16),table.concat(raw)}," ")
  end
 end
 return set
end
-- Only send the next pair when the Easy Chat editor is visible.
local function enterWords(j,t,keys)
 local a=j.words
 if a.finished then keys.A=t%14<3;return end
 if t==0 then setSpeed("nothrottle") end
 if not a.start then
  if t%4==0 then
   local img=gui.gdscreenshot()
   local function yellow(x,y)
    local k=13+4*(y*256+x)
    local r,g0,b=img:byte(k,k+2)
    return r>230 and g0>165 and g0<225 and b<100
   end
   if yellow(37,38) and yellow(120,95) and yellow(220,62) then a.start=t end
  end
  if not a.start then keys.A=t%16<3;return end
 end
 local k=t-a.start
 local action=a[a.step]
 if k>=86 then
  if action then
   if k<90 then stylus.set({x=action[1],y=action[2],touch=true})
   else stylus.set({x=0,y=0,touch=false}) end
   if k>=150 then a.start=t-85;a.step=a.step+1 end
  else
   keys.A=k<90
   if k>=215 then
    if a.round==2 then a.finished=true;setSpeed("maximum")
    else a.round=2;a.step=a.step+1;a.start=nil end
   end
  end
 end
end
local function phrase(code)
 local a={step=1,round=1}
 local function touch(x,y) a[#a+1]={x,y} end
 for i=0,3 do
  local button=tonumber(code:sub(1+i*4,4+i*4),16)
  local group,index=math.floor(button/256),button%256
  local count=({[4]=138,[5]=38,[6]=38,[8]=104,[9]=47})[group]
  if not count or index>=count then error("PHRASE") end
  touch(i%2==0 and 64 or 175,23)
  touch(46+80*(group%3),64+24*math.floor(group/3))
  local page=math.floor(index/10)
  for k=1,page do touch(240,142) end
  local top=math.min(page*5,math.ceil(count/2)-5)
  touch(index%2==0 and 54 or 165,55+24*(math.floor(index/2)-top))
  if i%2==1 then touch(222,120);a[#a+1]=false end
 end
 return a
end
local function result(j)
 if j.kind=="Id" then
  local ok,v=pcall(ids)
  if not j.idseed and rd(g.rng+4)~=j.initialMt then j.idseed=hex(rd(g.rng));if frameClock then j.idFrame=emu.framecount() end end
  if ok and v~="00000000" and v~=j.oldid and j.idseed then return v.." "..j.idseed..(j.idFrame and " "..j.idFrame or "") end
 elseif j.kind=="Roamer" then
  local now=roamers()
  for i=0,5 do
   local value=now[i]
   if value and not j.beforeRoam[i] and (j.species==0 or tonumber(value:match("^%d+"))==j.species) then return value end
  end
 elseif j.kind=="Generate" then
  local v=rd(data()+g.daycare+472)
  if v~=0 then return hex(v) end
 elseif j.battle then
  if j.rod and (not j.hook or j.input<j.hook+320) then return end
  local e=enemy()
  if e and e~=j.prevEnemy and j.input>15 then return e end
 else
  local count,address=party()
  if count==j.original+1 and validRecord(address+236*j.original) then return rawmon(address+236*j.original) end
 end
end
local function tap(t,start)
 return t>=start and t<start+4
end
-- Never touch the user's slots. This temporary state is only for repeating
-- a long advance, and is invalidated by stop, success, or another run.
local function locationKey(p)
 local q=p+g.map
 return table.concat({memory.readword(q),memory.readword(q+8),memory.readword(q+12),memory.readbyte(q+16),memory.readbyte(p+g.count)},",")
end
local function keepPosition(j)
 local m=savestate.create()
 savestate.save(m)
 return {state=m,token=j.token,phone=j.phone,advance=j.advance,seed=j.seed,origin=j.origin,trainer=j.trainer,kind=j.kind,species=j.species}
end
-- Keep the last few released-input boundaries, not an emulator slot.
-- Sample in DS time: a gap between two draws can last many video frames.
local function fieldPoint(j,force,atCast)
 if not j.scene or (j.advance==0 and not (j.walk and force)) or (j.advance>=j.goal and not atCast) or j.castAt or j.input then return end
 local old=checkpoint
 -- A fast NPC can consume the last few draws inside one sampling
 -- interval. Save an additional safe boundary on crossing each threshold.
 local gap=j.goal-j.advance
 local crossed=old and ((gap<=32 and j.goal-old.advance>32) or
    (gap<=12 and j.goal-old.advance>12) or (gap<=5 and j.goal-old.advance>5))
 -- A quiet field can take longer than the sampling interval on
 -- every draw. Keep one neutral boundary per 32 / 12 / 5 / 1 band
 -- instead of evicting every earlier point during that last wait.
 if j.kind=="Fixed" and old and gap<=32 then
  if gap==1 and old.advance<j.advance then crossed=true end
  if not crossed and j.goal-old.advance<=32 then return end
 end
 if old and (old.advance>=j.advance or not atCast and not crossed and j.frames-old.at<(force and 45 or 150)) then return end
 if not force and j.goal-j.advance>160 and (not old and j.advance<128 or old and j.advance-old.advance<256)
    and not (j.walk and (not old or j.frames-old.at>=480)) then return end
 if ids()~=j.trainer then return end
 local site=locationKey(data())
 if not j.walk and j.site~=site then return end
 if j.walk and not force and (j.frames-j.last<5 or j.turnBase and j.advance-j.turnBase>2) then return end
 local ok,c=pcall(keepPosition,j)
 if not ok then return end
 c.site=site;c.at=j.frames;c.quiet=j.frames-j.last;c.idleDraws=j.idleDraws;c.atCast=atCast
 c.frame=frameClock and emu.framecount();c.delay=rd(g.delay)
 c.prevEnemy=j.prevEnemy;c.original=j.original
 c.previous=old
 if old and old.previous and old.previous.previous then
  -- Keep one point far enough back for an empty cast when the NPC
  -- sequence skips the last draw. Still retain at most four states.
  local tail=old.previous.previous
  if j.rod and tail.advance>j.goal-20 and tail.previous then old.previous.previous=tail.previous
  else tail.previous=nil end
 end
 checkpoint=c
end
local function nearGoal(j)
 if j.scene then fieldPoint(j,false);return end
 if not j.token or j.eggRun or j.advance<=0 or j.advance>=j.goal then return end
 local summary=j.wildChat or j.chat
 if not summary and not j.phone then return end
 -- Sample four independent released inputs. In the party menu, never save
 -- mid-scroll or while hunting for a missing cry. For a call the caller
 -- invokes this function only after the entire dialogue has closed.
 local remaining=j.goal-j.advance
 if remaining>(j.callRun and 24 or 48) then return end
 if summary and (not j.cursor or j.tabAt or j.scan or j.frames~=j.nextSwitch) then return end
 local old=checkpoint
 local tier=remaining<=1 and 1 or remaining<=5 and 5 or remaining<=(j.callRun and 10 or 16) and 16 or 48
 if old and (old.token~=j.token or old.advance>=j.advance or old.tier and old.tier<=tier) then return end
 if ids()~=j.trainer or party()~=j.original then return end
 local ok,c=pcall(keepPosition,j)
 if not ok then return end
 c.tier=tier;c.site=locationKey(data());c.original=j.original;c.prevEnemy=j.prevEnemy
 c.frame=frameClock and emu.framecount();c.delay=rd(g.delay)
 if summary then
  c.cursor=j.cursor;c.lower=j.lower;c.birdSlot=j.birdSlot
  c.single=j.single;c.spacing=j.spacing;c.regular=j.regular;c.fastPage=j.fastPage
  c.alternate=j.alternate;c.lastHit=j.lastHit;c.streak=j.streak;c.pending=j.pending
 end
 c.previous=old
 if old and old.previous and old.previous.previous then old.previous.previous.previous=nil end
 checkpoint=c
end
-- Generation advances MT by coin flips or calls. Save exactly after the
-- last one and before the first step. A different parent state or target
-- must never reuse this point.
local function beforeEggWalk(j)
 if checkpoint or not j.eggRun or j.advance==0 or j.advance~=j.goal then return end
 if rd(data()+g.daycare+472)~=0 or ids()~=j.trainer then return end
 local ok,c=pcall(keepPosition,j)
 if not ok then return end
 c.egg=j.wantedEgg;c.mt=state();c.phone=j.sourcePhone
 c.seed=rd(g.rng)%4294967296;c.site=locationKey(data())
 c.original=j.original;c.delay=rd(g.delay);c.frame=frameClock and emu.framecount()
 checkpoint=c
end
local function restorePosition(c)
 savestate.load(c.state)
 if c.egg and (state()~=c.mt or rd(data()+g.daycare+472)~=0) then return false end
 return rd(g.rng)%4294967296==c.seed and ids()==c.trainer and
  (not c.site or (locationKey(data())==c.site and party()==c.original and rd(g.delay)==c.delay and (not c.frame or emu.framecount()==c.frame)))
end
-- A turn can start a random encounter. In mixed phone mode retain one
-- private in-memory point before the turn, replay to the last safe count
-- and substitute a call. The original slot 7 is never replaced.
local function keepWalk(j)
 local m=j.walkPoint and j.walkPoint.state or savestate.create()
 savestate.save(m)
 j.walkPoint={state=m,seed=j.seed,advance=j.advance,frames=j.frames,last=j.last,trainer=j.trainer}
end
local function retryWalk(j)
 local c=j.walkPoint
 if not c or not j.turnStart or c.advance>j.turnStart or j.avoid or j.dialAt then return false end
 local target=j.turnStart
 if not restorePosition(c) then undo("SEED_CHANGED");return true end
 j.seed=c.seed;j.advance=c.advance;j.frames=c.frames;j.last=c.last
 j.turnStart=nil;j.avoid=target
 j.detours=j.detours+1
 j.fine=nil;setSpeed("maximum");joypad.set({});stylus.set({x=0,y=0,touch=false})
 return true
end
local walkOffsets={0,7,14,22,32,45,60,78,97,118}
-- The Sinjoh confirmation box stops field progress. A Continue made at
-- the exact entrance can still be replayed after walking there manually.
local function savedPedestal(loc)
 if loc=="522,16,9,0,1" then return 487 end
 if loc=="522,12,16,0,1" then return 483 end
 if loc=="522,20,16,0,1" then return 484 end
end
local function altarScreen()
 local image=gui.gdscreenshot()
 local function at(x,y,r,g,b)
  local i=13+4*(x+y*256)
  local a,c,d=image:byte(i,i+2)
  return a and math.abs(a-r)<=9 and math.abs(c-g)<=9 and math.abs(d-b)<=9
 end
 -- The Yes border must be red. A grey first row means No is highlighted.
 if at(80,244,219,56,65) and at(228,282,219,56,65) and at(3,259,219,56,65)
  and at(251,259,219,56,65) and at(80,251,251,251,251) and at(80,268,170,170,170)
  and at(80,302,251,251,251) and at(80,318,170,170,170) and at(3,302,65,65,65)
  and at(251,302,65,65,65) then return "YES" end
 if at(12,202,24,130,65) and at(80,202,24,130,65) and at(80,244,24,203,113)
  and at(12,262,24,203,113) and at(153,319,24,203,113) then return "FIELD" end
 return "OTHER"
end
local function atRing(species)
 local q=data()+g.map
 local x,z=memory.readword(q+8),memory.readword(q+12)
 return memory.readword(q)==522 and ((species==487 and x==16 and z==8)
  or (species==483 and x==12 and z==15) or (species==484 and x==20 and z==15))
end
local function canConfirm(species)
 return atRing(species) and party()==1 and memory.readword(data()+0xdf4+18)==species and altarScreen()=="YES"
end
local function keepDoor()
 if not lab or not g.hg or g.code:sub(-1)~="J" or lab.route or lab.origin then return false end
 local map=memory.readword(data()+g.map)
 if savedPedestal(lab.location) then return map==522 end
 if not lab.location:match("^521,13,8,%d+,1$") then return false end
 return map==521 or map==522
end
-- The empty-party Elm lab and some story scenes have no useful idle draws.
-- Replay the real Continue button at a chosen delay and check the resulting
-- seed before interacting. Slot 7 stays untouched.
-- Keep only the inputs already used by Museum(), bounded to the verified
-- route between the two visits to the same counter.
local function recordMuseum(key)
 local path=lab and lab.recording
 if not path then return end
 if #path>=20000 then lab=nil;return end
 path[#path+1]=key or false
end
local function readyFossil()
 local p=data()
 local active=bit.band(memory.readbyte(p+(g.hg and 0x10d4 or 0x1000)),2)
 return active==0 and memory.readword(p+(g.hg and 0xef2 or 0xf28)) or 0
end
local function sealMuseum()
 if not lab or not lab.recording then return end
 local pending=readyFossil()
 local now=locationKey(data())
 -- The saved warp direction can change after walking through a door.
 -- Check both endpoints, including the returned warp, during replay.
 if pending==0 or ids()~=lab.trainer or now:gsub(",%d+,(%d+)$",",%1")~=lab.location:gsub(",%d+,(%d+)$",",%1") then lab=nil;return end
 lab.origin=lab.location
 lab.location=now
 local value=lab.start
 for used=0,8192 do
  if value==rd(g.rng)%4294967296 then
   lab.route=lab.recording;lab.recording=nil
   -- NPCs can consume a few more or fewer draws after a door.
   -- Leave a small margin to catch the exact same target at the counter.
   lab.total=used+24;lab.pending=pending;return
  end
  value=nextseed(value)
 end
 lab=nil
end
-- A moving visitor can stop the return walk at the corner of the
-- Pewter aisle. Only finish the known last turns when the revival and
-- identifiers already match. Other layouts must go through rollback.
local function alignCounter(j,b)
 if not g.hg or not b.step or b.counter then return false end
 if b.motion and b.motion>0 then
  joypad.set(b.motion>24 and {[b.key]=true} or {})
  b.motion=b.motion-1
  return true
 end
 local p=data()
 if locationKey(p)==lab.location then return false end
 local pos=p+g.map
 if ids()~=j.trainer or party()~=j.original or memory.readword(pos)~=471 or readyFossil()~=j.species then return false end
 local x,z=memory.readword(pos+8),memory.readword(pos+12)
 if (b.turns or 0)>=9 then return false end
 local distance
 if x==21 and z>=8 and z<=10 then b.key="up";distance=z-7
 elseif z==7 and x>=21 and x<26 then b.key="right";distance=26-x
 elseif x==26 and z==7 then b.key="down";distance=1
 else return false end
 b.turns=(b.turns or 0)+1
 b.motion=32+16*(distance-1)
 joypad.set({})
 return true
end
local function revisit(j,b)
 -- Return to the same verified Continue, with a small change to the
 -- first input frame to allow moving visitors to clear the aisle.
 if not b.arrival or (b.revisits or 0)>=2 or b.adjust then return false end
 if not restorePosition(b.arrival) or locationKey(data())~=lab.origin or party()~=j.original then return false end
 b.revisits=(b.revisits or 0)+1
 b.step=1-b.revisits*9;b.motion=nil;b.turns=nil
 b.counter=nil;lab.counter=nil;b.loaded=j.frames-310
 joypad.set({})
 return true
end
local function partySummary(k,slot)
 -- HGSS party screen has two columns. Select the requested slot directly
 -- when lab timing permits exactly one cry, without crossing other summaries.
 stylus.set({x=42,y=75,touch=tap(k,0)})
 joypad.set({right=slot%2==0 and tap(k,178),down=(slot>=3 and tap(k,191)) or (slot>=5 and tap(k,204)),
  A=tap(k,218) or tap(k,278),B=tap(k,460) or tap(k,644) or tap(k,820)})
end
local function cycleSummary(j)
 -- The party may contain up to six recorded Chatot. Travel to the first
 -- adjacent pair once; the number of party members never sets the cadence.
 if not j.cursor then
  j.cursor=j.kind=="Egg" and j.birdSlot or 1
  j.nextSwitch=j.frames;j.summaryStart=j.frames;j.regular=j.spacing
 end
 local idle=j.frames-math.max(j.last,j.summaryStart)
 if idle>400 then undo("NO_ADVANCE");return end
 if j.tabAt then
  -- Changing tabs is worthwhile only on longer runs. Feed a released
  -- input between taps; never count a key press as a cry.
  local t=j.frames-j.tabAt
  if t<22*(g.hg and 2 or 4) then
   joypad.set({right=t%22<3})
   return
  end
  j.tabAt=nil;j.fastPage=true;j.spacing=g.hg and 8 or 6
  j.nextSwitch=j.frames;j.summaryStart=j.frames;j.pending=nil;idle=0
 end
 if j.frames>=j.nextSwitch then
  if j.pending then
   local hit=j.advance==j.pending+1
   j.streak=hit and (j.streak or 0)+1 or 0
   -- A lone Chatot only advances on the way back. Learn that rhythm
   -- from actual switches instead of assuming that a neighbour can sing.
   j.alternate=(j.lastHit~=nil and hit~=j.lastHit) and (j.alternate or 0)+1 or 0
   j.lastHit=hit
   if j.fastPage and not hit and not (j.single and j.alternate>0) then
    -- Late input on an unusually busy summary: give the game time
    -- to settle, then fall back to the original switching interval.
    j.fastPage=nil;j.spacing=j.regular
    j.nextSwitch=j.frames+j.spacing;j.pending=nil
    joypad.set({});return
   end
   if j.scan and hit then
    -- Relock on the side which just played. The pair coordinates are
    -- relative from here on, and no party data has to be changed.
    j.cursor=j.lower+(j.goDown and 1 or 0);j.scan=nil
    j.spacing=j.regular
   end
  end
  if not j.triedPage and not j.scan and not j.slowSummary and j.goal-j.advance>=56
    and ((j.streak or 0)>=3 or (j.alternate or 0)>=6) then
   j.single=(j.alternate or 0)>=6
   j.triedPage=true;j.tabAt=j.frames+1
   joypad.set({});return
  end
  if not j.scan and idle>=math.max(96,6*j.regular) then
   -- A switched or skipped slot can leave a blind up/down loop on two
   -- silent members. Sweep in both directions before reporting a stall.
   j.scan=0;j.spacing=16;j.fastPage=nil;j.triedPage=true
  end
  if j.scan then
   j.goDown=j.scan%12<6;j.scan=j.scan+1
  else
   j.goDown=j.cursor<=j.lower
   j.cursor=j.cursor+(j.goDown and 1 or -1)
  end
  j.pending=j.advance
  j.nextSwitch=j.frames+j.spacing
 end
 local press=j.frames<j.nextSwitch-j.spacing+3
 joypad.set({down=press and j.goDown,up=press and not j.goDown})
end
local function fieldAnchor(j,origin,goal,site)
 local n,now,s=0,rd(g.rng)%4294967296,origin
 while s~=now and n<=goal do n=n+1;s=nextseed(s) end
 if s~=now or n>goal then undo("FIELD_GAP");return false end
 local r={state=savestate.create(),trainer=j.trainer,seed=now,value=now,n=n,origin=n,step=0,try=0,total=0,turns=0,location=site}
 for i=n+1,goal do s=nextseed(s) end
 r.expected=s;savestate.save(r.state)
 j.field=goal;j.fieldRun=r
 return true
end
-- Platinum can show the Journal over the loaded field. It has a
-- blue ruled backdrop above a black touch screen. Never press on a
-- field, dialogue or bag. Sample with rendering enabled on both loads.
local function lakeJournal(b,t)
 if g.code~="CPUJ" or t<306 or b.journalDone then return false end
 if t==306 then
  local entry=b.lab or lab
  if b.fresh or not entry or not entry.location then b.journalDone=true;return false end
  b.lakeCheck=entry.location;setSpeed("nothrottle");return true
 end
 if not b.lakeCheck then return false end
 if t<310 then return true end
 if t==310 then
  setSpeed("maximum")
  -- Never assume a loaded map means the overlay has closed.
  -- Only dismiss the ruled notebook over the original saved party.
  local p=data()
  if b.lakeCheck~=locationKey(p) or (party() or 0)<1 or
     (b.trainer and hex(rd(p+g.id))~=hex(b.trainer)) then b.journalDone=true;return false end
  local im=gui.gdscreenshot()
  local function same(x,y,r,g,b)
   local i=13+4*(x+y*256)
   local u,v,w=im:byte(i,i+2)
   return u and math.abs(u-r)<=8 and math.abs(v-g)<=8 and math.abs(w-b)<=8
  end
  for _,x in ipairs({18,60,110}) do
   if not (same(x,46,203,235,251) and same(x,47,146,211,243)
    and same(x,48,203,235,251) and same(x,225,0,0,0)) then b.journalDone=true;return false end
  end
  b.journal=true
 end
 if not b.journal then return false end
 joypad.set({B=t<314})
 if t>=490 then b.journalDone=true;return false end
 return true
end
local function labTick(j)
 local b=j.boot
 if b.loaded then
  if g.hg and j.walk and not b.after and j.frames-b.loaded==278 then
   local m=savestate.create()
   savestate.save(m)
   b.scentReturn={state=m,seed=rd(g.rng)%4294967296,trainer=j.trainer}
  end
  if lakeJournal(b,j.frames-b.loaded) or j.frames-b.loaded<310 then return end
  if j.field then
   if ids()~=j.trainer or party()~=j.original or locationKey(data())~=lab.location then undo("LAB_SEED");return end
   if not fieldAnchor(j,tonumber(b.wanted,16),j.field,lab.location) then return end
   j.boot=nil;joypad.set({});return
  end
  if lab.route and b.step and b.step<=#lab.route then
   local input=lab.route[b.step]
   b.step=b.step+1
   joypad.set(input and {[input]=true} or {})
   return
  end
  if lab.route and alignCounter(j,b) then return end
  local expected=tonumber(b.wanted,16)
  local cast=j.rod and lab.cast and (j.castBird and 3 or 2)
  if j.arrival and cast then cast=j.castBird and math.max(3,j.arrival) or j.arrival end
  local needed=(b.step and lab.total or cast or j.arrival or lab.shift+(lab.margin or 0))+(b.adjust or 0)+(j.giftDraws or 0)
  for i=1,needed do expected=nextseed(expected) end
  if b.playing then
   -- As in ordinary Chatot advancement, let the menus finish before
   -- inspecting field pointers. Only the game itself changes the RNG.
   local k=j.frames-b.playing
   if k<880 then
    partySummary(k,j.birdSlot)
    return
   end
  end
  local ok=pcall(j.kind=="Starter" and starter or state)
  if not ok or ids()~=j.trainer or party()~=j.original then undo("LAB_SEED");return end
  if locationKey(data())~=(not b.step and lab.origin or lab.location) then
   if b.step and revisit(j,b) then return end
   undo("LAB_SEED");return
  end
  local current=rd(g.rng)%4294967296
  if b.after then
   -- Count from the actual verified Continue seed, including draws during
   -- the fade. The regular field loop will still reject a skipped draw.
   j.boot=nil;j.seed=tonumber(b.wanted,16);j.goal=b.after;j.advance=0;j.last=j.frames
   joypad.set({})
   return
  end
  if lab.route and not b.step then
   -- Continue already had to produce b.wanted. NPCs can start moving
   -- during the fade. Verify the stream, then check the *total* at pickup.
   local v=tonumber(b.wanted,16)
   for i=0,64 do
    if v==current then
     local m=savestate.create()
     savestate.save(m)
     b.arrival={state=m,seed=current,trainer=j.trainer}
     b.step=1;joypad.set({});return
    end
    v=nextseed(v)
   end
   undo("LAB_DRAWS");return
  end
  if (lab.route or lab.margin) and not b.counter then
   if lab.route and readyFossil()~=j.species then undo("LAB_ROUTE");return end
   local m=savestate.create();savestate.save(m)
   b.counter={state=m,seed=current,trainer=j.trainer,initial=b.wanted,at=0}
   lab.counter=b.counter
   b.from=j.frames
  end
  if j.kind=="Starter" and lab.margin and b.counter then
   j.caseGoal=expected
   local t=j.frames-b.from
   -- The start of the map may be hundreds of frames behind the last
   -- possible input. Keep the last three released-button boundaries.
   local c=b.counter
   if not b.pickFrame and t>0 and t%60==0 then
    local m=savestate.create()
    savestate.save(m)
    local point={at=t,state=m,seed=current,trainer=j.trainer,original=j.original,
     delay=rd(g.delay),frame=frameClock and emu.framecount(),site=locationKey(data()),previous=c.near}
    if point.previous and point.previous.previous then point.previous.previous.previous=nil end
    c.near=point
   end
   if b.pickFrame then
    if t<b.pickFrame then joypad.set({});return end
    expected=current
   elseif current~=expected and (current==nextseed(expected) or current==nextseed(nextseed(expected)) or
       g.code=="CPUJ" and (current==nextseed(nextseed(nextseed(expected))) or current==nextseed(nextseed(nextseed(nextseed(expected)))))) then
    -- The case animation freezes NPCs slightly after the button
    -- press. Test the earlier boundary before rejecting this exact PID.
    expected=current
   end
   if current==expected then b.counter.pick=t end
  end
  if lab.lake and b.counter then
   -- Depending on the Continue seed, the selected draw may land between
   -- two NPC updates. Measure its frame on the first visit. On a verified
   -- overshoot replay only the approach, pressing A a few frames earlier.
   if b.early then
    if j.frames-b.from<b.early then joypad.set({});return end
    if current~=expected and nextseed(current)~=expected then undo("LAB_DRAWS");return end
    expected=current
   elseif current==expected and not b.adjust then
    b.counter.elapsed=j.frames-b.from
   elseif not b.adjust and not b.counter.prior and nextseed(current)==expected then
    b.counter.prior=j.frames-b.from
   end
  end
  if j.kind=="Generate" then
   -- The pending egg uses MT, independent of the field RNG and its NPC draws.
   if rd(g.idx)~=624 or hex(rd(g.rng+4))~=b.wanted or rd(data()+g.daycare+472)~=0 then undo("LAB_SEED");return end
   expected=current
  end
  if cast==3 and not b.playing and nextseed(current)==expected then
   if j.frames-b.loaded<420 then joypad.set({});return end
   if rd(data()+g.chatter)~=1 then undo("LAB_SEED");return end
   b.playing=j.frames+1;return
  end
  if cast==2 and current==nextseed(expected) then
   undo("ROD_OVER");return
  end
  if current~=expected then
   -- Moving NPCs can delay the final draws on a field map. Only wait if
   -- the game is still behind the selected seed. Never substitute another.
   if j.frames-b.loaded<(b.step and 3900+#lab.route or lab.margin and 3000 or 850) then
    for i=1,math.min((b.step or (lab.margin and j.kind=="Delivery")) and 64 or lab.margin and (lab.margin+10+(j.giftDraws or 0)) or 8,needed) do
     current=nextseed(current)
     if current==expected then joypad.set({});return end
    end
   end
   if b.step and revisit(j,b) then return end
   undo("LAB_DRAWS "..hex(rd(g.rng)).." "..hex(expected).." "..(j.frames-b.loaded));return
  end
  if lab.route then
   if readyFossil()~=j.species then undo("LAB_ROUTE");return end
  end
  if b.pause and b.pause>0 then
   b.pause=b.pause-1;joypad.set({});return
  end
  local m=savestate.create()
  savestate.save(m)
  lab.ready={state=m,seed=expected,initial=b.wanted,trainer=j.trainer,kind=j.kind,castBird=j.castBird,giftDraws=j.giftDraws,
   earlier=b.scentReturn and b.scentReturn.seed==expected and b.scentReturn or nil}
  j.boot=nil;j.input=0
  return
 end
 local now=frameClock and j.at or os.date("%Y%m%d%H%M%S")
 if b.press then
  joypad.set({A=(j.frames-b.press)%12<3})
  if rd(g.rng+4)~=b.initial then
   joypad.set({})
   if hex(rd(g.rng))~=b.wanted then undo("LAB_RTC "..hex(rd(g.rng)).." "..b.wanted);return end
   b.loaded=j.frames
  elseif j.frames-b.press>96 then undo("LAB_SEED") end
  return
 end
 if now>j.at then undo("ID_TIMEOUT");return end
 local d=rd(g.delay)
 if not frameClock and not b.wait and d>=b.trigger-36 then
  b.wait=savestate.create()
  savestate.save(b.wait)
 end
 if b.wait then
  if now<j.at then
   if d>b.trigger+360 then savestate.load(b.wait) end
   joypad.set({});return
  end
  if not b.released then
   savestate.load(b.wait)
   b.released=true
   d=rd(g.delay)
  end
 end
 if d>b.trigger or j.frames>1800000 then undo("LAB_SEED");return end
 if d==b.trigger then b.press=j.frames end
 joypad.set({A=b.press~=nil})
end
local function partyButton()
 return memory.readword(data()+g.map)==357 and 112 or 75
end
local function fieldMoveDown(frame,start)
  local extra=g.scentExtra or 0
  local delta=frame-start
  return delta>=0 and delta<=(extra*16+3) and delta%16<4
end
local function scentFrames(marsh)
 return (marsh and 416 or (g.dp or g.hg and g.code:sub(-1)=="E") and 395 or 335)+16*(g.scentExtra or 0)
end
-- The first icon animates. Read the stationary Japanese labels for
-- Pokedex and Pokemon instead, including saves without a Pokedex.
local function dexLabels4(im)
 local function ink(x,y)
  local i=13+4*(x+y*256)
  local r,g,b=im:byte(i,i+2)
  return r and math.abs(r-81)<=6 and math.abs(g-81)<=6 and math.abs(b-89)<=6
 end
 return ink(194,14) and ink(216,14) and ink(210,19) and ink(191,24)
    and ink(197,37) and ink(200,44) and ink(233,44)
end
local function lakeDex()
 local im=gui.gdscreenshot()
 local function orange(x,y,b)
  local i=13+4*(x+y*256)
  local r,g,v=im:byte(i,i+2)
  return r and r>=246 and math.abs(g-107)<=6 and math.abs(v-b)<=6
 end
 -- Japanese Pokédex icon and its selected frame. No Down if the
 -- party is already selected or the menu layout is not recognized.
 return orange(159,14,18) and orange(201,7,18) and orange(201,31,18) and dexLabels4(im)
end
local function scentMenu(frame,marsh)
  if marsh then
   -- In a fresh Safari menu the Pokedex is highlighted below Retire.
   joypad.set({X=tap(frame,20),down=tap(frame,84) or tap(frame,377),A=tap(frame,119) or tap(frame,300)})
  elseif g.dp or (g.hg and g.code:sub(-1)=="E") then
   local keys={X=tap(frame,10),down=tap(frame,80),A=tap(frame,112) or tap(frame,292)}
   if g.hg then keys.left=tap(frame,357) else keys.down=keys.down or fieldMoveDown(frame,357) end
   joypad.set(keys)
  elseif g.hg then
   -- Johto has a persistent party button. A single field move is in
   -- the left column, next to Summary.
   stylus.set({x=42,y=partyButton(),touch=tap(frame,20)})
   joypad.set({A=tap(frame,224),left=tap(frame,290)})
  else
   if frame==0 or frame==20 then
    g.lakeDown=false
    local at=data()
    -- Fresh Continue replays and live reads use the same label check.
    g.lakeMenu=g.code=="CPUJ" and (g.landSnap or (lab and locationKey(at)==lab.location))
   end
   if g.lakeMenu and frame==34 then setSpeed("nothrottle") end
   if g.lakeMenu and frame==49 then g.lakeDown=lakeDex();setSpeed("maximum") end
   joypad.set({X=tap(frame,20),A=tap(frame,68) or tap(frame,244),down=g.lakeDown and tap(frame,50) or fieldMoveDown(frame,292)})
  end
end
local function retryEgg(j,frame)
  savestate.load(j.beforeCheck)
  j.goLeft=j.lastDir;j.steps=nil;j.tries=j.tries+1
  j.resume=frame+math.min(640,160+j.tries*55)
  j.input=frame+1;j.previous=nil;j.stable=0
  joypad.set({})
end
-- Route 201/202: NPCs keep consuming draws after Continue. Count the
-- real stream, then freeze it with the menu or make one encounter turn.
local function samePatch4(a,b)
 return a==b or a:match("^%d+,%d+,%d+,") and a:match("^%d+,%d+,%d+,")==b:match("^%d+,%d+,%d+,")
end
function g.validField(j,needMovement)
 local a,m=g.landSnap,g.fieldSample
 return not g.hg and j.kind=="Grass" and a and m and j.origin==a.seed
    and j.trainer==a.trainer and j.original==a.team and ids()==a.trainer
    and party()==a.team and samePatch4(locationKey(data()),a.site)
    and (not j.turnGrass)==m.scent and (not needMovement or m.ticks>=2)
end
-- Signed stream error at a known checkpoint. nil means not comparable.
local function fieldError(goal,now)
 if goal==now then return 0 end
 local a,b=goal,now
 for d=1,4 do
  a=nextseed(a); b=nextseed(b)
  if a==now then return d end
  if b==goal then return -d end
 end
end
-- Keep the target fixed. One RNG draw need not equal one display frame.
-- Probe the next input frame in the measured direction, expand on a
-- plateau, and bisect when two timings straddle the desired draw.
local function fieldPlan(r,delta)
 if not delta or delta==0 or math.abs(delta)>4 or not r.launch then return end
 local t=r.launch
 local p=r.plan or {center=t,seen={},attempt=0}
 r.plan=p
 if p.seen[t] or p.attempt>=6 then return end
 p.seen[t]=delta; p.attempt=p.attempt+1
 if delta>0 then p.hi=math.min(p.hi or t,t)
 else p.lo=math.max(p.lo or t,t) end
 local nextTime
 if p.lo and p.hi then
  if p.hi-p.lo<=1 then return end
  nextTime=math.floor((p.lo+p.hi)/2)
 else
  local step=({1,3,6,10,11,12})[p.attempt]
  nextTime=p.center+(delta>0 and -step or step)
 end
 if nextTime>0 and nextTime<=1650 and not p.seen[nextTime] and nextTime>=(r.ready or 1) then return nextTime end
end
local function fieldRetry(j,delta)
 local r=j.fieldRun
 r.early=fieldPlan(r,delta)
 if not r.early then
  r.plan=nil;r.ready=nil;r.try=r.try+1
 end
 if r.try>=17 or r.total>=5600 then undo("FIELD_GAP");return end
 if not restorePosition(r) or party()~=j.original or locationKey(data())~=r.location then undo("LAB_SEED");return end
 r.step=0;r.launch=nil;r.turns=0;r.left=nil;r.value=r.seed;r.n=r.origin
 j.input=nil;j.previous=nil;j.stable=0;j.raw=nil
 joypad.set({})
end
local function fieldTick(j)
 local r=j.fieldRun
 r.step=r.step+1;r.total=r.total+1
 if r.total>=5600 then undo("FIELD_GAP");return true end
 local now=rd(g.rng)%4294967296
 if r.launch then
  local t=r.step-r.launch
  if not j.turnGrass and t==48 and now~=r.expected then
   fieldRetry(j,fieldError(r.expected,now));return true
  end
  if j.turnGrass and t==7 and now~=r.expected then
   local s=r.expected
   for i=1,4 do s=nextseed(s);if s==now then fieldRetry(j,i);return true end end
  end
  if j.turnGrass and t==24 then
   local s=r.fire
   for i=0,5 do if s==now then fieldRetry(j);return true end;s=nextseed(s) end
  end
  if t>480 and j.turnGrass and not j.previous then fieldRetry(j);return true end
  return false
 end
 for n=1,12 do
  if r.value==now then break end
  r.value=nextseed(r.value);r.n=r.n+1
 end
 if now~=r.value or r.n>j.field then fieldRetry(j);return true end
 local late=r.try>8
 local trial=late and (r.try-8) or r.try
 local interval=({20,18,22,21,19,23,24,17,25})[trial+1]
 local elapsed=r.step-1-trial*(late and 7 or 3)
 local warm=j.turnGrass and (late and 5 or (6+trial%5)) or 0
 -- A live site may already have used up encounter protection.
 -- Try the measured idle stream before applying any warm-up turns.
 if r.liveGrass then
  if r.try==0 then warm=0 end
  if r.turns>0 and (not samePatch4(locationKey(data()),r.location) or enemy() and enemy()~=j.prevEnemy) then
   fieldRetry(j);return true
  end
 end
 if elapsed<warm*interval then
  if elapsed>=0 and elapsed%interval==0 then
   if r.left==nil then r.left=memory.readbyte(data()+g.map+16)~=2 else r.left=not r.left end
   r.turns=r.turns+1
  end
  local tap=elapsed>=0 and elapsed%interval<3
  joypad.set({left=tap and r.left or false,right=tap and not r.left or false})
  return true
 end
 if not r.ready then r.ready=r.step end
 if r.early and r.step>r.early then fieldRetry(j);return true end
 if (r.early and r.step<r.early) or (not r.early and r.n~=j.field) then
  if r.step>1650 then fieldRetry(j);return true end
  joypad.set({});return true
 end
 if r.early and math.abs(j.field-r.n)>4 then fieldRetry(j);return true end
 r.launch=r.step;r.fire=now
 if r.liveGrass and r.left==nil then r.left=r.try%2==0 else r.left=not r.left end
 j.input=j.turnGrass and 0 or g.dp and 10 or 20
 return false
end
-- A completed, stable wild encounter can arrive just before the caller
-- times out. Do not load the checkpoint over that new shiny. Calibration
-- probes and non-selected jobs never request this handoff.
local wildGuard4={}
function wildGuard4.keep(j)
 if not j or not j.keep4 or g.code~="CPUJ" or j.kind~="Grass" or not j.battle or
    not j.raw or #j.raw~=272 or j.raw==j.prevEnemy or (j.stable or 0)<4 then return false end
 local function current()
  if ids()~=j.trainer or enemy()~=j.raw then return false end
  local lo=tonumber(j.raw:sub(3,4)..j.raw:sub(1,2),16)
  local hi=tonumber(j.raw:sub(7,8)..j.raw:sub(5,6),16)
  local ot=tonumber(j.trainer,16)
  return lo and hi and ot and bit.bxor(bit.bxor(lo,hi),bit.bxor(ot%65536,math.floor(ot/65536)))<8
 end
 local ok,shiny=pcall(current)
 if not ok or not shiny then return false end
 wildGuard4.pending={raw=j.raw,trainer=j.trainer}
 checkpoint=nil;resumeScent=nil;failure=nil;job=nil
 os.remove(root.."stop-hunt");release()
 return true
end
function wildGuard4.take()
 local held=wildGuard4.pending
 wildGuard4.pending=nil
 os.remove(root.."stop-hunt")
 if not held or g.code~="CPUJ" or ids()~=held.trainer or enemy()~=held.raw then
  error("WILD_CHANGED")
 end
 return "KEPT_WILD "..held.raw
end
local function tick()
 if not job then return end
 local j=job
 if j.frames%16==0 or j.raw or j.caseTurn then
  local f=io.open(root.."stop-hunt","rb")
  if f or os.time()-j.heartbeat>15 then
   if f then f:close() end
   if not wildGuard4.keep(j) then undo("CANCELLED") end
   return
  end
 end
 if j.raw or j.caseTurn then return end
 j.frames=j.frames+1
 j.played=(j.played or 0)+1
 if j.boot then labTick(j);return end
 if j.fieldRun and fieldTick(j) then return end
 if not j.input then
  -- Keep checking every DS frame, including a long final call or idle gap.
  -- Return to full speed even if a route exits early below.
  if j.fine and j.frames>=j.fine then j.fine=nil;setSpeed("maximum") end
  local priorAdvance=j.advance
  if j.kind=="Generate" then
   local idx=rd(g.idx)
   if idx~=j.index then
    local diff=(idx-j.index)%624
    if diff~=1 and not (j.phone and diff==2) then undo(j.phone and "PHONE" or "COIN");return end
    j.advance=j.advance+diff;j.last=j.frames;j.index=idx
   end
   if j.advance<j.goal and not j.phone then
    if g.hg then undo("PHONE");return end
    if j.frames-j.last>310 then undo("COIN");return end
    stylus.set({x=112,y=140,touch=(j.frames-1)%60<4})
    return
   end
   stylus.set({x=0,y=0,touch=false})
  elseif j.kind=="Id" then
   j.advance=rd(g.delay)-j.delay
   if not frameClock and j.at and (j.wait or j.advance>=math.max(0,j.goal-65)) then
    local now=os.date("%Y%m%d%H%M%S")
    if now>j.at then undo("ID_TIMEOUT");return end
    if not j.wait then
     j.wait=savestate.create()
     savestate.save(j.wait)
    end
    if now<j.at then
     -- Keep the TV screen running while waiting for the chosen real second.
     if j.advance>j.goal+900 then savestate.load(j.wait) end
     joypad.set({})
     return
    end
    savestate.load(j.wait)
    j.advance=rd(g.delay)-j.delay
    j.wait=nil;j.at=nil
   end
  else
   local seed=rd(g.rng)%4294967296
   if seed~=j.seed then
    local predicted=j.seed
    for i=1,((j.rod or j.walkPoint or j.scene and j.walk) and 1024 or 128) do
     predicted=nextseed(predicted)
     if predicted==seed then j.advance=j.advance+i;break end
    end
    -- A turn can start an encounter before Sweet Scent. Never treat
    -- battle setup draws as usable progress towards the field target.
    if j.scene and j.walk and j.turnBase and (predicted~=seed or j.advance-priorAdvance>8) then
     undo("FIELD_BURST SKIPPED "..priorAdvance.." "..(predicted==seed and j.advance or priorAdvance));return
    end
    if predicted~=seed then undo("SKIPPED");return end
    if j.turnStart and j.advance-j.turnStart>2 then
     if not retryWalk(j) then undo("SKIPPED") end
     return
    end
    if j.dialFrom and j.advance-j.dialFrom>2 then undo("SKIPPED");return end
    if j.rod and not j.castAt and j.advance>priorAdvance then j.idleDraws=true end
    j.seed=seed;j.last=j.frames
   end
  end
  -- A timed retry must reproduce the same draw on the planned DS
  -- tick. Never press if a different NPC schedule crossed it first.
  if j.edge and (j.advance>j.goal or j.frames>j.edge or j.frames==j.edge and j.advance~=j.goal) then
   undo("STALE_POINT FIXED_CLOCK");return
  end
  if j.advance>j.goal then
   local reached=j.reached and ("REACH "..j.reached.." ") or ""
   if j.scene and j.kind=="Fixed" then reached="FIXED_EDGE "..j.frames.." " end
   if j.phone and j.kind=="Generate" then undo("PHONE_OVER")
   else undo((j.phone and not j.walk) and "PHONE" or (reached.."SKIPPED "..priorAdvance.." "..j.advance)) end
   return
  end
  if j.scene and j.rod and not j.castAt then
   local gap=j.goal-j.advance
   if gap>0 and gap<=20 then j.reached=bit.bor(j.reached or 0,2^(gap-1)) end
  end
  local t=j.frames-1
  if (j.walk or j.wildChat) and j.retry>0 then
   local offset=walkOffsets[j.retry+1]
   t=t-offset
   if t<0 then joypad.set({});return end
  end
  if j.preMenu then
   -- Let any pending field RNG update happen before counting cries.
   -- The same frame-by-frame seed checks above include its full cost.
   if t<300 then
    joypad.set({X=tap(t,0),B=tap(t,160)})
    return
   end
   if t==300 and j.advance==j.goal then
    j.chat=false
   else
    t=t-300
   end
  end
  -- A stalled Platinum party summary gets one relaxed sequence after
  -- C# has verified the full rollback. No estimate substitutes for RNG reads.
  if j.slowSummary and t<360 then
   joypad.set({B=tap(t,0),A=tap(t,64) or tap(t,138)})
   return
  end
  if j.wildChat and t<248 then
   joypad.set({B=tap(t,0),A=tap(t,32) or tap(t,80)})
   return
  end
  if j.walk and t<248 then
   local back=({200,215,229,242,195,210,198,220,235,202})[j.retry+1]
   joypad.set({B=tap(t,0) or tap(t,32+2*j.retry) or tap(t,back)})
   return
  end
  if j.noSpin and j.advance<j.goal then
   if j.frames-j.last>1800 then undo("SCENT_STILL");return end
   if j.scene and j.goal-j.advance<=48 and j.last==j.frames then fieldPoint(j,true) end
   joypad.set({});return
  end
  if j.scene and j.walk and j.advance<j.goal then
   -- Remember the first released input after leaving the move menu.
   -- On a failed turn, give moving NPCs a chance to carry the field
   -- past the encounter check without turning again at the same seed.
   if not j.fieldStart then
    j.fieldStart=j.frames;j.fieldBase=j.advance
    if not checkpoint then fieldPoint(j,true) end
   end
   if j.retry>0 and not j.turnBase then
    local moving=j.advance>j.fieldBase
    if (not moving and j.frames-j.fieldStart<300) or (moving and j.frames-j.last<900) then
     fieldPoint(j,false);joypad.set({});return
    end
    j.last=j.frames
   end
  end
  -- On HGSS wild hunts, exit the move menu first. Preserve the user's
  -- contact row. Turn in place for the bulk of the advance, then use the
  -- phone for the last draws, including single-frame gaps in the turn path.
  if j.phone and j.walk and not j.dialAt then
   -- Let the turn's encounter check finish before committing to a menu.
   if j.turnStart and j.frames-j.last<6 then
    -- Do not checkpoint by button timing. A pending encounter can
    -- consume two draws first and another burst on the next frame.
    if j.frames-j.last==5 and j.advance>j.turnStart and not j.avoid then
     nearGoal(j)
     if j.frames-j.walkPoint.frames>360 then keepWalk(j) end
    end
    joypad.set({});return
   end
   if j.advance==j.goal then j.phone=nil
   elseif (j.avoid and j.advance>=j.avoid) or j.goal-j.advance<=j.dialRange then
    j.dialAt=j.frames+24;j.dialFrom=j.advance
    j.turnStart=nil;j.avoid=nil
   end
  end
  if j.phone and (not j.walk or j.dialAt) then
   if j.dialAt and j.frames<j.dialAt then joypad.set({});return end
   local k=(j.frames-(j.dialAt or 1))%1540
   if k==0 then
    if j.cycleStart==j.advance then undo("PHONE");return end
    j.cycleStart=j.advance
   end
   if k<4 then stylus.set({x=42,y=155,touch=true})
   elseif tap(k,240) then stylus.set({x=176,y=176,touch=true})
   elseif tap(k,350) then stylus.set({x=56,y=18+(j.phone-1)*24,touch=true})
   elseif tap(k,442) then stylus.set({x=172,y=85,touch=true})
   else stylus.set({touch=false,x=0,y=0}) end
   joypad.set({B=k>550 and k<1430 and k%14<4})
   if k<1539 then return end
   if j.walk then
    if j.advance==j.cycleStart then undo("PHONE");return end
    j.calls=j.calls+1
    j.dialAt=nil;j.dialFrom=nil;j.cycleStart=nil;j.last=j.frames
    if j.advance<j.goal then
     keepWalk(j)
     return
    end
   elseif j.advance<j.goal then
    -- A completed call is a safe boundary. A retry must never start
    -- partway through the touchscreen sequence or on a different row.
    if j.callRun then nearGoal(j) end
    return
   end
   j.phone=nil
  end
  if j.chat and t<436 then
   if j.kind=="Egg" and g.hg then
    partySummary(t,j.birdSlot)
   elseif g.hg then
    stylus.set({x=42,y=partyButton(),touch=tap(t,0)})
    joypad.set({A=tap(t,208) or tap(t,270)})
   else
    -- A fresh Diamond/Pearl boot can open the menu on the Pokédex.
    -- Only move down when both the first-row cursor and dex icon match.
    local checkDex=g.dp or (j.track and not g.hg)
    if checkDex and t==28 then setSpeed("nothrottle") end
    if checkDex and t==36 then
     local image=gui.gdscreenshot()
     local function orange(x,y)
      local k=13+4*(x+y*256)
      local r,g0,b=image:byte(k,k+2)
      return r and r>145 and g0>25 and g0<140 and b<45
     end
     j.dexFirst=orange(158,16) and orange(247,16) and orange(168,16) and orange(183,18)
     setSpeed("maximum")
    end
    joypad.set({X=tap(t,0),down=j.dexFirst and tap(t,36),A=tap(t,j.dexFirst and 62 or 44) or tap(t,220) or tap(t,268)})
   end
   return
  end
  if not j.walk then nearGoal(j) end
  -- Inspect RNG every emulated frame. Only the speed of playback changes.
  -- On still water with no moving NPCs a failed cast can be the only
  -- natural advance. Finish dismissing its dialogue before the next cast.
  if j.rod and not j.chat and (j.castAt or (j.advance<j.goal and (j.pivot==j.advance or j.frames-j.last>64))) then
   if not j.castAt then
    -- Moving NPCs often pause for longer than 64 frames. A speculative
    -- cast during a pause may spend an entire encounter's draws at once.
    if j.pivot~=j.advance and j.frames-j.last<(j.idleDraws and 1500 or j.scene and 480 or 64) then joypad.set({});return end
    j.pivot=nil
    fieldPoint(j,true)
    j.castAt=j.frames;j.castStart=j.advance
   end
   local k=j.frames-j.castAt
   if k<420 then
    joypad.set({Y=tap(k,0),B=k>=96 and k<390 and k%16<4})
    return
   end
   if j.advance==j.castStart then undo("NO_ADVANCE");return end
   j.castAt=nil
  end
  if j.kind~="Id" and not j.rod and j.goal>2 and j.advance<j.goal then
   if not j.speedStart then j.speedStart=os.clock();j.speedFrame=j.played end
   local left=j.goal-j.advance
   if left<=2 and j.fineAt~=j.advance then
    -- Limit slowdown to one short window per draw. Waiting for an NPC
    -- or finishing a phone dialogue must never take hundreds of 1x frames.
    local fps=(j.played-j.speedFrame)/math.max(0.001,os.clock()-j.speedStart)
    if left==1 or fps>=240 then
     j.fineAt=j.advance
     j.fine=j.frames+math.min(8,2+math.floor(fps/180))
     setSpeed("normal")
    end
   end
  end
  if j.advance==j.goal then
   if j.edge then
    if j.frames<j.edge then joypad.set({});return end
    if ids()~=j.trainer or locationKey(data())~=j.site or party()~=j.original then undo("STALE_POINT FIXED_CHECK");return end
   end
   -- Capture before Y, with no keys held. A reaction-only retry can
   -- cast immediately. Corrections to an earlier draw use the older chain.
   if j.rod and j.scene then fieldPoint(j,true,true) end
   if j.eggRun then beforeEggWalk(j) end
   if j.fine then j.fine=nil;setSpeed("maximum") end
   j.input=0
  elseif j.wildChat or j.chat then
   cycleSummary(j)
   return
  elseif j.walk and t-math.max(248,j.last)<250 then
   local half=({18,20,23,19,17,25,28,22,31,36})[j.retry+1]
   if j.scene and not j.turnClock then j.turnClock=t end
   local k=(t-(j.turnClock or 248))%(half*2)
   if j.scene then
    if k%half==0 then j.turnBase=j.advance end
    if k%half==half-2 and j.turnBase and j.frames-j.last>=6 and j.advance-j.turnBase<=2 then
     fieldPoint(j,j.goal-j.advance<=48)
    end
   end
   if j.phone then
    if not j.walkPoint then keepWalk(j) end
    if k%half<3 then j.turnStart=j.advance end
   end
   if j.retry%2==0 then joypad.set({left=k<3,right=k>=half and k<half+3})
   else joypad.set({right=k<3,left=k>=half and k<half+3}) end
   return
  elseif j.walk then
   if j.walkPoint and retryWalk(j) then return end
   if j.scene and g.code=="CPUJ" and j.kind=="Grass" and j.turnBase and j.advance-j.turnBase>2 then
    undo("FIELD_BURST SKIPPED "..j.turnBase.." "..j.advance);return
   end
   undo("NO_ADVANCE");return
  elseif j.kind~="Id" and j.frames-j.last>1800 then undo("NO_ADVANCE");return
  else return end
 end
 if j.follow then
  -- Only on the clear strip in front of the Johto nursery. Walk east
  -- first so that the tile to our left contains the follower, not the
  -- attendant. Recheck position and MT before every conversation.
  local p=data()
  local q=p+g.map
  local x=memory.readword(q+8)
  local steps=rd(p+g.daycare+468)
  if not j.followAt then
   if x~=366 or steps%256>250 or locationKey(p)~=lab.location then undo("LAB_SEED");return end
   j.followAt=j.frames;j.home=x;j.goLeft=true;j.turn=0;j.startSteps=steps
  end
  local k=j.frames-j.followAt
  if ids()~=j.trainer or party()~=j.original or rd(g.idx)~=624 or hex(rd(g.rng+4))~=j.tuneSeed
     or rd(p+g.daycare+472)~=0 or memory.readword(q)~=38 or memory.readword(q+12)~=412 or x<366 or x>369 then
   undo("LAB_SEED");return
  end
  if k<300 then joypad.set({right=k>=110 and steps<j.startSteps+2 and k<240});return end
  if x~=369 or steps~=j.startSteps+3 then undo("EGG_WAIT");return end
  local c=(k-300)%600
  if k>=300+j.follow*600 then j.follow=nil;joypad.set({});return end
  joypad.set({left=k<302,A=tap(c,55),B=c>180 and c%16<4})
  return
 end
 if j.tune then
  -- Replay only the field draws; the selected daycare MT stream must
  -- stay exactly at Continue until the first step check.
  if not j.tuning then j.tuning=j.frames+110 end
  local elapsed=j.frames-j.tuning
  if elapsed<0 then joypad.set({});return end
  local k=elapsed%880
  if k==0 then
   if ids()~=j.trainer or party()~=j.original or rd(g.idx)~=624 or hex(rd(g.rng+4))~=j.tuneSeed
      or rd(data()+g.daycare+472)~=0 or locationKey(data())~=lab.location or rd(data()+g.chatter)~=1 then
    undo("LAB_SEED");return
   end
   if elapsed>=j.tune*880 then j.tune=nil;joypad.set({});return end
  end
  partySummary(k,j.birdSlot);return
 end
 local frame=j.input
 if j.kind=="Starter" and j.caseGoal and frame==48 and lab and lab.ready then
  local current=rd(g.rng)%4294967296
  if current~=j.caseGoal then
   local a,b=current,j.caseGoal
   for d=1,4 do
    a,b=nextseed(a),nextseed(b)
    if a==j.caseGoal then j.caseTurn=-d;break end
    if b==current then j.caseTurn=d;break end
   end
   if j.caseTurn then joypad.set({});return end
  end
 end
 if (j.kind=="Delivery" or j.harbor) and frame<0 then j.input=frame+1;joypad.set({});return end
 if j.wildChat and frame<780+16*(g.scentExtra or 0) then
  if g.hg then stylus.set({x=42,y=partyButton(),touch=tap(frame,478)}) end
  joypad.set({B=tap(frame,50) or tap(frame,234) or tap(frame,410),X=not g.hg and tap(frame,464),
    A=(not g.hg and tap(frame,512)) or tap(frame,688),down=not g.hg and fieldMoveDown(frame,736),left=g.hg and tap(frame,748)})
  j.input=frame+1
  return
 end
 if j.walk and frame<scentFrames(j.marsh) then
  scentMenu(frame,j.marsh)
  j.input=frame+1
  return
 end
 if j.chat and frame<424 then
  joypad.set({B=tap(frame,24) or tap(frame,208) or tap(frame,384)})
  j.input=frame+1
  return
 end
 if j.track then
  local here=locationKey(data())
  -- Opening the party can update the saved facing byte. Retain the
  -- identical map, tile, team size, owner and exact RNG stream.
  if ids()~=j.trainer or not samePatch4(here,j.fieldSite) or party()~=j.original then undo("SEED_CHANGED");return end
  if not fieldAnchor(j,j.seed,j.track,here) then return end
  j.fieldRun.liveGrass=true
  j.track=nil;j.chat=false;j.input=nil;joypad.set({});return
 end
 if g.hg and g.code:sub(-1)=="J" and j.kind=="Fixed" and j.species==143 and frame<(j.chat and 1178 or 754) then
  local k=frame-(j.chat and 424 or 0)
  -- Use the radio in the field. Drag from the bottom of the dial so that a
  -- previous selection, including a different station, does not matter.
  joypad.set({})
  if tap(k,0) then stylus.set({x=42,y=155,touch=true})
  elseif tap(k,226) then stylus.set({x=81,y=174,touch=true})
  elseif k>=400 and k<512 then stylus.set({x=128,y=math.max(32,528-k),touch=true})
  elseif tap(k,606) then stylus.set({x=227,y=174,touch=true})
  else stylus.set({x=0,y=0,touch=false}) end
  j.input=frame+1
  return
 end
 local raw=result(j)
 if raw and j.kind=="Generate" and j.wantedEgg and raw~=j.wantedEgg and j.beforeCheck and j.tries<16 then
  retryEgg(j,frame)
  return
 end
 if raw then
  if raw==j.previous then j.stable=j.stable+1 else j.stable=0 end
  j.previous=raw
  if j.stable>=4 then j.raw=raw;release();return end
 else j.stable=0;j.previous=nil end
 if frame>(j.altar and 14000 or j.kind=="Generate" and 60000 or j.kind=="Roamer" and 6000 or j.kind=="Delivery" and 5000 or g.hg and j.kind=="Gift" and 6000 or 2400) then
  if j.words then undo("PHRASE");return end
  if j.altar then undo("ALTAR");return end
  if j.kind=="Delivery" then undo("NO_DELIVERY");return end
  if j.kind=="Gift" and not g.hg and not g.dp then
   local map=memory.readword(data()+g.map)
   if map==65 and j.species==175 then undo("GIFT_CYNTHIA");return end
   if map==293 and j.species==447 then undo("GIFT_RILEY");return end
  end
  undo(j.kind=="Roamer" and "NO_RELEASE" or j.kind=="Generate" and "EGG_WAIT" or j.kind=="Id" and "NO_ID" or j.battle and "NO_BATTLE" or "NO_PARTY");return
 end
 j.input=frame+1
 -- The Chatot summary exit uses the first 424 input frames. Count the
 -- short release walk from the return to the field, not from the menu.
 local releaseFrame=frame-(j.chat and 424 or 0)
 local keys={A=false,left=false,right=false}
 if not raw then
  if j.turnGrass then
   -- Short taps turn the player on the current tile. No scent or walking
   -- off the patch. Only the real enemy record can complete the attempt.
   local at=releaseFrame%40
   if j.fieldRun then
    keys.left=releaseFrame<3 and j.fieldRun.left
    keys.right=releaseFrame<3 and not j.fieldRun.left
   else keys.left=at<3;keys.right=at>=20 and at<23 end
  elseif j.rod then
   local frame=releaseFrame
   keys.Y=tap(frame,0)
   local value=rd(g.rng)%4294967296
   if frame>=32 and frame<130 and not j.hook and j.rodSeed and value~=j.rodSeed then
    if nextseed(j.rodSeed)==value then j.hook=frame+60*(1+math.floor(value/65536)%4)+j.reaction end
   end
   j.rodSeed=value
   if j.hook then keys.A=tap(frame,j.hook) or (frame>j.hook+60 and frame%18<3) end
   if (not j.hook and frame>160) or frame>820 then undo("NO_FISH");return end
  elseif j.releaseStep and releaseFrame<(j.releaseLength or 13)+3 then
   keys[j.releaseStep]=releaseFrame<(j.releaseLength or 13)
  elseif j.words then
   enterWords(j,frame-(j.chat and 424 or 0),keys)
  elseif j.menuRow then
   -- Dialogue length depends on text speed and earlier progress.
   -- Stop confirming when the bottom screen fades into the choice panel.
   if not j.menuStart and frame%4==0 then
    local img=gui.gdscreenshot()
    local function dark(x,y)
     local k=13+4*(256*(y+192)+x)
     local r,g0,b=img:byte(k,k+2)
     return r<14 and g0<14 and b<14
    end
    if dark(24,35) and dark(130,95) and dark(191,120) and dark(88,152) then
     if j.seenField then j.menuStart=frame end
    else j.seenField=true end
   end
   if j.menuStart then
    local k=frame-j.menuStart
    keys.down=tap(k,116) or (j.menuRow==2 and tap(k,151))
    if k>192 then j.menuRow=false;setSpeed("maximum") end
   elseif frame>2600 then undo("COLOR_MENU");return
   else
    if frame==(j.chat and 424 or 0) then setSpeed("nothrottle") end
    keys.A=frame%16<3
   end
  elseif j.kind=="Starter" and g.hg then
   -- Elm's turntable starts on Chikorita. Wait for rotation before confirming.
   keys.A=tap(frame,0) or (frame>=520 and frame%22<4)
   keys.left=j.species==155 and tap(frame,390)
   keys.right=j.species==158 and tap(frame,390)
  elseif j.kind=="Starter" and g.dp then
   keys.A=tap(frame,0) or (frame>=580 and frame%22<4)
   keys.left=tap(frame,340) or tap(frame,380)
   keys.right=(j.species~=387 and tap(frame,440)) or (j.species==393 and tap(frame,490))
  elseif j.kind=="Starter" then
   if frame<=2 or (frame>=366 and frame<=370) or (frame>=780 and frame%24<3) then keys.A=true
   elseif frame>=540 and frame<=600 and frame%18<4 then keys.left=true
   elseif (frame>=650 and frame<=654 and j.species~=387) or (frame>=710 and frame<=714 and j.species==393) then keys.right=true end
  elseif j.approach and releaseFrame==80 and memory.readword(data()+g.map+12)~=17 then undo("APPROACH");return
  elseif j.approach and releaseFrame<80 then
   keys.up=releaseFrame<58
  elseif j.entry then
   -- Enter through the door so the game initializes its animated stage.
   local k=frame-(j.chat and 424 or 0)
   if j.pedestal then
    if j.pedestal~=j.species then undo("ALTAR");return end
    if k<10 then keys.up=true elseif k>=180 then j.entry=false end
   elseif k<240 then keys.up=k<15
   else
    local q=data()+g.map
    local x,z=memory.readword(q+8),memory.readword(q+12)
    local goal=j.species==483 and 12 or j.species==484 and 20 or 16
    local row=j.species==487 and 8 or 15
    if memory.readword(q)~=522 or k>940 or z<row then undo("ALTAR");return end
    if z>row then keys.up=true
    elseif x~=goal then keys.left=x>goal;keys.right=x<goal
    else j.entry=false end
   end
  elseif j.altar and not j.ringChecked then
   -- A full lower screen must match twice, including after a timed restart.
   if not j.ringWait then setSpeed("nothrottle") end
   j.ringWait=(j.ringWait or 0)+1
   if j.ringWait>660 then undo("ALTAR");return end
   if canConfirm(j.species) then
    if j.ringSeen then j.ringChecked=true;setSpeed("maximum") end
    j.ringSeen=true
   else j.ringSeen=false end
  elseif j.kind=="Fixed" and (j.species==493 or (g.hg and memory.readword(data()+g.map)==247 and (j.species==0 or j.species==100 or j.species==74 or j.species==109))) and releaseFrame<16 then
   -- The Hall of Origin starts the encounter on a step, not an A press.
   keys.up=releaseFrame<5
  elseif j.kind=="Generate" then
   if memory.readword(data()+g.map)~=g.nursery then undo("EGG_WAIT");return end
   local steps=rd(data()+g.daycare+468)
   if j.steps~=steps then j.steps=steps;j.moved=frame end
   -- Frames after loading the checkpoint follow the same NPC sequence.
   -- Only resume walking from a fresh field RNG state when one is available.
   if j.resume then
    local seed=rd(g.rng)
    if frame<j.resume and j.checkSeeds[seed] then joypad.set({});return end
    if j.checkSeeds[seed] then j.tries=16 end
    j.checkSeeds[seed]=true
    j.resume=nil;j.turn=frame;j.moved=frame
   end
   if frame-j.moved>420 then undo("EGG_WAIT");return end
   -- The second parent's step count triggers a check at 255 mod 256.
   -- Save two steps ahead, and vary only the walking time on a failed check.
   if (steps%256==253 or steps%256==254) and not j.beforeCheck then
    j.beforeCheck=savestate.create()
    savestate.save(j.beforeCheck)
    j.tries=0
    j.checkSeeds={[rd(g.rng)]=true}
    j.countAtCheck=steps-steps%256+253
    j.lastDir=j.goLeft
   end
   if j.beforeCheck and steps>=j.countAtCheck+2 and frame-j.moved>=6 then
    if j.tries<16 then
     retryEgg(j,frame)
     return
    else j.beforeCheck=nil end
   end
   local x=memory.readword(data()+g.map+8)
   -- A fresh field state can change the inheritance check without
   -- changing the selected MT output. Vary the first turn as well as
   -- walking pace on later retries. Never send movement while waiting.
   if not j.home and j.retry>=2 then
    local wait=({0,0,31,67,101,139,191,247,303,340})[j.retry+1]
    if frame<wait then joypad.set({});return end
   end
   if not j.home then j.home=x;j.goLeft=j.retry%2==0;j.turn=frame end
   if x<j.home-3 or x>j.home+3 then undo("EGG_WAIT");return end
   if (j.goLeft and x<=j.home-2) or (not j.goLeft and x>=j.home+2) or frame-j.turn>95 then
    j.goLeft=not j.goLeft;j.turn=frame
   end
   keys.left=j.goLeft;keys.right=not j.goLeft
   if j.retry>0 then keys.B=true end
  elseif j.harbor then
   keys.A=frame%(({14,8,22,35})[j.harbor])<3
  elseif j.kind=="Id" then keys.A=frame<3 or (not g.hg and not j.idseed and frame<1600 and frame%24<4)
  else keys.A=frame%14<3 end
 end
 if frame==0 and keys.A and j.scene and j.kind=="Fixed" then j.pressAt=j.frames end
 joypad.set(keys)
end

-- A second MT initialization marks the transition out of the title menu.
-- Keep this separate from hunting: there is no snapshot to restore on startup.
local opening,openResult
local function finishOpen(result)
 opening=nil
 openResult=result
 release()
end
local function openTick()
 local b=opening
 b.frames=b.frames+1
 if b.frames>2000 or os.time()-b.heartbeat>8 then finishOpen("TIMEOUT");return end
 if b.entered then
  -- Let the fade and map loading finish without pressing any more buttons.
  if lakeJournal(b,b.frames-b.entered) or b.frames-b.entered<310 then return end
  local p=data()
  if b.fresh then
   if rd(p+g.id)==0 and memory.readword(p+g.map)==g.home then finishOpen("NEW") end
  elseif rd(p+g.id)==b.trainer and memory.readword(p+g.map)>0 and party()~=nil then
   state()
   if lab then
    local initial=lab.start
    for consumed=0,64 do
     if initial==rd(g.rng)%4294967296 then lab.shift=consumed;break end
     initial=nextseed(initial)
    end
    if not lab.shift or lab.location~=locationKey(p) then lab=nil
    elseif g.code=="CPUJ" and not lab.route and (party() or 0)>0 then
     local count,address=party()
     local team={}
     for i=0,count-1 do team[i+1]=rawmon(address+i*236) end
     lab.ptTeam=table.concat(team);lab.ptSeed=hex(rd(g.rng))
    end
   end
   finishOpen("LOADED")
  end
  return
 end
 local mt=rd(g.rng+4)
 if not b.initial then
  if mt==0 or rd(g.delay)==0 then return end
  local p=data()
  local map=memory.readword(p+g.map)
  if b.fresh~=(map==0) then finishOpen("MISMATCH");return end
  b.trainer=rd(p+g.id)
  -- Capture a reusable Continue only at the observed save position.
  -- DP reservations still require the seed, MT index and location checks.
  if not b.fresh and map>0 then
   b.lab={location=locationKey(p)}
   if g.hg then
    local first=p+0x68c4
    local active={rd(first-4)}
    for i=0,3 do
     local slot=first+i*20
     active[#active+1]=memory.readbyte(slot+18)==1 and rd(slot) or 0
    end
    b.lab.paths=table.concat(active," ")
   end
  end
  b.initial=mt
 end
 if mt~=0 and mt~=b.initial then
  joypad.set({A=false})
  b.entered=b.frames
  if b.lab and b.lab[2] then
   local last=b.lab[2]
   local span=rd(g.delay)-last.delay
   if span>=16 and span<=32 then
    lab={frame=emu.framecount(),state=last.state,span=span,delay=rd(g.delay),trainer=hex(b.trainer),initial=b.initial,paths=b.lab.paths,location=b.lab.location,start=rd(g.rng)%4294967296}
   end
  end
  return
 end
 if b.lab and b.frames%12==0 and rd(g.delay)>=440 then
  local m=b.lab[2] and b.lab[2].state or savestate.create()
  savestate.save(m)
  b.lab[2]=b.lab[1]
  b.lab[1]={state=m,delay=rd(g.delay)}
 end
 joypad.set({A=b.frames%12<3})
end

local manualUntil=nil
local manualMult,autoMult,paceNext=1,8,0
local function readMultFile(name,fallback)
 local f=io.open(root..name,"rb")
 if not f then return fallback end
 local v=tonumber(f:read("*l") or "")
 f:close()
 if v==0 or v==1 or v==2 or v==4 or v==8 then return v end
 return fallback
end
local function paceSpeed(mult)
 if mult==1 then return end
 if mult==2 or mult==4 or mult==8 then
  local now=os.clock()
  local step=1.0/(60.0*mult)
  if paceNext==0 or now>paceNext+0.1 then paceNext=now+step
  else
   while os.clock()<paceNext do end
   paceNext=paceNext+step
  end
 end
end
local function manualTick()
 manualMult=readMultFile("manual-speed-mult",manualMult)
 autoMult=readMultFile("auto-speed-mult",autoMult)
 local f=io.open(root.."manual-speed","rb")
 if f then
  local held=f:read(1)=="1"
  f:close()
  os.remove(root.."manual-speed")
  if held then
   if not manualUntil then setSpeed("nothrottle") end
   manualUntil=os.clock()+0.25
  elseif manualUntil then manualUntil=0 end
 end
 if manualUntil and os.clock()>=manualUntil then
  manualUntil=nil
  setSpeed(manualMult==1 and "normal" or manualMult==0 and "maximum" or "nothrottle")
 elseif not manualUntil then
  local want=manualMult==1 and "normal" or manualMult==0 and "maximum" or "nothrottle"
  if currentSpeed~=want then setSpeed(want) end
  if manualMult>1 then paceSpeed(manualMult) end
 end
end

-- The frontend uses a local pipe only. Never draw onto the game buffer.
local padExpiry, padMask, penX, penY = 0,0,-1,-1
local buttons={"up","down","left","right","A","B","X","Y","L","R","start","select"}
local function manualPad()
 local f=io.open(root.."pad.in","rb")
 if f then
  local mask,x,y=f:read("*n","*n","*n")
  f:close()
  os.remove(root.."pad.in")
  if mask and x and y then
   if x>=0 or mask~=0 then resumeScent=nil end
   -- A player may already have opened the exact same move picker.
   -- Accept only X, A, A, Down from Continue. No movement, extra menus,
   -- touchscreen actions or prior field operations may reuse this route.
   if lab and lab.ptTeam and not lab.menu and x<0 and mask~=0 then
    local index=lab.ptNav or 0
    if mask~=padMask then
     if mask==({64,16,16,2})[index+1] then lab.ptNav=index+1
     else lab=nil end
    end
   elseif x>=0 or (mask~=0 and (mask>15 or not keepDoor() or (savedPedestal(lab.location) and mask~=1))) then lab=nil end
   padMask,penX,penY=mask,x,y
   padExpiry=os.clock()+0.20
  end
 end
 if padExpiry<=os.clock() then padMask=0;penX=-1 end
 local keys={}
 for i,key in ipairs(buttons) do keys[key]=bit.band(padMask,2^(i-1))~=0 end
 joypad.set(keys)
 stylus.set({touch=penX>=0,x=math.max(0,penX),y=math.max(0,penY)})
end
-- Use the game's own Save command. Only send confirmation on a recognized
-- report screen. A trial to open the field menu must not advance a battle
-- or a conversation if a report cannot be started.
local function fieldSave()
 if job or opening or test then return "BUSY" end
 if not pcall(state) then return "FIELD" end
 local image
 local function pixel(x,y,r,g,b)
  local i=13+4*(x+y*256)
  local a,c,d=image:byte(i,i+2)
  return a and math.abs(a-r)<=6 and math.abs(c-g)<=6 and math.abs(d-b)<=6
 end
 local function step(key,frames,x,y)
  setSpeed("maximum")
  for i=1,frames do
   if i==frames-2 then setSpeed("nothrottle") end
   joypad.set(key and {[key]=i<=4} or {})
   stylus.set({x=x or 0,y=y or 0,touch=x~=nil and i<=4})
   advanceFrame()
  end
  image=gui.gdscreenshot()
 end
 -- Sinnoh: locate the orange cursor and the blue notebook with orange
 -- pencil. Menu height and the highlighted entry vary with game progress.
 local function row()
  for x=111,175,8 do
   for y=7,175,24 do
    if pixel(x,y+7,255,109,20) and pixel(x+42,y,255,109,20) and pixel(x+42,y+24,255,109,20) then
     -- The selected icon grows for a few frames before settling.
     local orange,blue=0,0
     for dx=4,26 do for dy=2,15 do
      if dx<=14 and pixel(x+dx,y+dy,255,109,0) then orange=orange+1 end
      if dx>=13 and pixel(x+dx,y+dy,0,166,255) then blue=blue+1 end
     end end
     return orange>=5 and blue>=6
    end
   end
  end
 end
 -- Johto: the enabled touch button has a white background. Its disabled
 -- (dimmed) counterpart is also visible during some events.
 local function button()
  for x=44,204,80 do
   for y=227,347,40 do
    if pixel(x-9,y-7,41,140,82) and pixel(x-6,y-9,41,140,82)
     and pixel(x-1,y-9,41,140,82) and pixel(x+5,y-3,148,214,189)
     and pixel(x-15,y-6,255,255,255) and pixel(x,y,255,255,255) then return x,y end
   end
  end
 end
 local function report()
  if g.hg then return pixel(15,207,239,148,66) and pixel(12,229,239,148,66)
    and pixel(46,206,74,74,74) and pixel(115,260,132,156,165) end
  return pixel(2,9,48,73,97) and pixel(4,9,73,97,121) and pixel(3,32,73,97,121)
    and pixel(10,7,255,255,255) and pixel(32,6,174,190,199)
 end
 local function yes()
  if not report() then return false end
  if g.hg then return pixel(223,274,247,0,0) and pixel(211,300,247,0,0)
    and pixel(212,279,255,255,255) and pixel(222,306,49,49,74) end
  for x=149,205,8 do
   if pixel(x,109,174,190,199) and pixel(x+5,110,89,89,81) and pixel(x+4,111,89,89,81)
    and pixel(x+2,110,255,255,255) and pixel(239,134,255,255,255) and pixel(219,139,73,97,121) then return true end
  end
  return false
 end
 local writing=false
 local function save()
  step(nil,6)
  if report() then return "FIELD" end
  if g.hg then
   local x,y=button()
   if not x then return "FIELD" end
   step(nil,52,x,y-192)
  else
   if row()==nil then step("X",52) end
   for i=1,10 do
    local selected=row()
    if selected==nil then return "FIELD" end
    if selected then break end
    step("up",17)
   end
   if not row() then return "MENU" end
   step("A",52)
  end
  for i=1,9 do if yes() then break end;step(nil,32) end
  if not yes() then return "PROMPT" end
  -- A new adventure may have no second confirmation. From here on do
  -- not roll back an in-progress cartridge write, even if it takes too long.
  writing=true
  step("A",76)
  local second=false
  for i=1,56 do
   if not report() then
    step(nil,48)
    if not report() then
     if g.hg then
      local x,y=button()
      if x and pixel(x-19,y-9,247,24,24) then step("B",22) end
     end
     return "DONE"
    end
   elseif not second and yes() then
    second=true;step("A",76)
   else step(nil,80) end
  end
  return "WAIT"
 end
 local before=savestate.create()
 savestate.save(before)
 local ok,result=pcall(save)
 if not writing then
  if not pcall(savestate.load,before) then ok=false end
 else lab=nil end
 release()
 if not ok then return "ERROR" end
 return result
end
-- Cancel only the party navigation the current job owns. Preserve actual
-- field RNG draws and never load a snapshot or press A on the way out.
local function leaveSummary(j)
 if not j or j.boot or j.raw or j.tune or j.follow or not (j.chat or j.wildChat) then return end
 if j.input and j.input>=(j.wildChat and 780+16*(g.scentExtra or 0) or 424) then return end
 if not j.menuSite or ids()~=j.trainer or locationKey(data())~=j.menuSite then return end
 setSpeed("maximum")
 for t=0,431 do
  joypad.set({B=t>=24 and t%60<4})
  advanceFrame()
 end
 if j.wildChat and ids()==j.trainer and locationKey(data())==j.menuSite then
  resumeScent={kind=j.kind,site=j.menuSite,trainer=j.trainer}
 end
end
-- A stopped wild job came from the field move picker. Reopen it only on
-- another read of the same method, and only until the first manual input.
local function resumeMove(kind)
 local pending=resumeScent
 resumeScent=nil
 if not pending or kind~=pending.kind or ids()~=pending.trainer or locationKey(data())~=pending.site then return end
 setSpeed("maximum")
 for t=0,scentFrames(false)-1 do scentMenu(t,false);advanceFrame() end
 release()
 if ids()~=pending.trainer or locationKey(data())~=pending.site then error("SEED_CHANGED") end
end
local deliveries={}
local function handle(op)
 local keep4=false
 if op:match("^BEGIN ") and op:sub(-6)==" KEEP4" then
  keep4=true;op=op:sub(1,-7)
 end
 if op=="ABORT_WILD" or op=="CANCEL_WILD" or op=="CANCEL_WILD_EXIT" then
  if wildGuard4.pending or wildGuard4.keep(job) then return wildGuard4.take() end
  op=op=="ABORT_WILD" and "UNDO" or op=="CANCEL_WILD_EXIT" and "STOP_EXIT" or "STOP"
 elseif wildGuard4.pending then
  if op=="STATUS" then return wildGuard4.take() end
  if op=="UNDO" then error("WILD_KEPT") end
  if op=="STOP" or op=="STOP_EXIT" or op=="LOAD" or op=="FIELD_SAVE" or
     op=="ID_LOAD" or op:match("^BEGIN ") or op:match("^SNAP ") or op:match("^WALK ") then wildGuard4.pending=nil end
 end
 if op=="FIELD_SAVE" or op=="LOAD" or op=="ID_LOAD" or op:match("^WALK ") or op:match("^BEGIN ") or op=="MUSIC_MENU" then resumeScent=nil end
 if op=="FIELD_SAVE" then return fieldSave() end
 local store=op:match("^DELIVERY_SAVE ([1-8])$")
 if store and job and job.kind=="Delivery" and job.raw and result(job)==job.raw then
  local m=savestate.create()
  savestate.save(m)
  deliveries[store]={state=m,raw=job.raw,count=job.original}
  return "OK"
 end
 local retrieve=op:match("^DELIVERY_RESTORE ([1-8])$")
 if retrieve and not job and not opening and deliveries[retrieve] then
  local d=deliveries[retrieve]
  savestate.load(d.state)
  job={kind="Delivery",original=d.count,raw=d.raw,heartbeat=os.time(),frames=0,advance=0,goal=0,input=1}
  if result(job)~=d.raw then undo("SEED_CHANGED");error("SEED_CHANGED") end
  return d.raw
 end
 local name=op:match("^VIEW (SP4_%x+)$")
 if name then
  if view then view:close() end
  view=assert(io.open([[\\.\pipe\]]..name,"wb"))
  return "VIEW"
 end
 local button,x,y,t=op:match("^INTROKEY (%a+) (%d+) (%d+) (%d+)$")
 if button then
  if opening or job or test or openResult~="NEW" or tonumber(t)>155 or tonumber(x)>255 or tonumber(y)>191 then error("INVALID") end
  setSpeed("maximum")
  for i=1,tonumber(t) do
   joypad.set({[button]=button~="pen" and button~="none" and i<=4})
   stylus.set({x=tonumber(x),y=tonumber(y),touch=button=="pen" and i<=5})
   advanceFrame()
  end
  release()
  return "OK"
 end
 if op=="TEMPLE" and g.code=="CPUJ" and not job and not opening then
  local p=data()+0x14
  local function flag(n)
   return bit.band(memory.readbyte(p+0xfec+math.floor(n/8)),2^(n%8))~=0
  end
  local map=memory.readword(p+0x1280)
  local events={[321]={0x43,0x1209},[274]={0x44,0x1112},[510]={0x45,0x1123}}
  local gate=events[map]
  if gate then
   if memory.readword(p+0xdac+gate[1]*2)~=gate[2] then return "EVENT" end
   if map==510 and memory.readword(p+0xdac+2*0x118)~=1 then return "STAIRS" end
   return "READY"
  end
  local ruin=({[588]=0x69,[590]=0x6a,[592]=0x6b})[map]
  if map==283 and flag(0x11a) then return "READY" end
  if not ruin and map~=283 then error("INVALID") end
  local header="TITANS"
  if ruin then
   if not flag(0x964) then return "LEAGUE" end
   local dots=memory.readword(p+0xdac+ruin*2)
   if dots==0x118 or dots==0x122 then return "ENDED" end
   if dots<0x104 then return "DOTS" end
   header="FATEFUL"
  end
  local count,ptr=party()
  if not count or count>6 then error("NOT_READY") end
  for i=1,count do
   local address=ptr+236*(i-1)
   if not validRecord(address) then return "BUSY" end
   header=header.." "..rawmon(address)
  end
  return header
 end
 if op=="TOWER_ROUTE" and g.hg and not job and not opening and memory.readword(data()+g.map)==217 then
  -- Four 20-byte roamer slots follow the player's two map history entries.
  local first=data()+0x68c4
  return "ROUTE "..memory.readbyte(first+4*20).." "..rd(first-4)
 end
 if op=="FREE_ROAM" and not job and not opening then
  local list={}
  for _,v in pairs(roamers()) do list[#list+1]=v:match("^%d+") end
  return "ACTIVE "..table.concat(list," ")
 end
 if op=="COINS" and g.hg and g.code:sub(-1)=="J" and not job and not opening then
  local p=data()+0x10
  for i=0,49 do
   local item=p+0x8d8+i*4
   if memory.readword(item)==444 and memory.readword(item+2)==1 then return tostring(memory.readword(p+0x84)) end
  end
  return "NONE"
 end
 local wanted=op:match("^RING_PANEL (%d+)$")
 if wanted and g.hg and g.code:sub(-1)=="J" and not job and not opening then
  local species=tonumber(wanted)
  if not (species==483 or species==484 or species==487) or not data() or party()~=1 then return "SITE" end
  local current=locationKey(data())
  local before=savedPedestal(current)
  local valid=lab and ids()==lab.trainer and (keepDoor() or (lab.ring==species and lab.location==current))
  if before then
   if species~=before then return "WRONG" end
   if not valid or lab.location~=current then return "SAVE" end
   if altarScreen()~="FIELD" then return "FIELD" end
   -- Reject the first few frames of an X-menu or a map transition, even
   -- while the previous field texture is still visible underneath.
   setSpeed("nothrottle")
   for i=1,30 do
    joypad.set({});stylus.set({x=0,y=0,touch=false});advanceFrame()
    if locationKey(data())~=current or altarScreen()~="FIELD" then release();return "FIELD" end
   end
   release()
  elseif not atRing(species) then return "SITE"
  elseif not valid then return "SAVE" end
  -- The first-time event blocks the exit. A verified Continue from one
  -- tile below the chosen pedestal is enough. Do not skip text or press A.
  if before then
   setSpeed("maximum")
   for i=1,10 do joypad.set({up=true});advanceFrame() end
   release()
  end
  local steady=0
  for i=1,420 do
   joypad.set({});stylus.set({x=0,y=0,touch=false})
   if i==1 or i%8==0 or steady>0 then
    if canConfirm(species) then
     steady=steady+1
     if steady==3 then release();return "READY" end
    else steady=0 end
   end
   if i%8==7 or steady>0 then setSpeed("nothrottle") else setSpeed("maximum") end
   advanceFrame()
  end
  release();return "PROMPT"
 end
 if op=="ALTAR" and g.hg and g.code:sub(-1)=="J" and not job and not opening then
  local p=data()+0x10+0xde4
  local q=data()+g.map
  local stage=memory.readword(p+0x1f6)
  if memory.readword(p+0x208)~=1 or (stage~=8 and stage~=13) then return "STORY" end
  if memory.readword(q)==521 and (memory.readword(q+8)~=13 or memory.readword(q+12)~=8) then return "DOOR" end
  return table.concat({"OK",memory.readword(p+18),memory.readword(p+0x206)}," ")
 end
 if op=="STORY" and g.hg and g.code:sub(-1)=="J" and not job and not opening then
  local p=data()+0x10
  local function flag(n)
   return bit.band(memory.readbyte(p+0x10c4+math.floor(n/8)),2^(n%8))~=0
  end
  local map=memory.readword(data()+g.map)
  if map==51 and memory.readword(p+0xde4+2*0x43)~=0x06f2 then return "EON" end
  if map==252 then
   if flag(0x10c) then return "TAKEN" end
   if not flag(0x10d) then return "KIYO" end
  end
  if map==203 and flag(0x95) or map==402 and flag(0x177) then return "TAKEN" end
  if map==505 then
   local stage=memory.readword(p+0xde4+2*0x131)
   if stage>=3 then return "TAKEN" end
   if stage==0 then return "OAK" end
  end
  return "READY"
 end
 if op=="FLUTE" and g.hg and g.code:sub(-1)=="J" and not job and not opening then
  local p=data()+0x10 -- start of the general save block in RAM
  if bit.band(memory.readbyte(p+0xbae7),4)==0 then return "RADIO" end
  -- Flags 0x118 (power restored) and 0x11f (EXPN card) share a byte.
  local story=memory.readbyte(p+0x10c4+0x23)
  if bit.band(story,1)==0 then return "POWER" end
  if bit.band(story,128)==0 then return "EXPN" end
  return "READY"
 end
 if op=="TOWER" and not g.dp and not g.hg and not job and not opening then
  local p=data()
  if memory.readword(p+g.map)~=356 then error("MAP") end
  -- The tower has its own interaction count, separate from lifetime statistics.
  return memory.readword(p+0xdc0+2*0x8a).." "..memory.readword(p+0xdc0+2*0x3e)
 end
 if op=="MUSEUM" and not g.dp and not job and not opening then
  local p=data()
  local t={memory.readword(p+g.map),memory.readword(p+g.map+8),memory.readword(p+g.map+12),memory.readbyte(p+g.count),memory.readword(p+0xf28),bit.band(memory.readbyte(p+0x100f),2),bit.band(memory.readbyte(p+0x1000),2)}
  if g.hg then
   t[5]=memory.readword(p+0xef2)
   t[6]=1
   t[7]=bit.band(memory.readbyte(p+0x10d4),2)
  end
  for n=0,164 do
   local a=p+(g.hg and 0x654 or 0x644)+n*4
   local item=memory.readword(a)
   if item>=99 and item<=105 and memory.readword(a+2)>0 then t[#t+1]=item end
  end
  return table.concat(t," ")
 end
 if op=="FOSSIL_LIST" and g.hg and not job and not opening then
  local p=data()
  local items={}
  for i=0,6 do
   local v=memory.readword(p+0xdf6+i*2)
   if v<99 or v>105 then break end
   items[#items+1]=v
  end
  return table.concat(items," ")
 end
 if op=="MUSEUM_BEFORE" and not job and not opening then
  savestate.save(6)
  if lab and not lab.route and ids()==lab.trainer and lab.location==locationKey(data()) then lab.recording={} else lab=nil end
  return "OK"
 end
 if op=="MUSEUM_UNDO" and not job and not opening then lab=nil;savestate.load(6);release();return "OK" end
 local home,mapId,way=op:match("^STRIDE (%d+) (%d+) (%a+)$")
 if home and (way=="right" or way=="left") and not job and not opening then
  local addr=data()+g.map
  local map=tonumber(mapId)
  local base=tonumber(home)
  local first=memory.readword(addr+8)
  setSpeed("maximum")
  for i=1,130 do
   local x=memory.readword(addr+8)
   if memory.readword(addr)~=map or math.abs(x-base)>9 then break end
   if (x>=base+4 and way=="right") or (x<=base-4 and way=="left") then break end
   if i>45 and x==first then break end
   joypad.set({[way]=true,B=true})
   advanceFrame()
  end
  joypad.set({left=false,right=false,B=false})
  for i=1,8 do advanceFrame() end
  release()
  return table.concat({memory.readword(addr),memory.readword(addr+8),memory.readword(addr+12),memory.readbyte(data()+g.count)}," ")
 end
 local direction,duration,idle=op:match("^WALK (%a+) (%d+) (%d+)$")
 if direction and not opening and not job then
  if lab and not lab.recording and not (keepDoor() and
   (not savedPedestal(lab.location) or direction=="up" or direction=="none") and
   (direction=="up" or direction=="left" or direction=="right" or direction=="down" or direction=="none")) then lab=nil end
  local addr=data()+g.map
  local map=memory.readword(addr)
  local steps,wait=tonumber(duration),tonumber(idle)
  if steps>90 or wait>90 then error("INVALID") end
  setSpeed("maximum")
  for i=1,steps+wait do
   recordMuseum(direction~="none" and i<=steps and direction)
   joypad.set({[direction]=direction~="none" and i<=steps})
   advanceFrame()
   if memory.readword(addr)~=map then break end
  end
  release()
  return table.concat({memory.readword(addr),memory.readword(addr+8),memory.readword(addr+12),memory.readbyte(data()+g.count)}," ")
 end
 local index=op:match("^MEMBER ([0-5])$")
 if index and not job and not opening then
  local count,ptr=party()
  if count and tonumber(index)<count then return rawmon(ptr+236*tonumber(index)) end
  return "-"
 end
 if op=="AUTO_SAVE" or op=="EXPORT_SAVE" then
  if opening or job then return "BUSY" end
  savestate.save(op=="EXPORT_SAVE" and 5 or 9)
  return "SAVED"
 end
 if op=="PING" then return "DS4" end
 if op=="SEED_BASE" then return tostring(lab and lab.frame and lab.frame-lab.delay or -1) end
 if (op=="RTC_BASE" or op=="RTC_SNAPSHOT") and frameClock then
  local base=lab and lab.frame and lab.frame-lab.delay or -1
  if op=="RTC_SNAPSHOT" then return base.." "..assert(snapshotFrame) end
  return base.." "..emu.framecount().." "..clock()
 end
 if op=="RTC_PROBE" and frameClock and not job and not opening then
  -- A DS clock read may be stale or span an update. Probe two more
  -- seconds in memory and restore both the movie frame and game state.
  local saved=savestate.create()
  local frame,seed,delay=emu.framecount(),rd(g.rng),rd(g.delay)
  savestate.save(saved)
  local ok,samples=pcall(function()
   setSpeed("maximum")
   local rows={}
   for t=1,192 do
    joypad.set({});stylus.set({touch=false,x=0,y=0})
    advanceFrame()
    if t%64==0 then rows[#rows+1]=emu.framecount().." "..clock() end
   end
   return table.concat(rows," ")
  end)
  release()
  savestate.load(saved)
  if rd(g.rng)~=seed or rd(g.delay)~=delay or emu.framecount()~=frame then error("SEED_CHANGED") end
  if not ok then error(samples) end
  return samples
 end
 if op=="GUIDE_SCREEN" or op=="PARK_SCREEN" then
  if job or opening then error("BUSY") end
  local map=memory.readword(data()+g.map)
  local tag=""
  if op=="PARK_SCREEN" then
   if not g.hg or map~=357 then error("PARK_ENTRY") end
   tag=" "..parkInfo(data()):match("^PARK %d+")
  end
  screenshot("screen.gd")
  return tostring(map)..tag
 end
 if op=="SCREEN" then screenshot("screen.gd");return "OK" end
 if op=="OPEN_STATUS" then
  if opening then
   opening.heartbeat=os.time()
   return opening.entered and "LOADING" or "INTRO"
  end
  return openResult or "IDLE"
 end
 if opening and op~="STOP" then error("BUSY") end
 if op=="OPEN SAVE" or op=="OPEN NEW" then
  if job or test or openResult then error("BUSY") end
  lab=nil
  -- Use the DS frame counter on the headless backend so that the Windows
  -- startup handshake cannot change the input phase at Continue.
  opening={frames=emu.stableBoot and (emu.framecount()-1)%12 or 0,fresh=op=="OPEN NEW",heartbeat=os.time()}
  setSpeed("maximum")
  return "INTRO"
 end
 if op=="HARBOR_RETRY" then
  if not job or not job.raw or not job.harbor or job.harbor>=4 or not lab or not lab.ready or lab.ready.kind~="Roamer" then return "NONE" end
  if not restorePosition(lab.ready) or locationKey(data())~=lab.location or party()~=job.original then undo("LAB_SEED");error("LAB_SEED") end
  job.harbor=job.harbor+1
  job.raw=nil;job.stable=0;job.previous=nil;job.heartbeat=os.time()
  job.input=-({0,7,19,39})[job.harbor]
  setSpeed("maximum")
  return "RETRY"
 end
 local correction,phase=op:match("^LAB_ADJUST (%-?%d+) (%d+)$")
 if correction then
  local adjust=tonumber(correction)
  if not job or not (job.raw or job.caseTurn) or not lab or not lab.counter or not lab.ready
    or not ((lab.route and job.kind=="Gift") or (lab.margin and (job.kind=="Fixed" or job.kind=="Starter" and memory.readword(data()+g.map)==342 or job.kind=="Delivery" and g.hg and memory.readword(data()+g.map)==157 or job.kind=="Gift" and ({[65]=job.species==175,[157]=job.species==175,[203]=true,[505]=true,[158]=true,[183]=true,[382]=true})[memory.readword(data()+g.map)])))
    or lab.counter.initial~=lab.ready.initial or math.abs(adjust)>4 or tonumber(phase)>(lab.lake and 127 or 9) then return "NONE" end
  if lab.lake and (not lab.counter.prior or not lab.counter.elapsed) then return "NONE" end
  local pickFrame=nil
  if job.kind=="Starter" then
   local c=lab.counter
   if not c.pick or adjust==0 then return "NONE" end
   if adjust>0 then c.hi=c.pick else c.lo=c.pick end
   if c.hi and c.lo then
    if c.hi-c.lo<=1 then return "NONE" end
    pickFrame=math.floor((c.lo+c.hi)/2)
   else
    pickFrame=math.max(0,c.pick-(adjust>0 and 1 or -1)*(c.jump or 2))
    c.jump=math.min(16,(c.jump or 2)*2)
    if pickFrame==c.pick then return "NONE" end
   end
  end
  local rewind=lab.counter
  if pickFrame then
   local c=rewind.near
   while c and c.at>=pickFrame do c=c.previous end
   if c then rewind=c end
  end
  if not restorePosition(rewind) or locationKey(data())~=lab.location or party()~=job.original then undo("LAB_SEED");error("LAB_SEED") end
  if lab.route and readyFossil()~=job.species then undo("LAB_ROUTE");error("LAB_ROUTE") end
  job.boot={loaded=job.frames-310,wanted=lab.counter.initial,step=lab.route and #lab.route+1,adjust=adjust,counter=lab.counter,pause=tonumber(phase)}
  if pickFrame then
   job.caseTurn=nil;job.boot.pickFrame=pickFrame;job.boot.from=job.frames-(rewind.at or 0);job.boot.adjust=0
  end
  if lab.lake and job.species==130 and lab.counter.prior and lab.counter.elapsed then
   local begin=lab.counter.prior
   job.boot.adjust=0;job.boot.pause=0;job.boot.from=job.frames
   job.boot.early=begin+math.floor((lab.counter.elapsed-begin)*tonumber(phase)/128)
  end
  job.raw=nil;job.input=nil;job.stable=0;job.previous=nil;job.heartbeat=os.time()
  if job.wordCode then job.words=phrase(job.wordCode) end
  job.menuRow=job.originalRow;job.seenField=nil;job.menuStart=nil
  lab.ready=nil
  setSpeed("maximum")
  return "RETRY"
 end
 local drift=op:match("^FIELD_RETRY (%-?[1-4])$")
 if drift or op=="FIELD_RETRY" then
  if not job or not job.raw or not job.fieldRun then return "NONE" end
  job.heartbeat=os.time()
  fieldRetry(job,tonumber(drift))
  if job then setSpeed("maximum") end
  return "RETRY"
 end
 -- A neutral checkpoint must precede the corrected input. Merely
 -- checking availability here never loads or authorizes it. BEGIN still
 -- validates and restores everything before delivering a real button.
 local localRun,localGoal=op:match("^FIXED_LOCAL RUN(%x+) (%d+)$")
 if localRun then
  if job and job.raw and job.token==localRun and job.scene and job.kind=="Fixed" then
   local pt=checkpoint
   while pt and pt.token==localRun do
    local d=tonumber(localGoal)-pt.advance
    if pt.site and d>0 and d<=48 then return "NEAR" end
    pt=pt.previous
   end
  end
  return "OUTSIDE"
 end
 local pressToken=op:match("^FIXED_PRESS RUN(%x+)$")
 if pressToken then
  return tostring(job and job.raw and job.token==pressToken and job.pressAt or 0)
 end
 if op=="STATUS" then
  if failure then error(failure) end
  if not job then error("NOT_RUNNING") end
  job.heartbeat=os.time()
  if job.caseTurn==99 then return "CASE_GAP" end
  if job.caseTurn then return "CASE_TURN "..job.caseTurn end
  if job.raw then return "DONE "..job.raw end
  if job.boot then
   if job.boot.loaded then
    if job.boot.after then return "WORK LOADING" end
    return "WORK TAKE"
   end
   if frameClock and job.boot.trigger and job.boot.trigger>lab.delay-lab.span then
    local total=job.boot.trigger+lab.span-lab.delay
    local done=math.min(total,math.max(0,rd(g.delay)+lab.span-lab.delay))
    return "WORK "..done.."/"..total.." "..job.frames.." FASTCLOCK"
   end
   return "WORK "..job.at:sub(-6).." RTC"
  end
  if job.wait then return "WORK "..job.at:sub(-6).." RTC" end
  if job.fieldRun then
   local r=job.fieldRun
   return "WORK "..math.min(job.field,r.n).."/"..job.field.." "..job.frames.." FAST"
  end
  if job.follow or job.tune then return "WORK 正在调整遗传判定，核对预约种子与待领状态" end
  if job.input and job.kind=="Generate" then return "WORK STEPS "..(job.steps and ((255-job.steps)%256) or "-") end
  if job.input and job.words and job.words.start and not job.words.finished then
   return "WORK PHRASE "..job.words.round
  end
  if job.input then return "WORK TAKE" end
  local progress="WORK "..job.advance.."/"..job.goal
  if job.kind=="Id" then return progress end
  local route=""
  if job.contact then
   local phase=job.dialAt and "D" or job.avoid and "R" or "W"
   route=" ~"..phase..job.calls..","..job.detours
  end
  return progress.." "..(job.played or 0).." "..(job.fine and "FINE" or "FAST")..(job.base and (" "..job.base) or "")..route
 end
 if op=="STOP" or op=="STOP_EXIT" then
  if op=="STOP" and job and (job.field or job.track or job.routeBooking or job.noSpin) and not job.raw then
   checkpoint=nil;resumeScent=nil;undo(nil);return "MANUAL"
  end
  if job and job.boot then lab=nil end
  checkpoint=nil
  if opening then finishOpen("STOPPED");return "MANUAL" end
  local stopped=job
  job=nil;failure=nil;os.remove(root.."stop-hunt");release()
  if op=="STOP_EXIT" then resumeScent=nil;return "MANUAL" end
  local ok,why=pcall(leaveSummary,stopped)
  release()
  if not ok then error(why) end
  return "MANUAL"
 end
 if op=="UNDO" then undo(nil);return "MANUAL" end
 if op=="CASE_KEEP" and job and job.kind=="Starter" and job.raw and lab and lab.margin==33 and lab.ready then
  assert(result(job)==job.raw and job.original==0 and lab.ready.kind=="Starter","LAB_SEED")
  local point=lab.case and lab.case.state or savestate.create()
  savestate.save(point)
  lab.case={state=point,initial=lab.ready.initial,draws=job.giftDraws,raw=job.raw,species=job.species,trainer=job.trainer}
  return "KEPT"
 end
 if op=="COMMIT" and job and job.raw then
  if result(job)~=job.raw then undo("SEED_CHANGED");error("SEED_CHANGED") end
  if job.harbor and job.at and lab and lab.ready then lab.ready.harbor=job.harbor end
  screenshot("hit.gd")
  savestate.save(8)
  local route=job.contact and (" "..job.calls.." "..job.detours) or ""
  checkpoint=nil;deliveries={};job=nil;failure=nil;release();return "MATCH"..route
 end
 if op=="IDENTITY" then
  local start=data()+g.id
  local function readName(address)
   local name={}
   for i=0,6 do
    local c=memory.readword(address+i*2)
    if c==65535 or c==0 then break end
    name[#name+1]=string.format("%04X",c)
   end
   return table.concat(name)
  end
  local hero=start-16
  local rival=g.code=="CPUJ" and (" "..readName(hero+0x2780)) or ""
  return ids().." "..memory.readbyte(start+8).." "..readName(hero)..rival
 end
 if job then error("BUSY") end
 if op=="HEATRAN_STAGE" and not g.dp and not g.hg and memory.readword(data()+g.map)==265 then
  return tostring(memory.readword(data()+0x14+0xdac+2*0x9e))
 end
 if op=="LEAVE_SCENT" then
  local origin=lab and lab.beforeScent
  if not origin or job or lab.menu==nil or ids()~=origin.trainer or locationKey(data())~=origin.site
     or rd(g.rng)%4294967296~=origin.openSeed or party()~=origin.original then return "MANUAL" end
  if not restorePosition(origin) then error("LAB_SEED") end
  lab.beforeScent=nil;lab.menu=nil;resumeScent=nil;checkpoint=nil
  release()
  return "FIELD"
 end
 local extra=op:match("^SCENT_MENU ([1-3])$")
 if op=="SCENT_MENU" or extra then
  g.scentExtra=not g.hg and tonumber(extra or "0") or 0
  if lab and lab.ptNav then
   local count,address=party()
   local team={}
   for i=0,(count or 0)-1 do team[i+1]=rawmon(address+i*236) end
   if lab.ptNav==4 and lab.ptTeam==table.concat(team) and hex(rd(g.rng))==lab.ptSeed and
      ids()==lab.trainer and locationKey(data())==lab.location then
    lab.menu=0;lab.ptNav=nil
   else lab=nil end
   return "SKIP"
  end
  local area=memory.readword(data()+g.map)
  if g.code=="CPUJ" and g.landSnap and (not lab or locationKey(data())~=lab.location) then
   -- A live snapshot can be on the field or already on the move.
   -- Use a reversible X probe and do not confirm an unknown screen.
   savestate.load(7)
   local here,owner=locationKey(data()),ids()
   setSpeed("maximum")
   local dex=false
   for t=0,scentFrames(false)-1 do
    if t==34 then setSpeed("nothrottle") end
    if t==49 then
     local img=gui.gdscreenshot()
     local function orange(x,y)
      local p=13+4*(x+y*256)
      local r,v,b=img:byte(p,p+2)
      return r and r>=246 and math.abs(v-105)<=7 and b<=24
     end
     setSpeed("maximum")
     dex=orange(159,14) and orange(201,7) and orange(201,31) and dexLabels4(img)
     if not dex and not (orange(159,38) and orange(201,31) and orange(201,55) and orange(248,43) and orange(170,42)) then
      savestate.load(7);release();return "SKIP"
     end
    end
    if dex and tap(t,50) then joypad.set({down=true}) else scentMenu(t,false) end
    advanceFrame()
   end
   release()
   if ids()~=owner or not samePatch4(here,locationKey(data())) then savestate.load(7);error("SEED_CHANGED") end
   return "READY"
  end
  if not lab or lab.menu or ids()~=lab.trainer or locationKey(data())~=lab.location then return "SKIP" end
  local start=rd(g.rng)%4294967296
  setSpeed("maximum")
  local area=memory.readword(data()+g.map)
  lab.marsh=not g.hg and not g.dp and area>=504 and area<=509 and bit.band(memory.readbyte(data()+0x112c),128)~=0
  local m=savestate.create()
  savestate.save(m)
  local origin={state=m,seed=start,trainer=lab.trainer,site=lab.location,original=party(),delay=rd(g.delay),frame=frameClock and emu.framecount()}
  for frame=0,scentFrames(lab.marsh)-1 do scentMenu(frame,lab.marsh);advanceFrame() end
  release()
  for i=0,64 do
   if start==rd(g.rng)%4294967296 and ids()==lab.trainer and locationKey(data())==lab.location then
    lab.menu=i;origin.openSeed=start;lab.beforeScent=origin
    return "READY"
   end
   start=nextseed(start)
  end
  savestate.load(7)
  lab=nil
  error("LAB_DRAWS")
 end
 if op=="LAB_RING" then
  if not lab or not g.hg or g.code:sub(-1)~="J" or ids()~=lab.trainer then return "NONE" end
  local p=data()
  local ring=memory.readword(p+0xdf4+18)
  local now=locationKey(p)
  if memory.readword(p+g.map)~=522 or party()~=1 or
    (ring~=483 and ring~=484 and ring~=487) then return "NONE" end
  if keepDoor() then
   local inside=savedPedestal(lab.location)
   if inside and (inside~=ring or not atRing(ring)) then return "NONE" end
   local value=lab.start
   for used=0,256 do
    if value==rd(g.rng)%4294967296 then
     lab.origin=lab.location;lab.location=now;lab.total=used;lab.ring=ring
     break
    end
    value=nextseed(value)
   end
  end
  if lab.ring~=ring or lab.location~=now or not atRing(ring) then return "NONE" end
  return "LAB "..lab.delay.." "..lab.span.." "..lab.total
 end
 if op=="LAB_CLOCK" then return emu.setclock and lab and frameClock and "YES" or "NO" end
 if op=="LAB_PATHS" then
  if not lab or not lab.paths or not lab.shift or lab.route or lab.margin then return "NONE" end
  if lab.ring then
   -- LAB_RING has already verified the walk from this save. The location
   -- after Continue and the location at the final choice are distinct.
   if not g.hg or g.code:sub(-1)~="J" or not lab.origin or not lab.total or lab.total<lab.shift
     or ids()~=lab.trainer or locationKey(data())~=lab.location or not canConfirm(lab.ring)
     then return "NONE" end
   if not lab.origin:match("^521,13,8,%d+,1$") and savedPedestal(lab.origin)~=lab.ring then return "NONE" end
  end
  return "PATHS "..hex(lab.start).." "..lab.shift.." "..lab.paths
 end
 if op=="LAB" or op=="LAB_SCENT" or op=="LAB_FIELD" or op=="LAB_LAKE" or op=="LAB_ROD" then
  if op=="LAB_SCENT" and (not lab or not lab.menu) then return "NONE" end
  if lab and ids()==lab.trainer and locationKey(data())==lab.location then
   -- Only reserve draws if the independent idle probe saw movement.
   -- NPCs at the Violet Center and Mart can draw even after a short idle probe.
   local area=memory.readword(data()+g.map)
   lab.margin=op=="LAB_FIELD" and not lab.route and ((area==158 or area==157 or area==65) and 12 or area==342 and 33 or 6) or nil
   lab.cast=nil
   if op=="LAB_ROD" then
    if not g.hg or area~=38 or lab.route then return "NONE" end
    -- Route 34 can use either two or three draws during the fade.
    -- Reserve a third only when summary playback can supply it.
    if lab.shift==2 or lab.shift==3 then lab.cast=2 end
   end
   lab.lake=op=="LAB_LAKE"
   if lab.lake then
    if not g.hg or area~=88 or lab.route then return "NONE" end
    -- The Lake of Rage NPC draws arrive in pairs four frames apart.
    -- Prefer the observed end of a pair. A different seed can shift it.
    local finish=math.max(13,lab.shift+4)
    lab.margin=finish+(1-finish%2)-lab.shift
   end
   return "LAB "..lab.delay.." "..lab.span.." "..((lab.total or lab.cast or lab.shift)+(lab.margin or 0)+(op=="LAB_SCENT" and lab.menu or 0))
  end
  return "NONE"
 end
 if op=="STARTER_SAVE" then
  local s=starter()
  savestate.save(7)
  return s
 end
 if op=="DAY_STEPS" and not job and not opening then
  local left=(255-rd(data()+g.daycare+468))%256
  return tostring(left==0 and 256 or left)
 end
 if op=="PACE CLOCK" and frameClock and lab and not job and not opening then
  -- The Continue menu runs much faster than the overworld. Benchmark
  -- that screen, then restore the original field and RTC together.
  local seed,frame=rd(g.rng),emu.framecount()
  local current=savestate.create();savestate.save(current)
  local ok,sample=pcall(function()
   savestate.load(lab.state)
   local start
   setSpeed("maximum")
   for t=1,1088 do
    joypad.set({})
    advanceFrame()
    if t==64 then start=os.clock() end
   end
   return math.floor((os.clock()-start)*1000+0.5)
  end)
  savestate.load(current)
  release()
  if rd(g.rng)~=seed or emu.framecount()~=frame then error("SEED_CHANGED") end
  return ok and tostring(sample) or "0"
 end
 if (op=="PACE LAND" or op=="PACE SCENT" or op=="PACE WALK" or op=="PACE IDLE" or op=="PACE REST" or op=="PACE CHECK" or (g.hg and op=="PACE LAB")) and not job and not opening then
  -- Replay the menu exit and first turns at the original snapshot, or
  -- sample idle overworld time. No input or RNG change survives the probe.
  savestate.load(7)
  local base=rd(g.rng)
  local check=op=="PACE CHECK"
  local survey=op=="PACE LAND" or op=="PACE SCENT"
  local resting=op=="PACE REST" or op=="PACE SCENT"
  local observed=0
  if survey then
   g.fieldSample=nil
   local a=g.landSnap
   if not a or a.seed~=hex(base) or ids()~=a.trainer or a.team~=party() or a.site~=locationKey(data()) then
    release();error("SEED_CHANGED")
   end
  end
  local walk=resting or check or op=="PACE WALK"
  local warm=check and 255 or walk and 248 or 0
  local frames=survey and 600 or resting and 420 or check and 240 or walk and 216 or op=="PACE LAB" and 480 or 144
  local first,from=base,base
  local tracing=walk and not resting
  local previous,count,skips=base%4294967296,0,{}
  local duration
  local ok,answer=pcall(function()
   setSpeed("maximum")
   local began=os.clock()
   for t=0,warm+frames-1 do
    local keys={}
    if t<warm then
     if check then keys.B=tap(t,7) or tap(t,41) or tap(t,222)
     else keys.B=tap(t,0) or tap(t,32) or tap(t,200) end
    elseif resting then
     -- Match the menu exit but do not turn in the grass.
     keys={}
    elseif check then
     keys.right=(t-warm)%40<3
     keys.left=(t-warm)%40>=20 and (t-warm)%40<23
    elseif walk then
     keys.left=(t-warm)%36<3
     keys.right=(t-warm)%36>=18 and (t-warm)%36<21
    end
    joypad.set(keys)
    advanceFrame()
    if t<warm and first==base then first=rd(g.rng) end
    if t==warm-1 then from=rd(g.rng);if survey then previous=from%4294967296 end end
    if survey and t>=warm then
     local now=rd(g.rng)%4294967296
     if now~=previous then
      -- A burst in one tick is one observation, not a sustained rate.
      local cursor=previous
      for n=1,64 do cursor=nextseed(cursor);if cursor==now then break end end
      if cursor~=now then error("SEED_CHANGED") end
      previous=now;observed=observed+1
     end
     if t%30==0 and not samePatch4(locationKey(data()),g.landSnap.site) then error("SEED_CHANGED") end
    end
    -- Record two-draw field transitions only. A large jump can be a
    -- battle rather than a turn, so stop drawing conclusions there.
    if tracing then
     local current=rd(g.rng)%4294967296
     if previous~=current then
      local one=nextseed(previous)
      if one==current then count=count+1
      elseif nextseed(one)==current then
       if t>=warm then skips[#skips+1]=count+1 end
       count=count+2
      else
       -- A forced field battle can consume a large group of draws after
       -- the first two. Only report the exact open interval, never the
       -- whole tail, and require confirmation by the opposite turn.
       local nextDraw=nextseed(one)
       if t>=warm then
        for jump=3,128 do
         nextDraw=nextseed(nextDraw)
         if nextDraw==current then
          skips[#skips+1]=count..":"..(count+jump)
          break
         end
        end
       end
       tracing=false
      end
      previous=current
     end
    end
   end
   if survey and (not samePatch4(locationKey(data()),g.landSnap.site) or
     ids()~=g.landSnap.trainer or party()~=g.landSnap.team) then error("SEED_CHANGED") end
   duration=math.floor((os.clock()-began)*1000+0.5)
   return table.concat({hex(first),hex(from),hex(rd(g.rng)),frames,warm}," ")
  end)
  savestate.load(7)
  release()
  if rd(g.rng)~=base then error("SEED_CHANGED") end
  if not ok then error(answer) end
  if survey then
   if ids()~=g.landSnap.trainer or party()~=g.landSnap.team or locationKey(data())~=g.landSnap.site then error("SEED_CHANGED") end
   g.fieldSample={ticks=observed,scent=resting}
   return answer.." "..hex(rd(g.rng)).." FIELD "..observed
  end
  if op=="PACE IDLE" and g.code=="CPUJ" then return answer.." "..hex(rd(g.rng)).." "..duration end
  return answer.." "..hex(rd(g.rng))..(#skips==0 and "" or (" "..table.concat(skips," ")))
 end
 local snapkind=op:match("^SNAP (%a+)$")
 if snapkind then
  if snapkind=="Gift" then sealMuseum() elseif lab and (lab.recording or lab.route) then lab=nil end
  checkpoint=nil;deliveries={}
  resumeMove(snapkind)
  g.fieldSample=nil;g.landSnap=nil
  local result=snap(snapkind)
  if snapkind=="Grass" and not g.hg then
   local p=data()
   local area=memory.readword(p+g.map)
   local marsh=not g.dp and area>=504 and area<=509 and bit.band(memory.readbyte(p+0x112c),128)~=0
   if not marsh then
    g.landSnap={site=locationKey(p),trainer=ids(),team=party(),seed=hex(rd(g.rng))}
   end
  end
  snapshotFrame=frameClock and emu.framecount()
  return result
 end
 if op=="ID_LOAD" then lab=nil;savestate.load(7);return "ID "..rd(g.delay) end
 local words=op:match(" WORDS(%x+)$")
 if words then op=op:match("^(.-) WORDS%x+$") end
 local follow=op:match(" FOLLOW([1-9])$")
 if follow then op=op:match("^(.-) FOLLOW%d$") end
 local tune,tuneSlot=op:match(" TUNE([1-9])([1-6])$")
 if tune then op=op:match("^(.-) TUNE%d%d$") end
 local egg=op:match(" EGG(%x+)$")
 if egg then op=op:match("^(.-) EGG%x+$") end
 local retry=op:match(" TRY(%d+)$")
 if retry then op=op:match("^(.-) TRY%d+$") end
 local edge=op:match(" EDGE(%d+)$")
 if edge then op=op:match("^(.-) EDGE%d+$");edge=tonumber(edge) end
 local token=op:match(" RUN(%x+)$")
 if token then op=op:match("^(.-) RUN%x+$") end
 local pivot=op:match(" CAST(%d+)$")
 if pivot then op=op:match("^(.-) CAST%d+$");pivot=tonumber(pivot) end
 local after=op:match(" AFTER(%d+)$")
 if after then op=op:match("^(.-) AFTER%d+$");after=tonumber(after) end
 local still=op:match(" STILL$")
 if still then op=op:match("^(.-) STILL$") end
 local track=op:match(" TRACK(%d+)$")
 if track then track=tonumber(track);op=op:match("^(.-) TRACK%d+$") end
 local looking=op:match(" LOOK$")
 if looking then op=op:match("^(.-) LOOK$") end
 local draws=op:match(" DRAW(%-?%d+)$")
 if draws then op=op:match("^(.-) DRAW%-?%d+$");draws=tonumber(draws) end
 local field=op:match(" FIELD(%d+)$")
 if field then field=tonumber(field);op=op:match("^(.-) FIELD%d+$") end
 local entry=op:match(" ENTRY(%d+)$")
 if entry then op=op:match("^(.-) ENTRY%d+$");entry=tonumber(entry) end
 local targetClock=op:match(" TIME(%d+)$")
 if targetClock then op=op:match("^(.-) TIME%d+$") end
 local labSeed,labDelay=op:match(" LAB(%x+):(%d+)$")
 if labSeed then op=op:match("^(.-) LAB%x+:%d+$") end
 local at=op:match(" AT(%d+)$")
 if at then op=op:match("^(.-) AT%d+$") end
 local phone=op:match(" PHONE([1-6])$")
 if phone then op=op:sub(1,-8) end
 local preMenu=op:match(" CHAT[1-5][1-6] PREMENU$")~=nil
 if preMenu then op=op:sub(1,-9) end
 local lower,birdSlot=op:match(" CHAT([1-5])([1-6])$")
 local chat=lower~=nil
 if chat then op=op:sub(1,-8) end
 local kind,seed,goal,trainer,species=op:match("^BEGIN (%a+) (%x+) (%d+) (%x+) (%d+)$")
 local turnGrass=kind=="GrassTurn"
 if turnGrass then kind="Grass" end
 if kind then
  if phone and (not g.hg or (kind~="Fixed" and kind~="Gift" and kind~="Generate" and kind~="Grass" and kind~="Surf")) then error("PHONE") end
  local mixed=phone and (kind=="Grass" or kind=="Surf")
  local scene=token and not labSeed and not chat and not phone and not preMenu and
   (kind:sub(-3)=="Rod" or kind=="Grass" or kind=="Surf" or kind=="Starter" or kind=="Fixed" or kind=="Gift" or kind=="Egg" or kind=="Roamer")
  local eggRun=kind=="Generate" and egg and token and not labSeed
  local callRun=token and phone and not labSeed and (kind=="Fixed" or kind=="Gift")
  if preMenu or (not chat and not mixed and not scene and not eggRun and not callRun) then token=nil end
  if pivot and (not scene or kind:sub(-3)~="Rod" or pivot>=tonumber(goal)) then error("INVALID") end
  local c=checkpoint
  local resume=scene and c and c.token==token and c.site
  local recast=resume and c.atCast and not pivot and tonumber(goal)==c.advance
  if resume and not recast then
   -- Avoid the last few draws when the observed trigger cost changed.
   local guard=(kind=="Grass" or kind=="Surf") and 1 or 5
   while c and c.previous and (tonumber(goal)-c.advance<guard or pivot and c.advance>pivot) do
     if retry and kind=="Fixed" and c.previous.advance<tonumber(goal)-48 then break end
     c=c.previous
    end
  end
  -- A measured trigger correction can put the new action before the
  -- newest checkpoint. Try the next earlier point for this exact run.
  -- Validate the restored seed, trainer, party, position and emulated
  -- clock for each candidate. Never carry a failed load into the game.
  local attempted=false
  while c do
   if not token or token~=c.token or tonumber(phone)~=c.phone or kind~=c.kind or seed~=c.origin
       or trainer~=c.trainer or tonumber(species)~=c.species or tonumber(lower)~=c.lower
       or tonumber(birdSlot)~=c.birdSlot then c=nil;break end
   local fits=c.egg and c.egg==egg and tonumber(goal)==c.advance
       or not c.egg and ((recast and c.atCast and tonumber(goal)==c.advance) or tonumber(goal)>c.advance)
   if fits and (not pivot or c.advance<=pivot) then
    attempted=true
    local ok,valid=pcall(restorePosition,c)
    if ok and valid then break end
   end
   c=c.previous
  end
  if not c and attempted then
   checkpoint=nil;savestate.load(7);release()
   error(kind=="Fixed" and scene and "STALE_POINT FIXED_CHECK" or "STALE_POINT")
  end
  -- A distant leftover is not a local recovery, even if it still
  -- belongs to the same run. Never silently repeat a long fixed wait.
  if retry and kind=="Fixed" and scene and c and tonumber(goal)-c.advance>48 then
   checkpoint=nil;savestate.load(7);release();error("STALE_POINT FIXED_RANGE")
  end
  -- Never start another full fishing pass. Check this even when no
  -- checkpoint survived, and before any controls or fast-forward are sent.
  if retry and not labSeed and kind:sub(-3)=="Rod" and tonumber(goal)>48
     and (not c or c.advance<tonumber(goal)-48) then
   checkpoint=nil;savestate.load(7);release();error("STALE_POINT")
  end
  if (resume and (not c or pivot and c.advance>pivot)) or (retry and not c and (scene or eggRun or callRun or token and (mixed or chat))) then
   c=nil
   checkpoint=nil;savestate.load(7);release()
   if tonumber(goal)>48 or eggRun or callRun then
    if kind=="Fixed" and scene then error(resume and "STALE_POINT FIXED_RANGE" or "STALE_POINT FIXED_NONE") end
    error("STALE_POINT")
   end
  end
  if edge and not (retry and scene and kind=="Fixed" and c and c.at and c.site and edge>=c.at and edge-c.at<=49*1801) then
   checkpoint=nil;savestate.load(7);release();error("STALE_POINT FIXED_CLOCK")
  end
  checkpoint=c
  if not c then
   savestate.load(7)
   if kind~="Id" and (hex(rd(g.rng))~=seed or ids()~=trainer) then error("SEED_CHANGED") end
  end
  if kind=="Starter" then starter() end
  failure=nil;os.remove(root.."stop-hunt")
  local ok,old=pcall(ids)
  job={kind=kind,keep4=keep4,phone=tonumber(phone),at=at,token=token,origin=seed,trainer=trainer,base=c and c.advance,initialMt=rd(g.rng+4),seed=c and c.seed or tonumber(seed,16),goal=tonumber(goal),species=tonumber(species),original=party(),
   walk=(kind=='Grass' or kind=='Surf') and tonumber(goal)>0 and not chat,chat=chat and kind~='Grass' and kind~='Surf',
   wildChat=chat and (kind=='Grass' or kind=='Surf'),lower=tonumber(lower),birdSlot=tonumber(birdSlot),spacing=g.hg and 12 or g.dp and 10 or 8,
   index=rd(g.idx),delay=rd(g.delay),oldid=ok and old or "",advance=c and c.advance or 0,frames=0,last=0,stable=0,
   rod=kind:sub(-3)=="Rod",battle=kind:sub(-3)=="Rod" or kind=="Grass" or kind=="Surf" or kind=="Fixed",prevEnemy=enemy(),heartbeat=os.time()}
  job.checkPoint=looking and kind=="Starter" and labSeed and lab and lab.margin==33
  if still then
   if not g.validField(job,false) or turnGrass or not job.walk or labSeed then undo("SEED_CHANGED");error("SEED_CHANGED") end
   job.noSpin=true
  end
  if turnGrass then
   job.turnGrass=true;job.walk=false;job.chat=chat;job.wildChat=false
   if track then
    if not g.validField(job,true) or labSeed or track<8 or track>128 or job.goal<1 then undo("SEED_CHANGED");error("SEED_CHANGED") end
    job.track=track;job.fieldSite=locationKey(data())
   end
  end
  if draws then
   local map=memory.readword(data()+g.map)
   local case=lab and lab.margin==33 and kind=="Starter" and not g.hg and not g.dp and map==342 and job.original==0
   local gift=lab and lab.margin==12 and kind=="Gift" and job.species==175 and not g.dp and map==(g.hg and 157 or 65)
   if not labSeed or not (case or gift) or draws==0 or draws<(gift and -lab.margin or 1) or draws>48 then undo("LAB_SEED");error("LAB_SEED") end
   job.giftDraws=draws
  end
  if after and (not labSeed or kind~="Starter" or g.code~="CPUJ" or not frameClock or after<1 or after>12000) then undo("LAB_SEED");error("LAB_SEED") end
  if labSeed then
   if kind=="Grass" and not g.hg then
    job.routeBooking=g.validField(job,false)
   end
   if field then
    if not g.validField(job,true) or field<1 or field>256 or draws or entry or after then undo("LAB_SEED");error("LAB_SEED") end
    job.field=field
   end
   if job.rod then job.castBird=job.chat;job.chat=false end
   local d=tonumber(labDelay)
   if (not job.battle and kind~="Starter" and kind~="Roamer" and kind~="Fixed" and kind~="Gift" and kind~="Generate" and kind~="Delivery" and kind~="Egg") or not lab or trainer~=lab.trainer or lab.location~=locationKey(data()) or not at or #at~=14 or d<lab.delay+64 or d>65000 or job.goal~=0 then
    undo("LAB_SEED");error("LAB_SEED")
   end
   if (kind=="Grass" or kind=="Surf") and not turnGrass then
    if not lab.menu then undo("LAB_SEED");error("LAB_SEED") end
    job.walk=true;job.marsh=lab.marsh
   end
   if entry then
    if not g.hg or not lab.paths or lab.route or lab.margin or entry<1 or entry>64 then undo("LAB_SEED");error("LAB_SEED") end
    job.arrival=entry
   end
   if lab.ring then
    if kind~="Gift" or job.species~=lab.ring then undo("LAB_SEED");error("LAB_SEED") end
    job.altar=true;job.entry=true;job.pedestal=savedPedestal(lab.origin)
   end
   if lab.route and (kind~="Gift" or job.species~=lab.pending) then undo("LAB_ROUTE");error("LAB_ROUTE") end
   if kind=="Starter" and lab.margin==33 and frameClock and not after and lab.case and
      lab.case.initial==labSeed and lab.case.trainer==job.trainer and lab.case.species==job.species and lab.case.draws==job.giftDraws then
    savestate.load(lab.case.state)
    if result(job)~=lab.case.raw then undo("SEED_CHANGED");error("SEED_CHANGED") end
    job.raw=lab.case.raw
    return "STARTED"
   end
   if not field and not after and lab.ready and lab.ready.kind==kind and lab.ready.initial==labSeed and lab.ready.castBird==job.castBird and lab.ready.giftDraws==job.giftDraws and restorePosition(lab.ready) then
    job.input=0
    if g.hg and job.walk and retry then
     local adjust=({-24,7})[tonumber(retry)]
     if adjust and adjust<0 and lab.ready.earlier then
      if not restorePosition(lab.ready.earlier) or locationKey(data())~=lab.location then undo("LAB_SEED");error("LAB_SEED") end
      job.input=-32-adjust
     elseif adjust then job.input=-math.abs(adjust) end
    end
    if lab.ready.harbor then
     job.harbor=lab.ready.harbor;job.input=-({0,7,19,39})[job.harbor]
    end
   else
    lab.ready=nil;lab.counter=nil
    savestate.load(lab.state)
    if targetClock then
     if not frameClock or not emu.setclock or #targetClock~=14 or not emu.setclock(targetClock) then undo("LAB_RTC");error("LAB_RTC") end
    end
    if rd(g.rng+4)~=lab.initial then undo("LAB_SEED");error("LAB_SEED") end
    job.boot={wanted=labSeed,trigger=d-lab.span,initial=lab.initial,after=after}
   end
  end
  if (job.chat or job.wildChat) and not labSeed then job.menuSite=locationKey(data()) end
  job.retry=tonumber(retry) or 0
  if g.code=="CPUJ" and kind=="Grass" and job.wildChat and not token and job.retry>0 and g.validField(job,false) then
   job.slowSummary=true;job.spacing=22
  end
  job.scene=scene;job.pivot=pivot;job.callRun=callRun;job.edge=edge
  if scene then
   job.site=locationKey(data())
   if c and c.site then
    job.frames=job.walk and 247+walkOffsets[job.retry+1] or c.at-1
    job.last=job.frames+1-c.quiet;job.idleDraws=c.idleDraws
    job.original=c.original;job.prevEnemy=c.prevEnemy
    -- Future points use the resumed route's frame counter.
    if job.walk then c.at=job.frames+1 end
   end
  end
  if c and c.cursor then
   job.frames=job.wildChat and 248 or 436
   job.last=job.frames;job.summaryStart=job.frames;job.nextSwitch=job.frames+1
    job.regular=c.regular or job.spacing;job.spacing=c.spacing or job.spacing
    job.single=c.single;job.fastPage=c.fastPage;job.alternate=c.alternate
    job.streak=c.streak;job.lastHit=c.lastHit;job.pending=c.pending
    job.triedPage=true;job.cursor=c.cursor;job.original=c.original;job.prevEnemy=c.prevEnemy
   job.retry=0
  end
  if job.phone and job.walk then
   job.contact=job.phone;job.detours=0;job.calls=0
   if c then
    -- This point is in the field with the move menu already closed.
    job.frames=248+walkOffsets[job.retry+1]
    job.last=job.frames
   end
   -- Start farther from a long target, leaving room for two calls.
   local ranges=job.goal>=100 and {4,2,3,1,5,6,7,8,9,10} or {2,3,4,1,5,6,7,8,9,10}
   job.dialRange=ranges[job.retry+1] or 2
  end
  if tune or follow then
   if not g.hg or g.code:sub(-1)~="J" or kind~="Generate" or not labSeed or not egg or (tune and job.original<2) or (not job.boot and memory.readword(data()+g.map)~=38) then
    undo("LAB_SEED");error("LAB_SEED")
   end
   job.follow=tonumber(follow);job.tune=tonumber(tune);if tune then job.birdSlot=tonumber(tuneSlot) end;job.tuneSeed=labSeed
  end
  job.wantedEgg=egg;job.eggRun=eggRun;job.sourcePhone=tonumber(phone)
  if c and c.egg then job.phone=nil;job.input=0 end
  if job.rod then
   job.reaction=({5,9,3,14,19})[job.retry%5+1]
  end
  if kind=="Roamer" then
   job.beforeRoam=roamers()
   if g.hg and g.code:sub(-1)=="J" and memory.readword(data()+g.map)==362 then
    local q=data()+g.map
    if memory.readword(q+8)~=7 or memory.readword(q+12)~=11 or memory.readword(data()+0x10+0xde4+0x260)~=1 then
     undo("HARBOR");error("HARBOR")
    end
    job.releaseStep="down";job.releaseLength=18;job.harbor=job.harbor or 1
   elseif g.hg and memory.readword(data()+g.map)==217 then
    if (job.species~=0 and job.species~=243 and job.species~=244) or job.beforeRoam[0] or job.beforeRoam[1] then undo("TOWER_RELEASE");error("TOWER_RELEASE") end
    local q=data()+g.map
    local x,z=memory.readword(q+8),memory.readword(q+12)
    if x==22 and (z==16 or z==17) then job.releaseStep="left";job.releaseLength=27
    elseif x==21 and (z==16 or z==17) then job.releaseStep="left"
    elseif x==19 and (z==16 or z==17) then job.releaseStep="right"
    elseif x==20 and z==15 then job.releaseStep="down"
    elseif x==20 and z==18 then job.releaseStep="up"
    else undo("TOWER");error("TOWER") end
   end
  end
  if kind=="Gift" and g.hg and g.code:sub(-1)=="J" then
   local area=memory.readword(data()+g.map)
   if area==158 then
    if not words or #words~=16 then undo("PHRASE");error("PHRASE") end
    job.wordCode=words;job.words=phrase(words)
   elseif area==521 then
    job.altar=true;job.entry=true
   elseif area==522 then job.altar=true end
   local choices=({[402]={[255]=1,[258]=2},[183]={[23]=1,[27]=1,[147]=2},[382]={[133]=1,[137]=2}})[memory.readword(data()+g.map)]
   job.menuRow=choices and choices[job.species];job.originalRow=job.menuRow
  end
  if kind=="Delivery" then job.input=-job.goal end
  job.preMenu=preMenu and kind=="Fixed" and not g.hg and not g.dp
  if g.hg and kind=="Fixed" and job.species==250 then
   local p=data()+g.map
   local z=memory.readword(p+12)
   job.approach=memory.readword(p)==340 and memory.readword(p+8)==15 and z>=18 and z<=20
  end
  setSpeed("maximum")
  return c and c.advance>0 and ("RESUMED "..c.advance) or "STARTED"
 end
 if op=="MUSIC_MENU" and g.hg and g.code:sub(-1)=="J" and not job and not opening then
  local p=data()+0x10
  if bit.band(memory.readbyte(p+0xbae7),4)==0 then return "RADIO" end
  if memory.readbyte(p+0x15ef)~=1 then return "DEX" end
  local here,trainer=locationKey(data()),ids()
  local function valid()
   return ids()==trainer and locationKey(data())==here
  end
  setSpeed("maximum")
  for k=0,990 do
   if k%24==0 then
    local stop=io.open(root.."stop-hunt","rb")
    if stop then stop:close();release();error("CANCELLED") end
   end
   if tap(k,0) then stylus.set({x=42,y=155,touch=true})
   elseif tap(k,236) then stylus.set({x=81,y=174,touch=true})
   elseif tap(k,490) then stylus.set({x=32,y=64,touch=true})
   elseif tap(k,794) then stylus.set({x=227,y=174,touch=true})
   else stylus.set({x=0,y=0,touch=false}) end
   joypad.set({});advanceFrame()
  end
  if not valid() then savestate.load(7);release();return "MOVED" end
  for k=0,334 do scentMenu(k,false);advanceFrame() end
  release()
  if not valid() then savestate.load(7);return "MOVED" end
  lab=nil
  return "READY"
 end
 if op=="CASE_SITE" and g.code=="CPUJ" and not opening and not job then
  if not pcall(starter) then return "NONE" end
  return ids().." "..locationKey(data())
 end
 if op=="VERIFY_RETURN" and not opening and not job then
  -- Read at the rollback frame. On a moving map the next frame can
  -- already have consumed another draw by the time a READ would arrive.
  savestate.load(7)
  return state()
 end
 if op=="READ" then return state() end
 if op=="SAVE" then
  local before=state()
  savestate.save(7)
  return before
 end
 if op=="LOAD" then
  lab=nil
  if not test then
   state()
   local y=tonumber(clock():sub(1,2))
   if rd(g.rng)==0 or rd(g.rng+4)%65536==y then error("NOT_READY") end
  end
  savestate.load(7)
  return state()
 end
 if op=="RELEASE" then
  release()
  return "MANUAL"
 end
 if test and op=="CHECK" then
  local m=savestate.create()
  savestate.save(m)
  local a=state()
  joypad.set({A=true})
  stylus.set({x=120,y=80,touch=true})
  advanceFrame()
  local b=memory.readword(0x02001004)
  local pen=stylus.get().touch
  joypad.set({A=false})
  stylus.set({x=0,y=0,touch=false})
  advanceFrame()
  local c=memory.readword(0x02001004)
  local up=stylus.get().touch
  savestate.load(m)
  return table.concat({tostring(a==state()),b,c,tostring(pen),tostring(up)}," ")
 end
 error("INVALID")
end
local function post(file,text)
 local f=io.open(root..file..".tmp","wb")
 if not f then return end
 f:write(text);f:close()
 os.rename(root..file..".tmp",root..file)
end
post("connected","DS4")
while true do
 -- Throttle disk polling only, never the emulated input or RNG checks.
 local poll=not job or job.raw or job.caseTurn or job.fine or job.kind=="Id" or job.frames%12==0
 local f=poll and io.open(root.."cmd","rb")
 if f then
  local id,op=f:read("*l"),f:read("*l")
  f:close()
  if os.remove(root.."cmd") and id and id:match("^%x+$") then
   local ok,out=pcall(handle,op)
   post(id..".reply",(ok and "OK " or "ERR ")..tostring(out))
  end
 end
 if view then
  if opening or job then padMask=0;penX=-1;padExpiry=0
  else manualPad() end
 end
 if lab and lab.recording and not job then recordMuseum(false) end
 if opening or job then manualUntil=nil else manualTick() end
 if opening then
  if not pcall(openTick) then finishOpen("UNRECOGNIZED") end
 elseif job then
  local ok,err=pcall(tick)
  if not ok then undo(tostring(err)) end
 end
 advanceFrame()
end

