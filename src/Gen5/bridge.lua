-- Shiny Pilot Gen5. Memory access is read-only. All changes come from DS inputs.
local root,code=[==[__ROOT__/]==],"__CODE__"
local games={
 IRBJ={0x2216084,0x2234E20,0x226AB54,0x223D524}, IRAJ={0x22160A4,0x2234E40,0x226AB74,0x223D530},
 IRBO={0x2216224,0x2234FC0,0x226ACF4,0x223D6C4}, IRAO={0x2216244,0x2234FE0,0x226AD14,0x223D6D0},
 IREJ={0x21FF5B8,0x221E398,0x2258734}, IRDJ={0x21FF5D8,0x221E3B8,0x2258754},
 IREO={0x21FFC18,0x221E9F8,0x2258834}, IRDO={0x21FFC58,0x221EA38,0x2258874}}
local g=games[code]
local rng,id,foe,roam=g[1],g[2],g[3],g[4]
local bw=roam~=nil
local party,mt,bag,day=id-0x60C,rng-(bw and 0xED0 or 0xEF0),id-0x1014,id+(bw and 0x79EC or 0x78EC)
local rb,rw=memory.readbyte,memory.readword
local function rd(a) return memory.readdword(a)%4294967296 end
local function hex(v) return string.format("%08X",v) end
local function raw(a,n)
 local t={}
 for i=0,n-1 do t[i+1]=string.format("%02X",rb(a+i)) end
 return table.concat(t)
end
local function seed() return hex(rd(rng+4))..hex(rd(rng)) end
local function put(n,s)
 local tmp,path=root..n..".tmp",root..n
 local f=io.open(tmp,"wb")
 if not f then return false end
 local written=f:write(s)
 local closed=f:close()
 if not written or not closed then return false end
 os.remove(path)
 return os.rename(tmp,path)
end
local jobToken,jobFrames
local function check()
 local f=io.open(root.."cancel","rb")
 if not f then return end
 local owner=f:read("*l");f:close()
 if owner==jobToken or owner=="1" then os.remove(root.."cancel");error("STOP") end
end
local function snapshot()
 local c=emu.stableBoot and 0x23FFE0C or 0x2FFFE0C
 assert(string.char(rb(c),rb(c+1),rb(c+2),rb(c+3))==code,"BADGAME")
 local idx=rd(mt+2496)
 assert(idx<=624 and seed()~="0000000000000000","NOTREADY")
 local values={}
 for i=0,623 do values[i+1]=hex(rd(mt+i*4)) end
 local charm=0
 if not bw then
  for a=bag,bag+0x9e8,4 do if rw(a)==632 and rw(a+2)==1 then charm=1 end end
 end
 local function parent(a) if rd(a)==1 then return raw(a+4,136) end return "-" end
 -- The save block above can lag behind a walk or a map change. Read the
 -- overworld position separately, ignoring loads and in-between steps.
 local pos=id+(bw and 0x1A94C or 0x1CA4C)
 local map,px,py=-1,-1,-1
 if rw(pos)==rw(id+(bw and 0x1B020 or 0x1CDA0)) and rw(pos+4)==32768 and rw(pos+12)==32768 then
  map,px,py=rw(pos),rw(pos+6),rw(pos+14)
 end
 -- The phenomenon record belongs to the live overworld, not the saved coordinates.
 -- Map, X, height, Y, elevation (32 bits), kind and activity byte.
 local spot=id+(bw and 0x22058 or 0x23df0)
 local wx,wy=-1,-1
 if map>0 and rw(spot)==map and rw(spot+12)==0x106 then
  wx,wy=rw(spot+2),rw(spot+6)
 end
 -- The active field table can still belong to the previous season,
 -- e.g. before the next door transition after changing the RTC month.
 local encounter=map>0 and raw(id+(bw and 0x1B020 or 0x1CDA0)+40,232) or "-"
 return table.concat({seed(),hex(rd(id)),rb(party-4),idx,charm,rw(id+0x16c),rw(id+0x172),rw(id+0x17a),table.concat(values),parent(day),parent(day+228),rb(day+456),hex(rd(day+464))..hex(rd(day+460)),rb(id+11),rb(id+10),map,px,py,wx,wy,encounter}," ")
end
local view,nextView,fast=nil,0,false
-- Keep the PID and IV streams at Continue separate from the live ones.
-- A battle may consume many IV draws even if the player never changes tile.
local bootSample,entrySample,entryIndex
local function rememberEntry(boot)
 bootSample,entrySample,entryIndex=boot,seed(),rd(mt+2496)
end
local manualMult,autoMult,paceNext,speedCheckClock=1,8,0,0
local function syncSpeedMults()
 local now=os.clock()
 if now<speedCheckClock then return end
 speedCheckClock=now+0.25
 local f=io.open(root.."manual-speed-mult","rb")
 if f then local v=tonumber(f:read("*l") or "");f:close();if v==0 or v==1 or v==2 or v==4 or v==8 then manualMult=v end end
 local g=io.open(root.."auto-speed-mult","rb")
 if g then local v=tonumber(g:read("*l") or "");g:close();if v==0 or v==1 or v==2 or v==4 or v==8 then autoMult=v end end
end
local function paceMult(mult)
 if mult==2 or mult==4 or mult==8 then
  local now=os.clock()
  local dt=1.0/(60.0*mult)
  if paceNext==0 or now>paceNext+0.1 then paceNext=now+dt
  else
   while os.clock()<paceNext do end
   paceNext=paceNext+dt
  end
 end
end
local function speed(b)
 syncSpeedMults()
 local wantMode=b and (autoMult==1 and "normal" or autoMult==0 and "maximum" or "nothrottle")
  or (manualMult==1 and "normal" or manualMult==0 and "maximum" or "nothrottle")
 if b~=fast or currentSpeedMode~=wantMode then
  fast=b;currentSpeedMode=wantMode
  emu.speedmode(wantMode)
 end
end
local function paint()
 if view then view:write(gui.gdscreenshot());view:flush() end
end
-- Game frames are independent of RNG draws. A repeated beat file (or a
-- beat from a previous command) must never extend a dead command's lease.
local function frame(keys,x,y,forceRender)
 joypad.set(keys or {})
 stylus.set({touch=x~=nil and x>=0,x=math.max(0,x or 0),y=math.max(0,y or 0)})
 local render=forceRender or view and os.clock()>=nextView
 if render and fast then emu.speedmode("nothrottle") end
 emu.frameadvance()
 local activeMult=fast and autoMult or manualMult
 if activeMult>1 then paceMult(activeMult) end
 if jobToken then
  jobFrames=jobFrames+1
  if jobFrames%96==0 then put("pulse",jobToken.." "..jobFrames) end
 end
 if emu.stableBoot and not bootSample and emu.framecount()==20 then bootSample=seed() end
 if render then
  if fast then emu.speedmode("maximum") end
  nextView=os.clock()+(fast and 0.25 or 0.033)
  if view and not pcall(paint) then view=nil end
 end
end
local function reset()
 joypad.set({});stylus.set({touch=false,x=0,y=0});speed(false)
 nextView=0
end
local plainPath,branchFloor
local birds,chatter
local origin,active,marks,originView=nil,false,{},nil
local storm=nil
local function restore(goal,weather)
 assert(origin,"NOMOVE")
 local best
 if goal and (weather or not storm) then
  if branchFloor and goal<branchFloor then error("OVER@"..branchFloor) end
  if marks.anchor and marks.anchor.n<=goal then best=marks.anchor end
  for _,m in ipairs(marks) do
   if m.n<=goal and (not best or m.n>best.n) then best=m end
  end
 end
 if best then
  savestate.load(best.state)
  assert(seed()==best.seed,"DESYNC")
  return best.n
 end
 if weather then
  assert(storm,"NOMOVE")
  savestate.load(storm.state)
  assert(seed()==storm.seed,"DESYNC")
  return 0
 end
 savestate.load(7)
 assert(seed()==origin,"DESYNC")
 return 0
end
-- Retain a small set of complete states just before interaction. Never carry
-- them across reads, or cache the extra phase frames or the encounter itself.
-- Keep a wider rollback point outside the short ring. Otherwise saving
-- the last few draws can evict the only point before a required re-press.
-- Attaching it to marks keeps its lifetime local to the read or branch.
local function anchor(n)
 if marks.anchor and marks.anchor.n==n then return end
 local s=marks.anchor and marks.anchor.state or savestate.create()
 savestate.save(s)
 marks.anchor={n=n,seed=seed(),state=s}
