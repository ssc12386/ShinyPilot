-- Clock plans are opt-in. The boot state stays in this private emulator.
-- Never overwrite the live cartridge, an input save, or slot 6 (rollback).
local plannedBoot
if emu.stableBoot and emu.setclock and emu.framecount()==0 then
 local slot=savestate.create()
 if pcall(savestate.save,slot) then plannedBoot=slot end
end
-- All input is released before the title/menu routine runs.
local function timedButtons(mask)
 local keys={}
 for _,pair in ipairs({{2,"B"},{16,"right"},{32,"left"},{64,"up"},{128,"down"},
                       {256,"R"},{512,"L"},{1024,"X"},{2048,"Y"}}) do
  if math.floor(mask/pair[1])%2==1 then keys[pair[2]]=true end
 end
 return keys
end
local function ensureContinued()
 if not bw then return end
 local pos=id+0x1A94C
 if rw(pos)==rw(id+0x1B020) and rw(pos+4)==32768 and rw(pos+12)==32768 then return end
 -- On BW the Continue prompt sometimes opens later than the usual
 -- sequence. Never press more keys once the overworld has loaded.
 if rw(pos+4)==32768 or rw(pos+12)==32768 then return end
 playOpening(168,true);playOpening(528,false)
end
-- Continue can spend hundreds of field draws while the title routine
-- is still waiting. Only a confirmed on-foot plan can shorten this wait.
-- Observe the live position and party count first. During the neutral
-- interval no buttons are pressed, no new save is made and no slot loaded.
local function settleWalk5(entry,owner,area,x,y,count,index)
 local pos=id+0x1ca4c
 local aim=tonumber(entry:sub(9),16)
 local ready,spent,jumps,prev=0,0,0,nil
 -- The low word is only a timing hint. The client checks both complete
 -- 64-bit anchors, the chosen roll, IVs and live encounter on return.
 local function approaching(s,margin)
  local a,b=s,aim
  for i=0,4096 do
   if a==aim then return i<=margin end
   if b==s then return true end
   a,b=nextlow(a),nextlow(b)
  end
  return false
 end
 for j=1,600 do
  if j%16==1 then check() end
  frame()
  if rd(id)==owner and (rb(id+11)==22 or rb(id+11)==23) and
     rb(party-4)==count and rd(mt+2496)==index and
     rw(pos)==area and rw(id+0x1cda0)==area and
     rd(pos+4)==x*65536+32768 and rd(pos+12)==y*65536+32768 then
   local now=rd(rng)
   if prev and now~=prev then
    local z=prev
    local n=0
    repeat z=nextlow(z);n=n+1 until z==now or n==128
    if z~=now then
     -- Discontinuous scene change. Abandon this optimization entirely.
     if j<600 then playOpening(600-j,false) end
     return
    end
    spent=spent+n
    if n>1 then jumps=jumps+1 end
   end
   ready,prev=ready+1,now
   -- Require a full turn/release cycle followed by a second one.
   -- Reserve at most one observed interval for the SNAP round trip.
   if ready>=24 then
    if jumps>=3 and spent>=ready/2 and approaching(now,spent) then return end
    ready,spent,jumps=0,0,0
   end
  else
   ready,spent,jumps,prev=0,0,0,nil
  end
 end
end
local function runClock5(op)
 if op=="CAN_CLOCK5" then return plannedBoot and "YES" or "NO" end
 local replay=op:sub(1,13)=="TIME5 REPLAY "
 if replay then
  assert(not savedSeed and not entrySample and not origin,"DESYNC")
  op="TIME5 "..op:sub(14)
 end
 local at,expect,mask=op:match("^TIME5 (%d+) (%x+) (%d+)$")
 local entry,owner,area,x,y,count,index
 if not at and not bw and not replay then
  at,expect,mask,entry,owner,area,x,y,count,index=op:match("^TIME5 (%d+) (%x+) (%d+) LAND5 (%x+) (%x+) (%d+) (%d+) (%d+) (%d+) (%d+)$")
  if at then assert(#entry==16 and #owner==8,"DESYNC") end
 end
 if not at then return nil end
 assert(plannedBoot and (savedSeed or replay) and #at==14 and #expect==16,"DESYNC")
 check()
 savestate.load(plannedBoot)
 assert(emu.framecount()==0 and emu.setclock(at),"DESYNC")
 -- Apply the planned boot input through the timer sample. Do not mix in
 -- pilot UI refresh timing or clock ticks from a preceding boot.
 speed(true);local held=timedButtons(tonumber(mask));stylus.set({touch=false,x=0,y=0})
 for tick=1,20 do joypad.set(held);emu.frameadvance() end
 joypad.set({})
 check()
 local rawSeed=seed()
 if rawSeed~=expect then return "MISMATCH "..rawSeed end
 playOpening(bw and 768 or 1080,true)
 if entry then
  settleWalk5(entry,tonumber(owner,16),tonumber(area),tonumber(x),tonumber(y),tonumber(count),tonumber(index))
 else
  playOpening(bw and 580 or 600,false)
 end
 ensureContinued()
 check()
 rememberEntry(rawSeed)
 return rawSeed.." "..snapshot()
end
