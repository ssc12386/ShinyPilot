-- Save in the live game by tapping the menu. Only the game writes the cartridge.
-- A failed preflight can roll back. Once saving begins, NEVER load a state.
local function fieldSave5()
 local function rgb(img,x,y)
  local at=13+4*((192+y)*256+x)
  return img:byte(at,at+2)
 end
 local function picture()
  frame({},nil,nil,true)
  return gui.gdscreenshot()
 end
 local function wait_frames(n)
  for k=1,n do frame({}) end
 end
 local function tap(x,y)
  for k=1,4 do frame({},x,y) end
  frame({})
 end
 local function saveButton(img)
  -- Both games draw a red close glyph and a purple notebook/quill.
  -- Number and order of entries vary before the party and Pokédex unlock.
  local red=0
  for y=172,188 do for x=227,245 do
   local r,g,b=rgb(img,x,y)
   if r>=185 and r>g+75 and r>b+95 then red=red+1 end
  end end
  if red<15 then return end
  local found
  for row=0,2 do for col=0,1 do
   local px,py=col*128,43+row*48
   local n=0
   for y=py-12,py+11 do for x=px+3,px+41 do
    local r,g,b=rgb(img,x,y)
    if b>=184 and b>=g+42 and r>=g+22 and r>=80 and r<=b then n=n+1 end
   end end
   if n>=55 then
    if found then return end
    found={px+56,py+3}
   end
  end end
  return found
 end
 local function confirm(img)
  -- Two separate answer buttons must be visible on the save card.
  local r,g,b=rgb(img,6,10)
  if r<232 or g<232 or b<232 then return false end
  for _,cy in ipairs({60,84}) do
   local n=0
   for y=cy-4,cy+4,2 do for x=225,241,2 do
    r,g,b=rgb(img,x,y)
    if r<85 and g<128 and b>=70 and b>r+15 then n=n+1 end
   end end
   if n<18 then return false end
  end
  return true
 end
 local function returned(before,now)
  local matched,total=0,0
  for y=13,185,16 do for x=7,248,16 do
   local r,g,b=rgb(before,x,y)
   local u,v,w=rgb(now,x,y)
   if math.abs(r-u)+math.abs(g-v)+math.abs(b-w)<49 then matched=matched+1 end
   total=total+1
  end end
  return matched*100>=total*64
 end
 local ver=rb(id+11)
 if ver<20 or ver>23 or rb(party-4)>6 then return "FIELD" end
 local original,team=rd(id),rb(party-4)
 local prior=savestate.create()
 savestate.save(prior)
 local confirmed=false
 local function save()
  speed(true)
  local first=picture()
  if saveButton(first) or confirm(first) then return "MENU" end
  for k=1,5 do frame({X=true}) end
  local hit
  for k=1,5 do
   wait_frames(24)
   hit=saveButton(picture())
   if hit then break end
  end
  if not hit then return "FIELD" end
  if original~=rd(id) or team~=rb(party-4) then return "FIELD" end
  wait_frames(13)
  tap(hit[1],hit[2])
  local can=false
  for k=1,20 do
   wait_frames(16)
   if confirm(picture()) then
    wait_frames(9)
    if confirm(picture()) then can=true;break end
   end
  end
  if not can or original~=rd(id) or team~=rb(party-4) then return "PROMPT" end
  confirmed=true
  tap(221,60)
  -- Do not press A/B on a timer. Wait for the live bottom screen to come
  -- back. This also accommodates a slower full save on the first attempt.
  local frames,clear=0,0
  while frames<3000 do
   wait_frames(29);frames=frames+30
   local img=picture()
   if frames%120==0 then put("beat","FIELD_SAVE "..frames) end
   if frames>=180 and returned(first,img) then
    clear=clear+1
    if clear>=2 then
     if original~=rd(id) or team~=rb(party-4) then return "CHANGED" end
     return "SAVED"
    end
   else clear=0 end
  end
  return "WAIT"
 end
 local ok,answer=pcall(save)
 if not confirmed then
  savestate.load(prior)
  reset()
  if view then pcall(paint) end
 end
 if not ok then return confirmed and "WAIT" or "FIELD" end
 return answer
end