end
local function remember(n)
 for _,m in ipairs(marks) do if m.n==n then return end end
 local state
 if #marks>=6 then
  -- Keep one earlier point for searches which walk backwards through a
  -- group of wild slots. Evict only the more distant neighbours first.
  table.sort(marks,function(a,b) return a.n<b.n end)
  local i=n-marks[1].n>(storm and 768 or 128) and 1 or 2
  if n<marks[1].n or marks[#marks].n-n>n-marks[i].n then i=#marks end
  state=table.remove(marks,i).state
 else state=savestate.create() end
 savestate.save(state)
 marks[#marks+1]={n=n,seed=seed(),state=state}
end
local function nextlow(v)
 return ((v%65536)*0x6c078965+(math.floor(v/65536)*0x8965%65536)*65536+0x269ec3)%4294967296
end
-- Count actual transitions of the LCG, including frames with zero or multiple calls.
-- With the standard press sequence, the unblocked BW storm produces a
-- roamer record after 436 video frames. The PID draw usually lines up with
-- the idle stream six frames earlier. Map that window to real RNG draws,
-- including zero/double draws. This is a forecast, never a successful hit.
local stormLead=430
local advanceRod
local idleWater=false
local missedCast
local function approach(goal,phase,moved,plan,confirming,fishing,walkTarget)
 local frames,still,prev=0,0,rd(rng)
 local base=moved
 local timeline=plan and {[0]=moved}
 local results,idx={},1
 local function record(to)
  while plan[idx] and plan[idx]<=to do
   local draw=plan[idx]
   local at=frames-stormLead
   local function count(t) return timeline[math.max(0,t)%(stormLead+4)] end
   if at<0 then results[idx]="EARLY"
   else
    -- Even a skipped idle draw has a measured interval for the key.
    -- These are alternate button timings for the same requested PID.
    local status=draw==to and "PRESS " or "GAP "
    results[idx]=status..count(at).." "..count(at-2).." "..count(at+2)
   end
   idx=idx+1
  end
 end
 if confirming then put("beat","CHECK "..goal) end
 local started=os.clock()
 while moved<goal do
  if frames%16==0 then check() end
  if not confirming and frames%120==0 then
   local fps=math.floor(frames/math.max(0.001,os.clock()-started)+0.5)
   -- The coarse approach stops before the actual step. Don't show its
   -- checkpoint as a finished encounter or restart the bar on a retry.
   if walkTarget and moved>=walkTarget then put("beat","WALK_CHECK 1")
   else put("beat",(walkTarget and "WALK " or "WAIT ")..moved.." / "..(walkTarget or goal).."   "..frames.." "..fps) end
  end
  local recast=fishing and (idleWater or still>=1300)
  if recast then
   check()
   put("beat","CAST "..moved.." / "..goal)
   local iv=rd(mt+2496)
   advanceRod()
   assert(rd(mt+2496)==iv,"CAST_CHANGED_IV")
   idleWater=true
  else
   frame()
  end
  frames=frames+1
  local v=rd(rng)
  if v==prev then
   still=still+1
   assert(not recast and (fishing or still<1300),"STILL")
  else
   local idle=still
   still=0
   local n=0
   repeat prev=nextlow(prev);n=n+1 until prev==v or n==2048
   assert(prev==v,"DESYNC")
   moved=moved+n
   if moved>goal and not plan then
    -- A multi-draw frame can skip a candidate. Keep progress for the next
    -- reachable one, without treating the skipped draw as a hit.
    if recast or frames>80 then remember(moved) end
    -- A fixed interaction can be retimed at the last video frame before
    -- a group of NPC draws. Preserve the final OVER token for other callers.
    if not recast and not confirming and not fishing and not branchFloor and not birds then
     error("GAP@"..(moved-n).."+"..idle.." OVER@"..moved)
    end
    error("OVER@"..moved)
   end
   local left=goal-moved
   local margin=storm and 1152 or 224
   if left<=margin and left+n>margin then anchor(moved) end
   if recast and (left<=24 or moved-base>=128) then
    remember(moved)
    base=moved
   elseif plan then
    local near=plan[idx]-moved
    -- One checkpoint per previous choice, and a closer one for the final
    -- choice. A forecast never contains A presses or a generated encounter.
    if (near<=512 and near+n>512) or (left<=384 and left+n>384) then remember(moved) end
   elseif frames>=80 and (left==0 or ((goal-base>96 or frames>2*(moved-base)) and
      ((storm and ((left<=512 and left+n>512) or (left<=128 and left+n>128))) or (fishing and left<=128 and left+n>128) or (left<=64 and left+n>64) or (left<=24 and left+n>24) or (left<=8 and left+n>8) or
       (left<=4 and left+n>4) or (left<=1 and left+n>1)))) then
    remember(moved)
   end
  end
  if plan then
   timeline[frames%(stormLead+4)]=moved
   if moved>=plan[idx] then record(moved) end
  end
 end
 if plan then return table.concat(results,";") end
 for i=1,phase do frame();assert(rd(rng)==prev,"OVER") end
 return seed()
end
-- NPCs keep their normal cadence in the field, and pause while X is open.
-- Observe the idle sequence around a single chosen PID. Use game frames
-- (not RNG advances) to locate when to open the party. A skipped draw is
-- reported as a gap, never as permission to continue to another shiny.
local function scentWindow(draw)
 active=true;speed(true)
 local lead=bw and 152 or 144
 local target=draw-3 -- lead check, encounter slot and level
 local base=restore(math.max(branchFloor or 0,target-192))
 if birds and not branchFloor and target-base>192 then
  put("beat","BIRD "..base.." / "..target)
  local from=chatter(target-128,base,true)
  if from then
   base=from;remember(from)
  else
   if birds.strict or (birds.hot and birds.hot.n-base>256) then error("BIRD_RETURN") end
   base=restore(base)
  end
 end
 local n,prev,frames,still=base,rd(rng),0,0
 local ring={}
 local changed=0
 local function record()
  ring[frames%(lead+12)]={n,frames-changed}
 end
 record()
 local function readTime(t)
  local v=ring[t%(lead+12)]
  return v[1].." "..v[2]
 end
 local arrived=nil
 local last=base
 local since=os.clock()
 while true do
  if n==target and not arrived then arrived=frames end
  if arrived and (n>target or frames-arrived>=8) then
   local high=n>target and frames-1 or frames
   local center=math.floor((arrived+high)/2)
   local lo=math.max(0,arrived-lead)
   local best=math.max(0,center-lead)
   if high<lead then return "EARLY" end
   put("beat","CHECK "..draw)
   return "PRESS "..readTime(best).." "..readTime(lo).." "..readTime(math.max(0,high-lead))
  end
  if n>target then return "GAP "..last.." "..n end
  if frames%16==0 then check() end
  if frames%120==0 then
   local fps=math.floor(frames/math.max(.001,os.clock()-since)+.5)
   put("beat","WAIT "..n.." / "..target.."   "..frames.." "..fps)
  end
  frame();frames=frames+1
  local v=rd(rng)
  if v==prev then
   still=still+1
   assert(still<1300,"STILL")
  else
   still=0
   local d=0
   repeat prev=nextlow(prev);d=d+1 until prev==v or d==2048
   assert(prev==v,"DESYNC")
   changed=frames;last=n;n=n+d
   local left=target-n
   if left<=224 and left+d>224 then anchor(n) end
   if frames>64 and ((left<=160 and left+d>160) or (left<=80 and left+d>80) or
      (left<=48 and left+d>48) or (left<=32 and left+d>32) or (left<=16 and left+d>16)) then
    remember(n)
   end
  end
  record()
 end
end

local valid={up=true,down=true,left=true,right=true,A=true,B=true,X=true,Y=true,L=true,R=true,start=true,select=true,wait=true}
local function sequence(s)
 local steps,total={},0
 for cmd in s:gmatch("[^;]+") do
  local k,n,m=cmd:match("^(%a+):(%d+):(%d+)$")
  local x,y
  if not k then x,y,n=cmd:match("^(%d+),(%d+):(%d+)$");x=tonumber(x);y=tonumber(y) end
  n=tonumber(n)
  assert(n and n>0 and (valid[k] or (x and x<=255 and y<=191)),"BAD_INPUT")
  total=total+n
  assert(total<=20000,"LONG_INPUT")
  steps[#steps+1]={k=k,n=n,m=tonumber(m) or 0,x=x,y=y}
 end
 return steps
end
local function nameCycles(n)
 for i=1,n do
  put("beat","NAME "..(i-1).." / "..n)
  local prev=rd(rng)
  local function play(k,frames,x,y)
   for j=1,frames do
    if j%16==1 then check() end
    frame(k and {[k]=true} or {},x,y)
   end
  end
  -- Decline, accept the unchanged spelling with the bottom-right button,
  -- then bring the original yes/no box back. Verify every individual call.
  play("B",4);play(nil,190);play(nil,4,200,173);play(nil,218);play("A",4);play(nil,85)
  assert(rd(id)==0 and rd(rng)==nextlow(prev),"DESYNC")
 end
 return seed()
end
-- Only after explicit confirmation perform menu saves on this session's copy.
local function boxCycles(n)
 assert((code=="IRBJ" or code=="IRAJ") and rw(id+0x16c)==391 and rb(party-4)==0,"NOTREADY")
 local function play(k,count,period,x,y)
  for j=1,count do
   if j%16==1 then check() end
   frame(k and (not period or (j-1)%period<3) and {[k]=true} or {},x,y)
  end
 end
 for i=1,n do
  put("beat","BOX "..(i-1).." / "..n)
  local prev=rd(rng)
  play("X",5);play(nil,125);play(nil,4,nil,56,94);play(nil,108)
  play("A",160,14);play(nil,180);play("B",120,14);play(nil,100)
  assert(rd(rng)==nextlow(prev) and rb(party-4)==0,"DESYNC")
 end
 return seed()
end
-- Only reel when the red exclamation mark in the white speech bubble
-- appears. Its vertical position changes as it bounces above the player.
local function bite()
 local img=gui.gdscreenshot()
 local function orange(i)
  local r,g,b=img:byte(i,i+2)
  return r>=230 and g>=43 and g<=105 and b<=35
 end
 local function white(i)
  local r,g,b=img:byte(i,i+2)
  return r>=235 and g>=235 and b>=235
 end
 for y=29,82 do
  for x=125,131 do
   local p=13+4*(y*256+x)
   if orange(p) and orange(p+4) and orange(p+2048) and orange(p+4096)
     and white(p+6144) and orange(p+7168) and white(p-12) and white(p+16) then return true end
  end
 end
 return false
end
-- A shortcut is the type of action, not the item's position in the bag.
-- BW and B2W2 keep different lists with different end markers.
local function rodShortcuts()
 local keys=id+(bw and 0x80ec or 0x2c48)
 local stop=bw and 25 or 255
 local found,count=false,0
 for j=0,(bw and 24 or 35) do
  local action=rb(keys+j)
  if action==stop then break end
  if action==4 then found=true end
  count=count+1
 end
 assert(found,"ROD_KEY")
 return count
end
-- The Japanese Y menu remembers the cursor and scrolls. Confirm its
-- SELECT > SHIFT heading, then the selected rod label, before pressing A.
local function menuMask(img,x0,y0,w,h,dark)
 local value=0
 for y=y0,y0+h-1 do
  for x=x0,x0+w-1 do
   local i=13+4*(y*256+x)
   local r,g,b=img:byte(i,i+2)
   local ink=(dark and math.max(r,g,b)<112) or (not dark and math.min(r,g,b)>180)
   value=(value*31+(ink and 1 or 0))%1000000007
  end
 end
 return value
end
local function rodMenu(key,frames)
 check()
 for i=1,frames do
  if i%16==1 then check() end
  frame(key and i<=4 and {[key]=true} or {},nil,nil,i>=frames-2)
 end
 local img=gui.gdscreenshot()
 -- DeSmuME may draw a slot message over the second row after a load.
 -- Wait for the header and an unobstructed list before navigating.
 local function clear()
  if menuMask(img,196,89,51,7,true)~=147487413 then return false end
  if bw then
   for y=118,133 do
    for x=4,24 do
     local i=13+4*(256*y+x)
     local r,g,b=img:byte(i,i+2)
     if r>225 and g<45 and b<45 then return false end
    end
   end
  end
  return true
 end
 for retry=1,65 do
  if clear() then break end
  check()
  for i=1,20 do frame({},nil,nil,i>=18) end
  img=gui.gdscreenshot()
 end
 assert(clear(),"ROD_MENU")
 for y=104,168,16 do
  local i=13+4*((y+7)*256+13)
  local r,g,b=img:byte(i,i+2)
  if b>150 and b>r+85 and b>g+75 and menuMask(img,20,y,85,16,false)==747378036 then return true end
 end
 return false
end
local function rodButton(settle)
 local count=rodShortcuts()
 if count==1 then return "Y" end
 if code:sub(-1)~="J" then error("ROD_REGION") end
 -- The menu wraps. Allow two additional steps if it ignored a key during opening.
 for i=1,count+2 do
  if rodMenu(i==1 and "Y" or "down",i==1 and (bw and 110 or 52) or (bw and 28 or 16)) then
   if not settle or rodMenu(nil,42) then return "A" end
   error("ROD_MENU",0)
  end
 end
 error("ROD_MENU")
end
local function cast(skip,fromSeed,settle)
 local button=rodButton(settle)
 for t=1,540 do
  if t%16==1 then check() end
  local scan=(not skip and t>=56 and t%5==0) or t==540
  frame(t<=4 and {[button]=true} or {},nil,nil,scan or (emu.stableBoot and t>=54 and t%5==4))
  if not skip and scan and bite() then return t end
 end
 -- A closed reel with a dialogue box differs from an unregistered rod.
 local img=gui.gdscreenshot()
 local function edge(x,y)
  local r,g,b=img:byte(13+4*(y*256+x),15+4*(y*256+x))
  return r>225 and g>225 and b>225
 end
 if edge(3,146) and edge(250,146) and edge(3,189) and edge(250,189) then
  if skip then return end
  -- Reuse this failed cast only if approach later proves the field is
  -- stationary and is still at the identical pre-cast seed.
  if idleWater or fromSeed==origin then
   local state=savestate.create()
   savestate.save(state)
   missedCast={state=state,seed=fromSeed}
  end
  error("EMPTY_BITE")
 end
 error("EMPTY_FISH")
end
-- A static shoreline can have no passive PID draws. Make a real cast
-- without reeling, cancel the result text, then measure actual draws.
-- No walking, saving, editing memory, or accepting an unverified menu.
advanceRod=function()
 if missedCast and missedCast.seed==seed() then
  savestate.load(missedCast.state)
  missedCast=nil
 else cast(true) end
 for j=1,2 do
  for i=1,74 do
   if i%16==1 then check() end
   frame(i<=4 and {B=true} or {})
  end
 end
end
-- Japanese BW/BW2 party picker. Detect the blue cursor independently of
-- the glyphs. Never confirm Summary or blindly confirm a field prompt.
local function picker()
 local img=gui.gdscreenshot()
 local function blue(y)
  local r,g,b=img:byte(13+4*(256*y+242),15+4*(256*y+242))
  return r<55 and b>110 and g>55 and b>r+80
 end
 local function pale(x,y)
  local r,g,b=img:byte(13+4*(256*y+x),15+4*(256*y+x))
  return r>211 and g>211 and b>211
 end
 if not pale(17,373) or not pale(123,371) then return 0 end
 if blue(300) then return 2 end
 if blue(276) then return 1 end
 return 0
end
local function openScent(relaxed)
 local function play(k,n,delay)
  for j=1,n+delay do
   if j%16==1 then check() end
   frame(k and j<=n and {[k]=true} or {},nil,nil,j>=n+delay-5)
  end
 end
 play(nil,0,relaxed and 16 or 4)
 local page=picker()
 if page==0 then
  play("X",relaxed and 7 or 4,relaxed and 140 or 104)
  -- First A enables keyboard selection on a fresh menu. On a previously
  -- used menu the same input can already open the party.
  play("A",4,relaxed and 160 or 115)
  play("A",4,relaxed and 220 or 175)
  page=picker()
  if page==0 then play("A",4,80);page=picker() end
 end
 -- The lower screen can still contain the dimmed party behind the menu
 -- for one or more render intervals, especially on the original BW core.
 -- Wait for Summary to actually appear before navigating. Never press
 -- Down twice when a stale frame still shows the first item.
 for n=1,8 do
  if page~=0 then break end
  play(nil,0,12);page=picker()
 end
 if page==1 then
  play("down",3,28)
  for n=1,8 do
   if picker()==2 then return true end
   play(nil,0,12)
  end
  return false
 end
 return page==2
end
-- Work from a field checkpoint. Never assume one menu press equals one draw.
local savedSeed,verified
chatter=function(goal,base,coarse,walking,density,shadow)
 local shadowIndex=shadow and rd(mt+2496)
 local shadowId=shadow and rd(id)
 local function play(k,n,x,y)
  for i=1,n do
   if i%16==1 then check() end
   frame(i<=3 and k and {[k]=true} or {},i<5 and x or nil,i<5 and y or nil,i==n and x~=nil)
  end
 end
 local function count(before,after)
  for i=0,256 do if before==after then return i end;before=nextlow(before) end
  return -1
 end
 local function open()
  local slot=birds.slot
  play("X",94);play(nil,155,60,44)
  play(nil,65,slot%2==1 and 60 or 195,39+48*math.floor((slot-1)/2))
  play(nil,155,200,84)
 end
 local function close()
  play("B",165);play("B",145);play("B",64)
 end
 local n,down
 local hot=birds.hot
 if hot and hot.n<=goal-8 and (hot.n>=base or goal-hot.n<=80) and
    (not density or hot.n+math.max(0,birds.tail or 0)+math.ceil(110*density)<goal) then
  savestate.load(hot.s)
  assert(seed()==hot.seed,"DESYNC")
  n,down=hot.n,hot.dir
 else
  local before=rd(rng)
  open()
  local start=count(before,rd(rng))
  if start<1 or start>goal-base then return nil end
  n=base+start
  down=birds.slot<rb(party-4)
 end
 local function step(settle)
  local prev=rd(rng)
  play(down and "down" or "up",settle and 22 or birds.delay or 16)
  down=not down
  local d=count(prev,rd(rng))
  -- The last animation can finish together with the next one when the
  -- input interval changes. Count both real calls, then let the existing
  -- final checkpoint correct an overshoot. Never credit a missed input.
  -- In a moving field a menu change can coincide with an NPC draw.
  -- Accept a third measured call only in the checked grass approach.
  -- On bridges a cry may coincide with ambient draws. Count the
  -- observed distance only, and stop if the team or IV cursor changed.
  if shadow and (rd(mt+2496)~=shadowIndex or rd(id)~=shadowId or rb(party-4)<birds.slot) then return false end
  if d<0 or d>(shadow and 3 or walking and 3 or 2) then return false end
  if d>=2 then birds.delay=math.max(18,birds.delay or 16) end
  n=n+d
  return true
 end
 local old=n
 if not step(true) or not step(true) or n<=old then return nil end
 local function advance(to)
  local stale,reported=0,n
  put("beat","BIRD "..n.." / "..goal)
  while n<to do
   local was=n
   if not step(to-n<=4) then return false end
   stale=was==n and stale+1 or 0
   if stale==3 then birds.delay=22 end
   if stale>=7 then return false end
   if n-reported>=16 then reported=n;put("beat","BIRD "..n.." / "..goal) end
  end
  return true
 end
 if density then
  -- Stop at the very first verified cry pair, close once and count the
  -- actual overworld tail. NPCs can spend more than an entire walking
  -- window here. Keep a real in-menu checkpoint for a longer approach.
  if n>=goal then return nil end
  local minimum=math.max(12,math.ceil(94*density))
  local cushion=math.max(minimum+16,math.ceil(280*density))
  local first,dir,observed=n,down,seed()
  local probe=savestate.create()
  savestate.save(probe)
  put("beat","BIRD "..n.." / "..goal)
  local v=rd(rng)
  close()
  local tail=count(v,rd(rng))
  if tail<0 or n+tail>=goal then return nil end
  birds.tail=tail
  -- A near row must never spend extra cries just to hit a nominal menu
  -- count. The remainder is for real footfalls and an encounter input.
  if goal-(n+tail)<=cushion+12 then return n+tail end
  savestate.load(probe)
  assert(seed()==observed,"DESYNC")
  n,down=first,dir
  local aim=goal-cushion-tail
  if not advance(math.max(n,aim-24)) then return nil end
  local m=hot and hot.s or savestate.create()
  savestate.save(m)
  local mark={s=m,n=n,dir=down,seed=seed()}
  birds.hot=mark
  for i=1,3 do
   if i>1 then
    savestate.load(mark.s)
    assert(seed()==mark.seed,"DESYNC")
    n,down=mark.n,mark.dir
   end
   if not advance(math.max(n,aim)) then return nil end
   v=rd(rng);close()
   tail=count(v,rd(rng))
   if tail<0 then return nil end
   birds.tail=tail
   local left=goal-(n+tail)
   if left>=minimum and left<=cushion+64 then return n+tail end
   aim=goal-cushion-tail-math.max(0,n-aim)
  end
  return nil
 end
 if n>goal or not advance(math.max(n,goal-20)) then return nil end
 -- Retain the original menu checkpoint during a local correction.
 -- Moving it forward on every retry can force a full replay.
 local keepHot=hot and goal-hot.n>=8 and goal-hot.n<=80
 local m=not keepHot and hot and hot.s or savestate.create()
 savestate.save(m)
 if not keepHot then birds.hot={s=m,n=n,dir=down,seed=seed()} end
 local last,dir=n,down
 local room=shadow and not birds.still and 3 or 0
 local aim=goal-(birds.tail or 0)-room
 for i=1,4 do
  if i>1 then savestate.load(m);n=last;down=dir end
  if aim<last or aim>goal or not advance(aim) then break end
  local v=rd(rng);close()
  local tail=count(v,rd(rng))
  if tail<0 then break end
  birds.tail=tail
  if coarse and n+tail<=goal+32 then return n+tail end
  if n+tail==goal then return goal end
  if room>0 then
   if n+tail<goal then return n+tail end
   room=math.min(10,room+n+tail-goal)
  end
  if i==4 and n+tail<goal and not birds.still then return n+tail end
  aim=goal-tail-math.max(0,n-aim)-room
 end
 return nil
end


-- Measure the live timeline while standing on the same tile. The chart
-- expresses video ticks and cumulative advances, with no game writes.
local function waveChart5(goal,verify,pos,angle,turns,route,delay)
 delay=delay or 0
 assert(delay>=0 and delay<=8192 and (delay==0 or turns>0),"WAVE5_INVALID")
 assert(origin and not birds and not storm and not branchFloor and goal>=0 and goal<=3004096,"WAVE5_INVALID")
 assert(turns>=0 and turns<=12 and route>=0 and route<=3 and (turns==0 or goal>0),"WAVE5_INVALID")
 local near=math.max(0,goal-80)
 local n=restore(near)
 if turns>0 and goal-n>260 then return "BLOCKED" end
 verify()
 speed(true)
 if n<near then
  local pass,err=pcall(approach,near,0,n,false,false,false,goal)
  if not pass then
   n=tonumber(tostring(err):match("OVER@(%d+)"))
   if not n then error(err,0) end
  else n=near end
 end
 verify()
 if n>0 then remember(n) end
 local iv,prior,age=rd(mt+2496),rd(rng),0
 -- A group of NPC draws may skip the requested entry entirely. Try a
 -- measured sequence of turns on exactly the same tile. The original
 -- checkpoints remain intact. No branch can go back to the distant start.
 if turns>0 then
  local home=rw(pos+24)
  if home%16384~=0 or home>49152 then return "BLOCKED" end
  local where,owner,count=raw(pos,16),rd(id),rb(party-4)
  -- Near busy NPCs, an early turn changes the NPCs' own next calls.
  -- Wait until just before the measured skip. Count what the live
  -- field actually used and discard any branch that moved the player.
  for i=1,delay do
   if i%16==1 then verify() end
   if i%120==0 then put("beat","WAIT "..n.." / "..goal.."   "..i) end
   frame()
   local prev=n
   while prior~=rd(rng) do
    prior=nextlow(prior);n=n+1
    if n>=goal or n-prev>=2048 then return "BLOCKED" end
   end
  end
  if raw(pos,16)~=where or rd(mt+2496)~=iv or rw(pos+24)~=home then return "BLOCKED" end
  local step=route%2==0 and 16384 or 49152
  local other=(home+step)%65536
  if other==angle then other=(home+2*step)%65536 end
  local last=home
  local keys={"up","left","down","right"}
  for i=1,turns do
   check()
   local desired=i%2==0 and home or other
   if home==angle and turns%2==1 then
    if turns==1 then return "BLOCKED" end
    if i==turns-1 then desired=(home+2*step)%65536 end
    if i==turns then desired=home end
   end
   if desired==last then return "BLOCKED" end
   local key=keys[1+desired/16384]
   local rest=route<2 and 12 or 17
   for f=1,rest do
    frame(f<=2 and {[key]=true} or {})
    local prev=n
    while prior~=rd(rng) do
     prior=nextlow(prior);n=n+1
     if n>goal or n-prev>=2048 then return "BLOCKED" end
    end
    if raw(pos,16)~=where or rd(mt+2496)~=iv or rd(id)~=owner or rb(party-4)~=count then return "BLOCKED" end
   end
   if rw(pos+24)~=desired then return "BLOCKED" end
   last=desired
  end
  verify()
  if (last==angle)~=(home==angle) then return "BLOCKED" end
  plainPath=marks;marks={};branchFloor=n
  remember(n)
 end
 local rows={"WAVE5",n}
 local t=0
 while t<(goal==0 and 180 or 8192) do
  if t%16==0 then verify() end
  if t%120==0 and goal>0 then put("beat","WAIT "..math.min(n,goal).." / "..goal.."   "..t) end
  frame()
  t=t+1;age=age+1
  if rd(rng)~=prior then
   local count=0
   repeat prior=nextlow(prior);count=count+1 until prior==rd(rng) or count>=2048
   assert(prior==rd(rng),"DESYNC")
   n=n+count;age=0
   rows[#rows+1]=t;rows[#rows+1]=n
   -- A short chart covers the early list; a selected far target
   -- needs only its own interval and its immediate neighbours.
   if goal>0 and n>goal and t>=48 then break end
   if #rows>1024 then break end
  end
  if age>=1300 then break end
 end
 verify()
 assert(iv==rd(mt+2496),"WAVE5_MOVED")
 rows[#rows+1]=t+1
 return table.concat(rows," ")
end
local function attempt(kind,goal,phase,s)
 active=true
 local weather=kind=="STORM"
 local base=restore(kind~="ID" and kind~="BOX" and goal,weather)
 -- Only an explicitly bound phenomenon opts into these checks. Ordinary
 -- surf and fishing continue to use the original command and timing.
 local waveCheck,waveCursor,waveLead,spentShadow,isShadow
 if kind=="FOE" and s:sub(1,8)=="SHADOW5 " then
  isShadow=true
  local map,x,y,u,v,input=s:match("^SHADOW5 (%d+) (%d+) (%d+) (%d+) (%d+) (.+)$")
  assert(input,"SHADOW_INVALID")
  map,x,y,u,v=tonumber(map),tonumber(x),tonumber(y),tonumber(u),tonumber(v)
  assert(map>0 and math.abs(x-u)+math.abs(y-v)==1,"SHADOW_INVALID")
  local dir=u<x and "left" or u>x and "right" or v<y and "up" or "down"
  assert(input==dir..":18:0;wait:480:0","SHADOW_INVALID")
  local pos=id+(bw and 0x1A94C or 0x1CA4C)
  local spot=id+(bw and 0x22058 or 0x23df0)
  waveCheck=function()
   check()
   assert(rw(pos)==map and rw(pos+4)==32768 and rw(pos+12)==32768 and rw(pos+6)==x and rw(pos+14)==y,"SHADOW_MOVED")
   assert(rw(spot)==map and rw(spot+12)==0x107 and rw(spot+2)==u and rw(spot+6)==v,"SHADOW_GONE")
  end
  waveCheck()
  local mt0=rd(mt+2496)
  -- Only a spent adjacent event at its exact destination can be an
  -- early miss. A live foe, a changed IV cursor or a partially loaded
  -- battle stays on the ordinary full-length read path.
  if not bw then
   spentShadow=function()
    return rw(pos)==map and rw(pos+6)==u and rw(pos+14)==v and
           rw(pos+4)==32768 and rw(pos+12)==32768 and
           rd(spot)==0 and rd(spot+4)==0 and rd(spot+8)==0 and rd(spot+12)==0 and
           rd(mt+2496)==mt0
   end
  end
  s=input
 elseif kind=="FOE" and s:sub(1,6)=="WAVE5 " then
  local map,x,y,wx,wy,input=s:match("^WAVE5 (%d+) (%d+) (%d+) (%d+) (%d+) (.+)$")
  assert(input,"WAVE5_INVALID")
  map,x,y,wx,wy=tonumber(map),tonumber(x),tonumber(y),tonumber(wx),tonumber(wy)
  local turns,turnPath,delay,gesture=input:match("^CHART (%d+) (%d+) (%d+) (.+)$")
  if gesture then input=gesture end
  local dx,dy=wx-x,wy-y
  assert(map>0 and math.abs(dx)+math.abs(dy)==1,"WAVE5_INVALID")
  local dir=dx<0 and "left" or dx>0 and "right" or dy<0 and "up" or "down"
  assert(input=="fish" or input==dir..":18:0;wait:480:0","WAVE5_ANGLE")
  local pos=id+(bw and 0x1A94C or 0x1CA4C)
  local record=id+(bw and 0x22058 or 0x23df0)
  local angle=dx<0 and 16384 or dx>0 and 49152 or dy<0 and 0 or 32768
  waveCheck=function()
   check()
   assert(rw(record)==map and rw(record+12)==0x106 and rw(record+2)==wx and rw(record+6)==wy,"WAVE5_GONE")
   assert(rw(pos)==map and rw(pos+4)==32768 and rw(pos+12)==32768 and rw(pos+6)==x and rw(pos+14)==y,"WAVE5_MOVED")
   if input=="fish" then assert(rw(pos+24)==angle,"WAVE5_ANGLE") end
  end
  waveCheck()
  if gesture then
   assert(input~="fish" and phase==0,"WAVE5_INVALID")
   return waveChart5(goal,waveCheck,pos,angle,tonumber(turns),tonumber(turnPath),tonumber(delay))
  end
  if input~="fish" then waveCursor=rd(mt+2496) end
  s=input
 end
 if weather then kind="ROAM";s="A:1678:14" end
 speed(true)
 local oldID,oldcount,oldF=rd(id),rb(party-4),rd(foe)
 if kind=="ROAM" then assert(roam and rb(roam+18)~=1,"NOTREADY") end
 if kind=="ID" then assert(oldID==0,"NOID")
 elseif kind=="GIFT" or kind=="GGEGG" or kind=="EGG" then assert(oldcount<6,"FULL") end
 local original={}
 if kind=="TRADE" then
  for j=0,oldcount-1 do original[rd(party+220*j)]=true end
 end
 local reuse=birds and birds.hot and goal>base and goal-birds.hot.n>=8 and goal-birds.hot.n<=80
 if birds and not branchFloor and (reuse or goal-base>=(birds.still and 4 or 48)) and not weather and kind~="ID" and kind~="BOX" then
  put("beat","BIRD "..base.." / "..goal)
  local coarse=not birds.still and kind=="FOE" and s=="fish" and goal-base>48
  local from=chatter(coarse and goal-36 or goal,base,coarse,nil,nil,isShadow)
  if from then
   if isShadow then waveCheck() end
   base=from
   remember(base)
  else
   base=restore(goal)
   -- Never replay a long journey after a failed menu transition.
   if birds.strict or (birds.hot and birds.hot.n-base>256) then error("BIRD_RETURN") end
   if birds.still and goal-base>=64 then error("BIRD_STILL") end
   if not birds.still then birds=nil end
  end
 end
 local start=kind=="ID" and nameCycles(goal) or kind=="BOX" and boxCycles(goal) or approach(goal,phase,base,false,weather,kind=="FOE" and s=="fish")
 if waveCheck then waveCheck() end
 local tick=0
 -- The same walk string is also used for water and dark grass. Only
 -- sample a tagged single walking trial. Start with adjacent tiles;
 -- do not cross a long strip before the IV cursor has been checked.
 local pace
 if kind=="FOE" and not bw and goal==0 and phase==0 and (s=="stride" or s=="strideR") then
  local pos=id+0x1CA4C
  local a,b="left","right"
  if rw(pos+24)==0x4000 then a,b=b,a end
  if s=="strideR" then a,b=b,a end
  local function turn(k) return k..":2:0;wait:10:0;" end
  local function step(k) return turn(k)..k..":2:0;wait:22:0;" end
  if rw(pos+24)==(a=="left" and 0x4000 or 0xc000) then
   s=a..":2:0;wait:22:0;"..step(b)..(step(a)..step(b)):rep(3)
  else
   s=(step(a)..step(b)):rep(4)
  end
  s=s..(turn(a)..turn(b)):rep(52).."wait:360:0"
  pace={pos=pos,x=rd(pos+4),y=rd(pos+12),area=rw(pos),moves=0}
 end
 if kind=="FOE" and s=="steps" then
  -- If a long stride left the patch before the first trigger, re-enter
  -- from the same point with two short steps, then turn on the spot.
  s="left:12:0;wait:16:0;right:12:0;wait:16:0;"..
    ("left:2:0;wait:10:0;right:2:0;wait:10:0;"):rep(40).."wait:360:0"
 end
 if kind=="FOE" and s=="scent" then
  if not openScent(false) then
   -- Restore the same draw before retrying a transition. Never confirm a
   -- move on an unrecognized page. The caller still validates the full PID.
   check()
   local from=restore(goal)
   assert(approach(goal,phase,from)==start,"DESYNC")
   assert(openScent(true),"SCENT_MENU")
  end
  s="A:5:0;wait:960:0"
 end
 if kind=="FOE" and s=="fish" then
  local ok,value=pcall(cast,false,start)
  if not ok then
   -- A transition or a transient overlay may hide the shortcut or result.
   -- Retry once from the same measured draw. An empty bite belongs to
   -- the next draw and must never retry this candidate.
   local err=tostring(value)
   if not (err:find("ROD_MENU",1,true) or err:find("EMPTY_FISH",1,true)) or rodShortcuts()<2 then
    error(value,0)
   end
   check()
   local from=restore(goal)
   assert(approach(goal,phase,from,false,false,true)==start,"DESYNC")
   if waveCheck then waveCheck() end
   value=cast(false,start,true)
  end
  tick=value
  s="A:3:0;wait:40:0;A:210:14;wait:400:0"
 end
 -- Cache the number of live draws on the triggering step just before
 -- the encounter advances the IV cursor. Only B2W2 walking uses this.
 local watch=kind=="FOE" and not bw and (s:sub(1,5)=="left:" or s:sub(1,6)=="right:")
 local cursor=watch and rd(mt+2496)
 local cost,last=0,0
 for _,a in ipairs(sequence(s)) do
  for i=1,a.n do
   if tick%16==0 then check() end
   if tick%120==0 then put("beat","RUN "..goal.."   "..tick) end
   tick=tick+1
   local pressed=a.k and a.k~="wait" and (a.m==0 or (i-1)%a.m<3)
   local before=watch and rd(rng)
   frame(pressed and {[a.k]=true} or {},a.x,a.y)
   if waveCursor and rd(mt+2496)~=waveCursor then waveLead=tick-2;waveCursor=nil end
   if watch then
    if pace and not pace.first then
     local x=rd(pace.pos+4)
     if rw(pace.pos)~=pace.area or rd(pace.pos+12)~=pace.y then pace=nil
     elseif x~=pace.x and rw(pace.pos+4)==32768 then
      pace.x=x;pace.moves=math.min(8,pace.moves+1)
     end
    end
    if rd(mt+2496)~=cursor then
     cost=last;watch=false
    elseif before~=rd(rng) then
     last=0
     repeat before=nextlow(before);last=last+1 until before==rd(rng) or last>=9
     if pace and last>=2 then
      pace.first=pace.first or pace.moves
      pace.burst=seed()
     end
    end
   end
   local p
   if kind=="ID" then
    if rd(id)~=0 then return start.." "..tick.." "..hex(rd(id)).." "..seed() end
   elseif kind=="ROAM" then
    if roam and rb(roam+18)==1 and rd(roam+8)~=0 then return start.." "..tick.." "..raw(roam,20).." "..seed() end
   elseif kind=="FOE" then
    if rd(foe)~=0 and rd(foe)~=oldF and rb(foe-4)>=1 and rb(foe-4)<=2 and rw(foe+6)~=0 then p=foe end
   elseif kind=="TRADE" then
    if rb(party-4)==oldcount then
     for j=0,oldcount-1 do
      local at=party+220*j
      if rd(at)~=0 and not original[rd(at)] and rw(at+6)~=0 then p=at;break end
     end
    end
   elseif rb(party-4)==oldcount+1 then p=party+oldcount*220 end
   if spentShadow and tick==96 and not p and rd(foe)==oldF and rd(id)==oldID and spentShadow() then
    check()
    error("EMPTY")
   end
   if p then
    for j=1,12 do frame() end
    -- The game may have either part of a party record open for editing.
    -- Wait for the game to finish it before taking either side of a double.
    local function busy(at) return rw(at+4)%4~=0 end
    for j=1,24 do
     if not busy(p) and not (kind=="FOE" and rb(foe-4)==2 and busy(foe+220)) then break end
     frame()
    end
    assert(rd(id)==oldID,"DESYNC")
    local other=kind=="FOE" and rb(foe-4)==2 and raw(foe+220,220) or "-"
    local result=table.concat({start,tick,raw(p,220),seed(),other,rd(mt+2496)}," ")
    if waveLead then return result.." WAVE5:"..waveLead end
    if cost==4 or cost==5 then
     if pace and pace.burst then return result.." "..cost.." STEP5:"..pace.burst..":"..pace.first end
     return result.." "..cost
    end
    return result
   end
  end
 end
 error("EMPTY")
end
-- All restarts are ordinary DS soft resets. Never write a seed, a save byte
-- or a clock value. Keep the user's previous point until a new probe passes.
local function playOpening(n,a)
 speed(true)
 for j=1,n do
  if j%16==1 then check() end
  -- Some B2/W2 saves return control before the last title A.
  -- Once the overworld is live, leave the rest of the settle time
  -- intact, with no further A presses in front of a gift or NPC.
  if a and not bw and n==1080 and (j-1)%12==0 then
   local pos=id+0x1CA4C
   if rw(pos)>0 and rw(pos)==rw(id+0x1CDA0) and rw(pos+4)==32768 and rw(pos+12)==32768 and
      (rb(id+11)==22 or rb(id+11)==23) and rb(party-4)<=6 and rd(mt+2496)<=624 then
    a=false
   end
  end
  frame(a and (j-1)%12<3 and {A=true} or {})
 end
end
-- A skipped idle draw can sometimes be recovered by making a different
-- legal field input before it. Keep the ordinary path isolated. A failed
-- alternate is never used as a checkpoint for a different target.
local function clearBranch()
 if plainPath then marks=plainPath end
 plainPath=nil;branchFloor=nil
end
local function varyPath(kind,goal,id,avoid)
 clearBranch()
 active=true;speed(true);check()
 local fishing=kind=="ROD"
 local fixed=kind=="FIXED"
 local distance=fishing and id or fixed and ({108,92,64,128,48})[id] or ({72,104,64,128})[id]
 if not distance or (goal<distance/2 and not (fixed and id==1 and goal>=8)) or (birds and birds.still) or storm then return "NONE" end
 local before=math.max(0,goal-distance)
 local base=restore(before)
 if base<before and before-base>260 then return "NONE" end
 local ok,why=pcall(approach,before,0,base,false,false,fishing)
 if ok then base=before
 else
  local n=tonumber(tostring(why):match("OVER@(%d+)"))
  if not n then error(why) end
  base=n
 end
 if base>=goal then return "NONE" end
 -- The alternate must leave the player in the original tile and party.
 local point=id
 local original=seed()
 local mtIndex=rd(mt+2496)
 local function here()
  local pos=g[2]+(bw and 0x1A94C or 0x1CA4C)
  return raw(pos,16)..hex(rd(g[2]))..rb(party-4)
 end
 local location=here()
 local prev=rd(rng)
 if fishing then
  -- Cast but don't reel. Close the text and check the resulting real RNG.
  -- The fish can already be generated when we *do not* reel it in.
  -- Prefer a missed bite and prove that the IV stream did not move.
  if avoid and not avoid:find(","..(goal-base)..",",1,true) then return "SKIP" end
  advanceRod()
 elseif fixed then
  -- Restore the original facing as well as the map and tile. A turn
  -- can change which field inputs share a video frame with an NPC.
  local face=g[2]+(bw and 0x1A94C or 0x1CA4C)+24
  local angle=rw(face)
  local keys={[0]="up",[0x4000]="left",[0x8000]="down",[0xc000]="right"}
  local home=keys[angle]
  if not home then return "NONE" end
  local away=keys[(angle+0x4000)%0x10000]
  local delay=({20,0,40,12,4})[point]
  local unchanged=point==1
  local idle={}
  if unchanged then
   -- Some routes ignore all turns for RNG purposes. Compare the
   -- complete idle timeline, not just the final number of calls.
   local s=marks.fixed and marks.fixed.state or savestate.create()
   savestate.save(s)
   marks.fixed={state=s,n=base,seed=original,goal=goal}
   for j=1,delay+48 do
    if j%16==1 then check() end
    frame();idle[j]=rd(rng)
   end
   savestate.load(s)
   assert(seed()==original and rd(mt+2496)==mtIndex,"DESYNC")
  end
  for j=1,delay+48 do
   if j%8==1 then check() end
   local t=j-delay
   local k=t>0 and t<=2 and away or t>24 and t<=26 and home
   frame(k and {[k]=true} or {})
   if t==24 and (rw(face)==angle or here()~=location or rd(mt+2496)~=mtIndex) then return "NONE" end
   if unchanged and idle[j]~=rd(rng) then unchanged=false end
  end
  if rw(face)~=angle then return "NONE" end
  if unchanged then return "SAME" end
 else
  -- Tap a direction only to turn. Reject movement or any change of tile.
  local k=({"left","right","up","down"})[point]
  for j=1,24 do
   if j%8==1 then check() end
   frame(j<=2 and {[k]=true} or {})
  end
 end
 if rd(mt+2496)~=mtIndex then return "IV" end
 if here()~=location or seed()==original then return "NONE" end
 local d=0
 while prev~=rd(rng) and d<512 do d=d+1;prev=nextlow(prev) end
 if d==0 or d>=512 or base+d>goal then return "NONE" end
 plainPath=marks;marks={};branchFloor=base+d
 remember(branchFloor)
 return "BRANCH "..base.." "..d
end

-- An ordinary step must pass the encounter test before the slot and
-- level can be drawn. Waiting until a fixed number and then walking a
-- long pattern can hit a completely different encounter. Keep a field
-- checkpoint and time one last turn on the original tile.
local function walkWindow(draw,wanted,knownQuiet,preferred,walkTarget,stepCalls,land)
 clearBranch()
 active=true;speed(true);check()
 local goal=draw-stepCalls
 -- Warm-up length is a hint from this exact read. Measure turn and
 -- tile costs again, since re-entry, followers and NPCs may change it.
 local warmSteps=type(land)=="number" and land<9 and land or 0
 local adaptive=land and not bw
 if goal<0 then return "EARLY" end
 local near=math.max(0,goal-((birds and not bw and not birds.still and goal>=94) and 32 or 72))
 if adaptive then near=math.max(0,goal-55) end
 local n=restore(near)
 local pos=id+(bw and 0x1A94C or 0x1CA4C)
 local tile,partyID,idx,oldF=raw(pos,16),rd(id),rd(mt+2496),rd(foe)
 local quiet=knownQuiet or birds and birds.still
 local function checkpoint(s)
  assert(rd(mt+2496)==idx and rd(id)==partyID,"DESYNC")
  local state=s or savestate.create()
  savestate.save(state)
  return {s=state,n=n,seed=seed()}
 end
 local function back(point)
  check()
  savestate.load(point.s)
  assert(seed()==point.seed and rd(mt+2496)==idx and rd(id)==partyID,"DESYNC")
  n=point.n
 end
 local ticks,tries,round=0,0,0
 local function walkBeat()
  if round>0 then put("beat","WALK_CHECK "..math.max(round,tries+1))
  elseif walkTarget>n then put("beat","WALK "..n.." / "..walkTarget)
  else put("beat","WALK_CHECK 1") end
 end
 local function checking()
  round=round+1
  walkBeat()
 end
 local function update(d)
  for i=1,2048 do
   d=nextlow(d)
   if d==rd(rng) then n=n+i;return end
  end
  error("DESYNC")
 end
 -- All input is through normal controls. A different IV cursor means
 -- the game generated an encounter, even if the battle is not visible.
 local run=false
 local function frameStep(key,settling)
  if ticks%16==0 and not settling then check() end
  if ticks%120==0 then walkBeat() end
  ticks=ticks+1
  local d=rd(rng)
  frame(run and (key and {[key]=true,B=true} or {B=true}) or key and {[key]=true} or {})
  if rd(mt+2496)~=idx then return true end
  if rd(rng)~=d then update(d) end
  return false
 end
 local function press(key,hold,duration,settling)
  for j=1,duration do
   if frameStep(j<=hold and key or nil,settling) then return true end
  end
  return false
 end
 local function battle(at,pre,when)
  if not land and n~=draw then return nil end
  local fresh=not land or oldF==0
  local function shiny(pid)
   local a,b=math.floor(pid/8)%8192,math.floor(pid/524288)
   local c,d=math.floor(partyID/8)%8192,math.floor(partyID/524288)
   for i=1,13 do
    if (a+b+c+d)%2~=0 then return false end
    a,b,c,d=math.floor(a/2),math.floor(b/2),math.floor(c/2),math.floor(d/2)
   end
   return true
  end
  -- The IV cursor has already moved. Finish the bounded enemy read
  -- before consuming cancellation, or a stop during the transition
  -- could restore the field over a new shiny battle.
  for i=1,240 do
   if not land and i%16==0 then check() end
   if rd(foe)==0 then fresh=true end
   if rd(foe)~=0 and (rd(foe)~=oldF or fresh and (land or hex(rd(foe))==wanted)) and rw(foe+6)~=0 and rb(foe-4)>=1 and rb(foe-4)<=2 then
    local pid=rd(foe)
    if hex(pid)~=wanted and not (land and shiny(pid)) then return nil end
    for j=1,12 do frame() end
    for j=1,24 do
     if rw(foe+4)%4==0 then break end
     frame()
    end
    assert(rd(id)==partyID and rd(foe)==pid and (not land or rw(foe+6)~=0 and rd(mt+2496)~=idx),"DESYNC")
    local other=rb(foe-4)==2 and raw(foe+220,220) or "-"
    local result=hex(pid)==wanted and "HIT" or "KEPT"
    return table.concat({result,at,tries,pre,ticks-when+i,raw(foe,220),seed(),other,rd(mt+2496)}," ")
   end
   frame()
  end
 end
 local function opposite(k) return k=="left" and "right" or "left" end
 -- Weather and nearby trainers can burn an entire short walk before a
 -- single foot lands. Measure idle motion in this field before approaching.
 local rush
 if adaptive and not quiet then
  local point={n=n,seed=seed()}
  local jumps=0
  for i=1,20 do
   local before=n
   if frameStep() then return battle(point.n,point.seed,ticks-i) or "MISS" end
   if n-before>=2 then jumps=jumps+1 end
  end
  if jumps>=3 and n-point.n>=10 and raw(pos,16)==tile then
   rush=(n-point.n)/20
   near=math.max(0,goal-math.max(96,math.ceil(rush*(math.max(8,warmSteps)*54+111))))
  end
  check()
  n=restore(near)
  assert(rd(mt+2496)==idx and raw(pos,16)==tile and rd(id)==partyID,"DESYNC")
 end
 if rush and birds then
  put("beat","BIRD "..n.." / "..draw)
  n=assert(chatter(goal,n,true,true,rush),"BIRD_RETURN")
  assert(rd(mt+2496)==idx and raw(pos,16)==tile and rd(id)==partyID,"DESYNC")
  near=n
 end
 -- Fresh grass can consume a draw on a turn without stepping. Only use
 -- this while both position and the IV cursor prove that no battle began.
 if not bw and not quiet and not birds and not rush and goal-n>23 then
  local mark=checkpoint()
  local dir=rw(pos+24)==0x4000 and "right" or "left"
  local missing,checks=0,0
  while goal-n>(adaptive and 55 or 18) do
   local prior=n
   local pre,when=adaptive and seed(),ticks
   local found=press(dir,2,12)
   if adaptive and found then
    local value=battle(prior,pre,when)
    if value then return value end
   end
   if found or raw(pos,16)~=tile or rd(id)~=partyID or n>goal-8 then
    back(mark);break
   end
   dir=opposite(dir)
   missing=n==prior and missing+1 or 0
   checks=checks+1
   if missing>=2 or (checks>=4 and n-mark.n>=2*checks) then
    back(mark);break
   end
   if checks>=32 then mark=checkpoint(mark.s);checks=0 end
  end
 end
 -- Approach only once. Save a clean mark before the difficult part,
 -- including when NPCs jumped over the exact intended checkpoint.
 if not quiet and near>n then
  if birds and near-n>=48 then
   put("beat","BIRD "..n.." / "..draw)
   local from=chatter(near,n,true,not bw)
   assert(from,"BIRD_RETURN")
   n=from
  else
   local ok,why=pcall(approach,near,0,n,nil,nil,nil,walkTarget)
   if ok then n=near
   else
    local over=tonumber(tostring(why):match("OVER@(%d+)"))
    if over then n=over
    elseif tostring(why):find("STILL",1,true) then
     -- A fully idle field may permit single turns during the step grace
     -- period. Restore the measured point, not an invented RNG position.
     n=restore(near);quiet=true
    else error(why,0) end
   end
  end
  assert(rd(mt+2496)==idx and raw(pos,16)==tile,"DESYNC")
  remember(n)
 end
 if adaptive and quiet and near>n then
  if birds and near-n>=8 then
   put("beat","BIRD "..n.." / "..draw)
   n=assert(chatter(near,n,false),"BIRD_RETURN")
  else
   local k=rw(pos+24)==0x4000 and "right" or "left"
   while n<near do
    local at,pre,when=n,seed(),ticks
    if press(k,2,12) then return battle(at,pre,when) or "STATIC" end
    if n<=at or raw(pos,16)~=tile then return "STATIC" end
    k=opposite(k)
   end
  end
  assert(rd(mt+2496)==idx and raw(pos,16)==tile and rd(id)==partyID,"DESYNC")
  remember(n)
 end
 local rootPoint=checkpoint()
 local function stillWindow()
  -- With no NPCs we can measure a turn directly. During a grace period a
  -- turn advances one draw. With encounters already enabled it takes two
  -- and may start a battle. Never advance through a different fight.
  local first,delta
  for _,dir in ipairs({"left","right"}) do
   local found=press(dir,2,12)
   local d=n-rootPoint.n
   if found and land then
    local result=battle(rootPoint.n,rootPoint.seed,ticks-12)
    if result then return result end
   end
   if found or d>0 then first=dir;delta=found and 4 or d end
   back(rootPoint)
   if first then break end
  end
  if not first then return "BLOCKED" end
  local grace=delta==1
  if not grace and birds then
   -- A fresh BW grass check may fail where the second or third check
   -- succeeds. Leave the summary two actual draws earlier per prior
   -- check. Each retry starts near the same PID inside the summary.
   local seen={}
   for _,prior in ipairs({preferred or 0,0,1,2,3,4,5}) do
    local leave=goal-2*prior
    if not seen[prior] and leave>=0 then
     seen[prior]=true
     check()
     n=restore(leave)
     local hot=birds.hot
     local close=hot and leave-hot.n>=8 and leave-hot.n<=80
     if tries>0 and leave-n>260 and not close then break end
     if leave>n then
      if tries==0 then put("beat","BIRD "..n.." / "..leave) else checking() end
      local from=chatter(leave,n,false)
      if not from and tries==0 and leave-n>=8 then error("BIRD_RETURN") end
      n=from or -1
     end
     if n==leave and raw(pos,16)==tile and rd(mt+2496)==idx and rd(id)==partyID then
      local dir=rw(pos+24)==0x4000 and "right" or "left"
      for j=1,prior+1 do
       local at,pre,when=n,seed(),ticks
       if press(dir,2,12) then
        local value=battle(at,pre,when)
        if value then return value end
        break
       end
       if n~=at+2 or raw(pos,16)~=tile then break end
       dir=opposite(dir)
      end
     end
     tries=tries+1
    end
   end
   return "MISS"
  end

  -- Rates ramp up over the first checks after entering a B2W2 patch.
  -- Keep the last few steps local. Vary the number of attempted checks
  -- before the target, compensating each with two fewer grace turns.
  local aim=goal-(grace and 3 or 0)
  if aim<n then return "EARLY" end
  local extra=grace and math.min(5,math.floor((aim-n)/2)) or 0
  local approachTo=aim-2*extra
  if birds and approachTo>n and (not grace or approachTo-n>=8) then
   put("beat","BIRD "..n.." / "..draw)
   local from=chatter(approachTo,n,false)
   assert(from,"BIRD_RETURN")
   n=from
   remember(n)
  else
   while n<approachTo do
    local prev=n
    local base,when=seed(),ticks
    if press(first,2,12) then return land and battle(prev,base,when) or "STATIC" end
    if n<=prev or n>approachTo or raw(pos,16)~=tile then return "STATIC" end
    first=opposite(first)
    if approachTo-n==24 or approachTo-n==8 then remember(n) end
   end
  end
  local stop=checkpoint()
  local function finish(turns)
   local dir=first
   for j=1,2*(extra-turns) do
    local prior,mark,when=n,seed(),ticks
    if press(dir,2,12) then return land and battle(prior,mark,when) or nil end
    dir=opposite(dir)
   end
   local at,pre,when=n,seed(),ticks
   if grace then
    if press(dir,12,28) or press(opposite(dir),12,28) then
     return battle(at,pre,when)
    end
    if raw(pos,16)~=tile then return end
   end
   for i=1,grace and turns or 1 do
    if press(dir,2,12) then return battle(at,pre,when) end
    dir=opposite(dir)
   end
  end
  for _,turns in ipairs({3,2,1,0,4,5}) do
   if turns<=extra then
    checking()
    if tries>0 then back(stop) end
    local result=finish(turns)
    if result then return result end
    tries=tries+1
   end
  end
  return "MISS"
 end
 -- A measured grace turn and two complete steps have a short, proven
 -- approach. Preserve its one-draw cadence before trying other endings.
 if adaptive and knownQuiet and warmSteps==2 and not birds then
  local result=stillWindow()
  if result and (result:sub(1,4)=="HIT " or result:sub(1,5)=="KEPT ") then return result end
  back(rootPoint)
 end
 -- For fast background motion, wait for a real fixed-point tile arrival.
 -- Measure the final quiet frames from there. Select only an input window
 -- which can lead to the original check, even when a frame advances >1.
 if rush then
  local here,x0,y0=rw(pos),rd(pos+4),rd(pos+12)
  local usable,crossed=false,false
  local last,spent,armed=nil,0,false
  local function dense(side,turns,pairs,pad)
   if spent>=20 then return end
   back(rootPoint)
   checking()
   local answer
   local function tap(k,hold,len)
    local at,pre,when=n,seed(),ticks
    local found=press(k,hold,len)
    -- A different shiny may trigger just before the chosen draw. The
    -- field RNG has advanced but the IV cursor can still lag a frame.
    -- Finish only this short release before cancelling or restoring.
    if not found and n>goal then found=press(nil,0,3,true) end
    if found then
     answer=battle(at,pre,when)
     crossed=true
     return false
    end
    if n>goal then crossed=true;return false end
    return rw(pos)==here and rd(pos+12)==y0 and rd(id)==partyID and math.abs(rd(pos+4)-x0)<=65536
   end
   if pad>0 and not tap(nil,0,pad) then return answer end
   for j=1,turns do
    local k=rw(pos+24)==0x4000 and "right" or "left"
    if not tap(k,2,12) or raw(pos,16)~=tile then return answer end
   end
   local dir=side
   for j=1,pairs*2 do
    local x=rd(pos+4)
    local target=x+(dir=="left" and -65536 or 65536)
    local face=dir=="left" and 0x4000 or 0xc000
    if rw(pos+24)~=face and (not tap(dir,2,12) or rw(pos+24)~=face or rd(pos+4)~=x) then return answer end
    if not tap(dir,2,10) then return answer end
    if rd(pos+4)==x then return end
    usable=true
    for t=1,35 do
     if rd(pos+4)==target then break end
     if not tap(nil,0,1) then return answer end
    end
    if rd(pos+4)~=target or not tap(nil,0,5) then return answer end
    dir=opposite(dir)
   end
   if raw(pos,16)~=tile then return end
   armed=true
   local function finish()
    if n>goal or spent>=20 then return end
    local from=checkpoint(last and last.s)
    last=from
    local after={[0]=n}
    local edge
    for i=1,480 do
     if frameStep() then return battle(from.n,from.seed,ticks-i) end
     after[i]=n
     if n>goal then edge=i;break end
    end
    if not edge or rd(id)~=partyID or raw(pos,16)~=tile then return end
    crossed=true
    local used={}
    local picks={}
    local firstAt,finalAt
    for t=math.max(1,edge-9),edge do
     if after[t-1]==goal then firstAt=firstAt or t;finalAt=t end
    end
    if firstAt then
     local w=math.floor((firstAt+finalAt)/2)-9
     if w>=0 then picks[1]=w end
     if finalAt-firstAt<=2 and w>=1 then picks[2]=w-1 end
    end
    for _,w in ipairs(picks) do
     if spent>=20 then return end
     back(from)
     if spent>0 then tries=tries+1;walkBeat() end
     spent=spent+1
     if not tap(nil,0,w) then return answer end
     local k=rw(pos+24)==0x4000 and "right" or "left"
     if not tap(k,2,15) and answer then return answer end
    end
   end
   -- Additional checks can change which residue of a multi-draw frame
   -- can be reached. Keep the walking prefix and only change the suffix.
   for j=0,12 do
    if spent>=20 or goal-n<6 then break end
    local value=finish()
    if value then return value end
    back(last)
    if j==12 then break end
    local k=rw(pos+24)==0x4000 and "right" or "left"
    if not tap(k,2,12) or raw(pos,16)~=tile then return answer end
   end
  end
  local pairs=math.max(1,math.ceil(warmSteps/2))
  local budget=math.min(4,math.max(1,math.floor((goal-rootPoint.n)/math.max(1,rush*98))))
  for k=0,7 do
   if spent>=20 then break end
   local side=k%2==0 and "left" or "right"
   local turns=math.floor(k/2)%3
   local extra=math.min(4,math.max(1,budget-math.floor(k/2)))
   local result=dense(side,turns,extra,(k%2)*4)
   if result then return result end
   if not armed and crossed and k>=1 and goal-rootPoint.n<math.floor(rush*64) then break end
  end
  if not armed and crossed then
   if birds then error("BIRD_RETURN",0) end
   return "EARLY"
  end
  return (usable or crossed) and "MISS" or "BLOCKED"
 end
 -- Some locations suppress checks for several full steps. A turn can
 -- still consume one draw then. Measure when turns start consuming two
 -- and always retry inside the same short, verified field window.
 if adaptive then
  local x0,y0,map=rd(pos+4),rd(pos+12),rw(pos)
  local usable,missed,seen=false,0,{}
  local close
  local waits,steady,early=0,0,false
  local attempts=0
  local shortWalk,shortTried=nil,false
  local function fit(side,lead,lag,limit)
   if attempts>=(limit and 24 or 16) then return end
   attempts=attempts+1
   back(rootPoint)
   checking()
   local dir=side
   run=not limit and steady>0 and round%3~=0
   local t=not limit and steady>0 and 10 or 12
   local st=run and 16 or not limit and steady>0 and 20 or 24
   local steps=0
   -- The first multi-draw frame may include ambient motion. Prolonging
   -- a walk until several such frames repeat can cross the party step
   -- counter, or leave too few checks before the target. On an early
   -- cursor change or a failed last turn, walk fewer complete pairs and
   -- remeasure each turn. Never change the selected draw or IV cursor.
   local function shorten()
    if shortTried or shortWalk or steps<4 then return end
    -- Use only complete pairs below the failed distance. Arrival
    -- estimates can include ambient jumps, so also test shorter pairs.
    local maxPairs=math.floor((steps-1)/2)
    local pairs=math.min(maxPairs,math.max(math.ceil(steps/4),math.ceil(warmSteps/2)))
    shortWalk=2*pairs
   end
   local answer,last
   local function key(k,hold,len)
    local before,s,at=n,seed(),ticks
    local started=press(k,hold,len)
    -- The last turn can finish its four encounter draws at the end of
    -- this input burst. The IV cursor can move on the very next frame.
    -- Let it settle before restoring any snapshot or issuing another key.
    if not started and n-before>=stepCalls and n>goal then
     started=press(nil,0,3,true)
    end
    if started then
     missed=n-draw
     if missed<0 then early=true;shorten() end
     answer=battle(before,s,at)
     return false
    end
    if rd(id)~=partyID or rw(pos)~=map or rd(pos+12)~=y0 or
       math.abs(rd(pos+4)-x0)>65536 or rd(mt+2496)~=idx then return false end
    last=n-before
    return true
   end
   local function facing()
    return rw(pos+24)==(dir=="left" and 0x4000 or 0xc000)
   end
   -- Vary the parity of the remaining rolls without leaving this tile.
   if early and lead>0 then lead=lead+math.max(0,goal-n-30) end
   if limit then lead=0 elseif steady>0 then lead=round%3 end
   for j=1,lead do
    if goal-n<=21 then break end
    local k=rw(pos+24)==0x4000 and "right" or "left"
    if not key(k,2,t) or raw(pos,16)~=tile then return answer end
   end
   local streak=0
   for j=1,16 do
    if n>goal then missed=n-goal;return end
    local old=rd(pos+4)
    local turn=0
    if not facing() then
     if not key(dir,2,t) or not facing() or rd(pos+4)~=old then return answer end
     turn=last
    end
    if n>goal then missed=n-goal;return end
    if not key(dir,2,st) or rd(pos+4)~=old+(dir=="left" and -65536 or 65536) then return answer end
    usable=true
    steps=j
    streak=turn>=2 and last>=2 and streak+1 or 0
    dir=opposite(dir)
    if raw(pos,16)==tile and (limit and j>=limit or streak>=2 and j>=warmSteps and (steady==0 or j>=16) or goal-n<8) then break end
   end
   if raw(pos,16)~=tile then return end
   -- Record a short suffix, then vary only the final turn if an NPC
   -- advances across the gate. No re-entry, new target or long replay.
   for j=1,60 do
    if goal-n<=9 then break end
    if not key(dir,2,t) or raw(pos,16)~=tile or last==0 then return answer end
    dir=opposite(dir)
   end
   if n>goal then missed=n-goal;return end
   close=checkpoint(close and close.s)
   local saved=dir
   local delays=limit and {0} or {0,math.min(17,math.max(1,lag)),12,28}
   local used={}
   for _,delay in ipairs(delays) do
    if delay>0 and steady>=2 then break end
    if not used[delay] then
     used[delay]=true
     if delay>0 then
       if attempts>=16 then return end
       attempts=attempts+1
       back(close);dir=saved;tries=tries+1;walkBeat()
      if not key(nil,0,delay) then return answer end
     end
     for j=1,11 do
      if n>goal then missed=n-goal;break end
      if not quiet and n==goal-1 and waits<4 and delay==0 then
       waits=waits+1
       for f=1,330 do
        if n>=goal then break end
        if not key(nil,0,1) then return answer end
       end
       if n>goal then missed=n-goal;break end
      end
      local exact=n==goal
      if not key(dir,2,t) then
       if answer then return answer end
       break
      end
      if exact and last>=2 then steady=steady+1 end
      if n>goal and last>=2 then shorten() end
      if raw(pos,16)~=tile or last==0 then return end
      dir=opposite(dir)
     end
    end
   end
  end
  for k=0,7 do
   check()
   if attempts>=16 then break end
   local dir=k%2==0 and "left" or "right"
   local aim=math.min(3,math.abs(missed))
   if missed==0 then aim=0 end
   for j=1,3 do if not seen[dir..aim] then break end;aim=(aim+1)%4 end
   seen[dir..aim]=true
   local result=fit(dir,aim,math.abs(missed)*3+2)
   if result then return result end
   tries=tries+1
  end
  -- Keep the normal timing search intact. On a measured miss, spend
  -- at most eight more local probes. No new boot, menu or full walk.
  if shortWalk then
   shortTried=true
   for limit=shortWalk,2,-2 do
    for _,side in ipairs({"right","left"}) do
     waits=0
     local result=fit(side,0,0,limit)
     if result then return result end
     tries=tries+1
    end
   end
  end
  return usable and "MISS" or "BLOCKED"
 end
 if not birds and not quiet and near==0 then
  for j=1,240 do if frameStep() or n~=rootPoint.n then break end end
  quiet=n==rootPoint.n
  back(rootPoint)
 end
 if quiet then
  return stillWindow()
 end
 -- First take two short, opposite steps to arm the gate on B2W2.
 -- Subsequent probes are 2-frame turns only, always on the starting tile.
 local warm,closePoint,lastPoint,framePoint
 local usable,early=false,false
 local function settle(dir,delay,extra,direct)
  local landing=tile
  checking()
  back(rootPoint)
  local at,pre,when=n,seed(),ticks
  if press(nil,0,delay) then return end
  if not direct then
   if not bw and round<=4 then
    -- A direction held during a turn can walk 2 or 3 tiles. Issue the
    -- turn, outward step and return as separate taps while still on grass.
    local face=dir=="left" and 0x4000 or 0xC000
    if rw(pos+24)~=face then
     if press(dir,2,12) then return battle(at,pre,when) end
     if raw(pos,16)~=tile or rw(pos+24)~=face then return end
    end
    local x,y,map=rd(pos+4),rd(pos+12),rw(pos)
    if press(dir,2,24) then return battle(at,pre,when) end
    if rw(pos)~=map or rd(pos+4)~=x+(dir=="left" and -65536 or 65536) or rd(pos+12)~=y then return end
    local reverse=opposite(dir)
    if press(reverse,2,12) or press(reverse,2,24) then return battle(at,pre,when) end
    -- A trainer can stand on the original tile after we leave. Do not
    -- keep pushing at the NPC. One measured step further in the same
    -- direction gives a second encounter check on this same map.
    if raw(pos,16)~=tile and rw(pos)==map and rd(pos+4)==x+(dir=="left" and -65536 or 65536)
       and rd(pos+12)==y and rw(pos+24)==(face+32768)%65536 and rd(id)==partyID and rd(mt+2496)==idx then
     local away=raw(pos,16)
     if press(dir,2,12) then return battle(at,pre,when) end
     if rw(pos+24)~=face then return end
     if raw(pos,16)~=away then
      if press(nil,0,20) then return battle(at,pre,when) end
     elseif press(dir,2,24) then return battle(at,pre,when) end
     if rw(pos)~=map or rd(pos+4)~=x+(dir=="left" and -131072 or 131072) or rd(pos+12)~=y or
        rd(id)~=partyID or rd(mt+2496)~=idx then return end
     landing=raw(pos,16);dir=reverse
    end
   elseif press(dir,12,28) or press(opposite(dir),12,28) then
    return battle(at,pre,when)
   end
   if raw(pos,16)~=landing then return end
  end
  for i=1,extra do
   if press(dir,2,12) then return battle(at,pre,when) end
   dir=opposite(dir)
  end
  if raw(pos,16)~=landing then return end
  usable=true
  if n>goal then early=true;return end
  warm=checkpoint(warm and warm.s)
  -- Measure the idle cadence, then roll back only the last few draws.
  local t,first,last,still=0,nil,nil,0
  local cut,cutTime=warm,0
  local previous,previousTime=warm,0
  while true do
   if n==goal then
    first=first or t;last=t
    if last-first>=10 then break end
   elseif n>goal then
    if not first then first=t;last=t end
    break
   end
   if goal>n and goal-n<=6 and t-cutTime>=64 then
    previous,previousTime=cut,cutTime
    lastPoint,closePoint=closePoint,checkpoint(lastPoint and lastPoint.s)
    cut,cutTime=closePoint,t
   end
   local old=n
   if frameStep() then return end
   t=t+1;still=n==old and still+1 or 0
   if still>=1300 then return end
  end
  local seen={}
  local center=math.floor((first+last)/2)
  -- Try the predicted input first. On a miss keep a state just before
  -- the transition and sweep every video frame around the turn latency.
  local waits={center-8,first-18}
  for k=first-12,first-4 do waits[#waits+1]=k end
  waits[#waits+1]=last-6
  for i,wait in ipairs(waits) do
   wait=math.max(0,wait)
   if not seen[wait] then
    check()
    local absolute=wait
    seen[wait]=true
    if wait>=cutTime then back(cut);wait=wait-cutTime
    elseif wait>=previousTime then back(previous);wait=wait-previousTime
    else back(warm) end
    if not press(nil,0,wait) and n<=goal then
     if i==2 and absolute>0 then
      framePoint=checkpoint(framePoint and framePoint.s)
      cut,cutTime=framePoint,absolute
     end
     local before,s,start=n,seed(),ticks
     if press(dir,2,14) then
      local value=battle(before,s,start)
      if value then return value end
     end
     tries=tries+1
    end
   end
  end
 end
 -- Nearby NPCs can repeatedly jump over the same turn (e.g. 197 -> 199)
 -- even with different button delays if both warm-up steps happen too
 -- early. On a moving B2W2 field, defer the steps until much closer.
 -- Retain the original checkpoint for all of the established approaches.
 if not bw and goal-n>18 then
  local earlier=rootPoint
  local idle=0
  local look=rw(pos+24)==0x4000 and "right" or "left"
  -- Without Chatot, reaching this branch means the turn shortcut
  -- was already unsafe. Do not replay the same failed shortcut.
  while birds and n<goal-18 do
   local prev=n
   if press(look,2,12) or n==prev or n>prev+3 or raw(pos,16)~=tile or n>goal-13 then
    back(earlier);break
   end
   look=opposite(look)
  end
  while n<goal-18 and idle<1300 do
   local prev=n
   if frameStep() then break end
   idle=n==prev and idle+1 or 0
  end
  if n>=goal-18 and n<=goal-6 and rd(mt+2496)==idx and rd(id)==partyID and raw(pos,16)==tile then
   rootPoint=checkpoint()
   for i,delay in ipairs({2,13,0,5}) do
    local extra=math.max(0,preferred-1)
    if i>2 then extra=extra<2 and extra+1 or 1 end
    local result=settle(i%2==1 and "right" or "left",delay,extra,false)
    if result then return result end
   end
  end
  rootPoint=earlier
  usable,early=false,false
 end
 local warmups=not bw and math.max(0,preferred-1) or 0
 local order={warmups}
 for k=0,3 do if k~=warmups then order[#order+1]=k end end
 for i,delay in ipairs({0,5,13,2,20,8,17,26}) do
  check()
  local turn=not bw and i<=4
  local dir=i%2==1 and "left" or "right"
  if turn then dir=opposite(dir);delay=({2,13,0,5})[i] end
  local result=settle(dir,delay,order[math.ceil(i/2)],false)
  if result then return result end
 end
 if early or not usable or bw then
  for _,dir in ipairs({"left","right"}) do
   local result=settle(dir,0,0,true)
   if result then return result end
  end
 end
 return not usable and "BLOCKED" or early and "EARLY" or "MISS"
end

-- No NPC draws on this tile. Use only short turns while the step
-- counter still suppresses encounters. Check the tile and IV cursor on
-- every input and keep a nearby point even for a very long advance.
local function turnAdvance(goal)
 clearBranch()
 active=true;speed(true);check()
 local n=restore(goal)
 local pos=id+(bw and 0x1A94C or 0x1CA4C)
 local tile,tid,idx=raw(pos,16),rd(id),rd(mt+2496)
 local dir=rw(pos+24)==0x4000 and "right" or "left"
 while n<goal do
  check()
  if n%16==0 then put("beat","WAIT "..n.." / "..goal) end
  local before=rd(rng)
  for t=1,12 do frame(t<=2 and {[dir]=true} or {}) end
  if rd(mt+2496)~=idx or rd(id)~=tid or raw(pos,16)~=tile or rd(rng)~=nextlow(before) then return "BLOCKED" end
  n=n+1
  if goal-n==60 or goal-n==16 or goal-n==4 or n==goal then remember(n) end
  dir=dir=="left" and "right" or "left"
 end
 return "READY"
end

-- The player opted into Chatot after an idle skip. Keep the original
-- marks isolated and never replay a long advance if the mark is missing.
local function fixedBird(goal)
 clearBranch()
 active=true;speed(true);check()
 if not birds or birds.still or storm then return "NONE" end
 local base
 if marks.fixed and marks.fixed.goal==goal then
  savestate.load(marks.fixed.state)
  assert(seed()==marks.fixed.seed,"DESYNC")
  base=marks.fixed.n
 else base=restore(math.max(0,goal-64)) end
 if goal-base>260 or goal-base<8 then return "NONE" end
 local pos=id+(bw and 0x1A94C or 0x1CA4C)
 local loc,tid,idx=raw(pos,26),rd(id),rd(mt+2496)
 local from=chatter(goal,base,false)
 assert(from and from<=goal,"BIRD_RETURN")
 assert(raw(pos,26)==loc and rd(id)==tid and rd(mt+2496)==idx,"DESYNC")
 plainPath=marks;marks={};branchFloor=from
 remember(from)
 return "BRANCH "..base.." "..from
end
local function command(op)
 -- Only the isolated new-game session can request naming controls.
 -- Snapshot the frame after releasing the keys. Never alter game memory.
 local nameButton,px,py,duration,period=op:match("^INTRO5 (%a+) (%d+) (%d+) (%d+) (%d+)$")
 if nameButton then
  assert("__FRESH5__"=="1" and not origin and
    (nameButton=="none" or nameButton=="A" or nameButton=="B" or
     nameButton=="left" or nameButton=="right" or nameButton=="down" or nameButton=="up" or
     nameButton=="pen" or nameButton=="start"),"INVALID")
  px,py,duration,period=tonumber(px),tonumber(py),tonumber(duration),tonumber(period)
  assert(px<256 and py<192 and duration>=1 and duration<=240 and (period==0 or period>=10),"INVALID")
  speed(true)
  for i=1,duration do
   if i%16==1 then check() end
   local on=(period==0 and i or ((i-1)%period+1))<=4 and i<=duration-3
   local pen=on and nameButton=="pen"
   frame(on and nameButton~="pen" and nameButton~="none" and {[nameButton]=true} or nil,
         pen and px or nil,pen and py or nil,i>=duration-2)
  end
  assert(put("intro.gd",gui.gdscreenshot()),"INTRO_IMAGE")
  return "OK"
 end
 local fixedGoal=op:match("^FIXED_BIRD (%d+)$")
 if fixedGoal then return fixedBird(tonumber(fixedGoal)) end
 local turns=op:match("^TURN_SCENT (%d+)$")
 if turns then return turnAdvance(tonumber(turns)) end
 local land=op:sub(1,6)=="WALK5 " and tonumber(op:match(" LAND(%d)$") or "")
 if land then op=op:sub(1,-7) end
 local walkDraw,walkPID,quiet,prior,walkTarget,cost=op:match("^WALK5 (%d+) (%x%x%x%x%x%x%x%x) ([01]) (%d) ?(%d*) ?(5?)$")
 if walkDraw then return walkWindow(tonumber(walkDraw),walkPID,quiet=="1",tonumber(prior),tonumber(walkTarget) or tonumber(walkDraw),tonumber(cost) or 4,land) end
 local limit,dist,allowed=op:match("^ROD_PATH (%d+) (%d+) ([,0-9]+)$")
 if limit then return varyPath("ROD",tonumber(limit),tonumber(dist),allowed) end
 local kindAlt,drawAlt,nAlt=op:match("^REPATH (%u+) (%d+) (%d+)$")
 if kindAlt then return varyPath(kindAlt,tonumber(drawAlt),tonumber(nAlt)) end
 if op=="CLEAR_BRANCH" then clearBranch();return "OK" end
 if op=="BACK" or op=="SNAP" or op=="KEEP5" or op=="SAVE" or op=="LOAD" then clearBranch() end
 local scentDraw=op:match("^SCENT_PLAN (%d+)$")
 if scentDraw then return scentWindow(tonumber(scentDraw)) end
 if op=="RECORDED5" then return rb(id+0x40ec)==1 and "YES" or "NO" end
 local verify=tonumber(op:match("^PARTY5 VERIFY (%d+)$"))
 if op=="PARTY5" or verify then
  restore();active=true
  local count=rb(party-4)
  if count>6 then return "-" end
  local function readTeam()
   local a={}
   for j=0,count-1 do
    local at=party+220*j
    if rw(at+4)%4~=0 then return "-" end
    a[#a+1]=raw(at,220)
   end
   return table.concat(a," ")
  end
  if not verify then return readTeam() end
  -- Observe a short neutral interval, then restore the exact selection.
  -- No new anchor, inputs, writes to RAM or movement of the user's RNG.
  assert(verify==2 or verify==8 or verify==24,"INVALID")
  local pos=id+(bw and 0x1A94C or 0x1CA4C)
  local function signature()
   local key=hex(rd(id))..raw(pos,16)..hex(rw(pos+24))..hex(rd(mt+2496))..hex(rb(party-4))
   for j=0,count-1 do key=key..hex(rd(party+j*220)) end
   return key
  end
  local start=signature()
  local last,data
  for j=1,verify+1 do
   check();frame()
   if signature()~=start then break end
   if j==verify then last=readTeam() end
   if j==verify+1 then data=readTeam() end
  end
  restore()
  if data and data==last then return data end
  return "-"
 end
 local required,stopped=op:match("^BIRDS ([1-6]) ([01]) STRICT$")
 if required then birds={slot=tonumber(required),still=stopped=="1",strict=true};return "OK" end
 local slot,still=op:match("^BIRDS (%d) (%d)$")
 if slot then birds=slot~="0" and {slot=tonumber(slot),still=still=="1"} or nil;return "OK" end
 if op=="KEEP5" then
  restore();savestate.save(6)
  savedSeed={origin=origin,storm=storm,marks=marks,view=originView,birds=birds,idle=idleWater,miss=missedCast,verified=verified,
             boot=bootSample,entry=entrySample,mt=entryIndex}
  return origin
 end
 if op=="RETURN5" then
  local v=assert(savedSeed,"DESYNC")
  savestate.load(6);assert(seed()==v.origin,"DESYNC")
  origin,storm,marks,originView,birds,idleWater,missedCast,verified=v.origin,v.storm,v.marks,v.view,v.birds,v.idle,v.miss,v.verified
  bootSample,entrySample,entryIndex=v.boot,v.entry,v.mt
  savestate.save(7);savedSeed=nil
  return snapshot()
 end
 if op=="ACCEPT5" then savedSeed=nil;return "OK" end
 if op=="RESET5" and savedSeed then
  speed(true);check()
  for j=1,15 do frame({L=true,R=true,start=true,select=true}) end
  playOpening(225,false);return seed()
 end
 local store=op:match("^STORE5 ([12])$")
 if store and savedSeed then
  local v=savedSeed[store] or {s=savestate.create()}
  savestate.save(v.s);v.seed=seed();savedSeed[store]=v;return "OK"
 end
 local pick=op:match("^PICK5 ([12])$")
 if pick and savedSeed then
  local v=assert(savedSeed[pick],"DESYNC")
  savestate.load(v.s);assert(seed()==v.seed,"DESYNC");return v.seed
 end
 if op=="OPEN5" and savedSeed then
  playOpening(bw and 580 or 865,true);playOpening(550,false)
  rememberEntry(nil)
  return snapshot()
 end
 local savehit=op:match("^KEEPHIT ([012])$")
 if savehit then
  assert(rd(foe)~=0 and rb(foe-4)>=1 and rb(foe-4)<=2,"DESYNC")
  verified=verified or {}
  local s=verified[savehit] and verified[savehit].s or savestate.create();savestate.save(s)
  verified[savehit]={s=s,origin=origin,trainer=rd(id)}
  return "OK"
 end
 local loadhit=op:match("^USEHIT ([012])$")
 if loadhit then
  active=true;local battle=verified and verified[loadhit];assert(battle and battle.origin==origin,"DESYNC")
  savestate.load(battle.s)
  assert(rd(id)==battle.trainer and rd(foe)~=0,"DESYNC")
  return raw(foe,220).." "..(rb(foe-4)==2 and raw(foe+220,220) or "-")
 end


 if op=="TRAINER5" and "__FRESH5__"=="1" then return raw(id-16,32) end
 if op=="PING" then return "DS5" end
 if op=="RTC" then
  local function v(i) return memory.readbyte(0x023FFDE8+i) end
  return string.format("%02X%02X%02X%02X%02X%02X",v(0),v(1),v(2),v(4)%64,v(5),v(6))
 end
 local name=op:match("^VIEW (SP5_%x+)$")
 if name then view=assert(io.open([[\\.\pipe\]]..name,"wb"));return "VIEW" end
 if bw and (op=="ENTERBW" or emu.stableBoot and op=="ENTERFAST") then
  playOpening(768,true);playOpening(580,false)
  if emu.stableBoot then ensureContinued() end
  if bootSample then rememberEntry(bootSample) end
  return snapshot()
 end
 if emu.stableBoot and not bw and op=="ENTERFAST" then
  playOpening(1080,true);playOpening(600,false)
  if bootSample then rememberEntry(bootSample) end
  return snapshot()
 end
 if (code=="IRBJ" or code=="IRAJ") and origin then
  if op=="KEEPBOX" then restore();savestate.save(6);return "OK" end
  if op=="RESTOREBOX" then
   savestate.load(6);origin=seed();marks={};savestate.save(7)
   return snapshot()
  end
  if op=="RESETBOX" then
   speed(true);check()
   for j=1,15 do frame({L=true,R=true,start=true,select=true}) end
   playOpening(225,false)
   return seed()
  end
  if op=="OPENBOX" then
   playOpening(580,true);playOpening(520,false)
   return snapshot()
  end
 end
 if op=="CART" then savestate.save(5);return "OK" end
 if op=="SAVE" then reset();frame();frame();savestate.save(2);return "OK" end
 if op=="LOAD" then savestate.load(2);return "OK" end
 if op=="SNAP" then
  birds=nil;verified=nil
  if fast then reset();frame();frame() end
  local data=snapshot()
  origin=seed();marks={};storm=nil;idleWater=false;missedCast=nil;savestate.save(7)
  -- On FastDS, the first frame after restoring cannot yet render the 3D layer.
  originView=emu.stableBoot and view and gui.gdscreenshot() or nil
  if entrySample and entryIndex then return data.." "..(bootSample or "0").." "..entrySample.." "..entryIndex end
  return data
 end
 if op=="SCENT_LEAD" then
  restore();active=true
  for t=0,48 do
   if rw(party+4)%4==0 then return raw(party,220) end
   frame()
  end
  error("NOTREADY")
 end
 if op=="ROD_CHECK" then
  restore();active=true
  local rod=false
  for slot=bag+0x4d8,bag+0x624,4 do
   if rw(slot)==447 and rw(slot+2)>0 then rod=true;break end
  end
  assert(rod,"NO_ROD")
  rodShortcuts()
  return "READY"
 end
 -- Save just before an A press in the Route 7 storm. Idle there using
 -- normal inputs only. Never replace the player's indoor return point.
 if op=="STORM" then
  restore();active=true;speed(true)
  assert(roam and rb(roam+18)~=1,"NOTREADY")
  storm=nil;marks={}
  if view and not originView then originView=gui.gdscreenshot() end
  for tick=1,1052 do
   if tick%16==1 then check() end
   frame(tick<=30 and {down=true} or (tick-31)%14<3 and {A=true} or {})
  end
  local start=seed()
  local state=savestate.create()
  savestate.save(state)
  -- Verify that releasing A actually holds the encounter and advances
  -- the PID RNG. Text speed, weather and ROM revisions can differ.
  local changed=0
  for i=1,1024 do
   if i%16==1 then check() end
   local prev=rd(rng)
   frame()
   if rb(roam+18)==1 then return "INDOOR" end
   if i>768 and rd(rng)~=prev then changed=changed+1 end
  end
  if changed<32 then return "INDOOR" end
  storm={state=state,seed=start}
  return start
 end
 local draws=op:match("^STORMPLAN ([%d ]+)$")
 if draws then
  active=true
  local plan={}
  for part in draws:gmatch("%d+") do
   local draw=tonumber(part)
   assert(storm and draw>(plan[#plan] or 0) and draw<=3000000,"NOMOVE")
   plan[#plan+1]=draw
  end
  local from=restore(math.max(0,plan[1]-1024),true)
  speed(true)
  return approach(plan[#plan],0,from,plan)
 end
 if op=="MOTION" or op=="STEP_STYLE" or op=="TURN_CHECK" then
  restore();active=true;speed(true)
  local before=rd(rng)
  for i=1,(op=="TURN_CHECK" and 0 or 1300) do
   if i%16==1 then check() end
   frame()
   if rd(rng)~=before then return "MOVING" end
  end
  if op~="MOTION" then
   local oldMT=rd(mt+2496)
   local pos=id+(bw and 0x1A94C or 0x1CA4C)
   local tile=raw(pos,16)
   -- Stand still if it is safe to turn. A real trial distinguishes a
   -- one-draw grace turn from a live encounter check, without assuming
   -- all saves on a given route start with the same step counter.
   for _,dir in ipairs({"left","right"}) do
    check()
    for t=1,12 do frame(t<=2 and {[dir]=true} or {}) end
    if rd(mt+2496)~=oldMT or raw(pos,16)~=tile then return "STILL" end
    if rd(rng)~=before then return rd(rng)==nextlow(before) and "GRACE" or "STILL" end
   end
  end
  return "STILL"
 end
 if op=="BACK" then restore();return snapshot() end
 if op=="SHADOW5" then
  restore()
  local pos=id+(bw and 0x1A94C or 0x1CA4C)
  local spot=id+(bw and 0x22058 or 0x23df0)
  local map,x,y=rw(pos),rw(pos+6),rw(pos+14)
  local u,v=rw(spot+2),rw(spot+6)
  if rw(pos+4)~=32768 or rw(pos+12)~=32768 then return "MOVING" end
  if map==0 or rw(spot)~=map or rw(spot+12)~=0x107 then return "NONE" end
  if math.abs(x-u)+math.abs(y-v)~=1 then return "FAR" end
  return table.concat({map,x,y,u,v}," ")
 end
 if op=="READ" then return snapshot() end
 local kind,n,phase,s=op:match("^TRY (%u+) (%d+) (%d+) (.+)$")
 if kind then return attempt(kind,tonumber(n),tonumber(phase),s) end
 error("INVALID")
end
local keys={"up","down","left","right","A","B","X","Y","L","R","start","select"}
local mask,x,y,expiry=0,-1,-1,0
-- A sharing violation may briefly lock a just-closed file on Windows.
-- Retry publication of the SAME result, never the input sequence.
local pendingName,pendingBody="ready","5"
while true do
 if pendingName and put(pendingName,pendingBody) then pendingName,pendingBody=nil,nil end
 local f=not pendingName and io.open(root.."cmd","rb")
 if f then
  local token,op=f:read("*l"),f:read("*l");f:close()
  if os.remove(root.."cmd") and token and token:match("^%x+$") and op then
   active=false
   jobToken,jobFrames=token,0
   local ok,result=pcall(command,op)
   jobToken=nil
   if not ok then
    -- Do not replay a queued manual key or pen press on the restored frame.
    os.remove(root.."pad.in")
    if active then pcall(restore) end
   end
   reset();mask=0;x=-1;y=-1;expiry=0
   if ok and op=="BACK" and originView and view then
    if not pcall(function() view:write(originView);view:flush() end) then view=nil end
    nextView=os.clock()+0.15
   end
   local reply,body=token..".reply",(ok and "OK " or "ERR ")..tostring(result)
   if not put(reply,body) then pendingName,pendingBody=reply,body end
  end
 end
 local p=io.open(root.."pad.in","rb")
 if p then
  mask,x,y=p:read("*n","*n","*n");p:close();os.remove(root.."pad.in");expiry=os.clock()+0.18
 end
 if not mask or os.clock()>expiry then mask=0;x=-1 end
 speed(mask>=4096)
 local b={}
 for i,k in ipairs(keys) do b[k]=math.floor(mask/2^(i-1))%2==1 end
 frame(b,x,y)
end


