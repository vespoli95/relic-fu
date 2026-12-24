import { createServer } from 'vite';
import { chromium } from 'playwright';
import fs from 'node:fs';
const server=await createServer({server:{host:'127.0.0.1',port:0,hmr:false}});
await server.listen();
const b=await chromium.launch({channel:'chrome',args:['--enable-unsafe-swiftshader']});
const page=await b.newPage({viewport:{width:1280,height:720}});
page.on('pageerror',e=>console.log(String(e)));
try {
await page.goto(server.resolvedUrls.local[0]);
await page.waitForFunction(()=>document.querySelector('#hud-root')?.children.length>0);
await page.evaluate(async()=>{
 const {MatchManager:m}=await import('/src/core/matchManager.ts');
 const {ConfigManager:c}=await import('/src/config/configManager.ts');
 const {ArenaBuilder:a}=await import('/src/arena/arenaBuilder.ts');
 Object.assign(window,{m,c,a});
 for(let i=0;i<2;i++){m.toggleSlotMode(i);m.setSlotClass(i,3)}
 m.startNewMatch();
});
const out='../screenshots/web/';
fs.mkdirSync(out,{recursive:true});
await page.waitForTimeout(550);
await page.screenshot({path:out+'countdown.png'});
await page.waitForFunction(()=>window.m?.state==='Playing',null,{timeout:40000}).catch(()=>{});
await page.screenshot({path:out+'quick.png'});
for (const id of [1,2,3,4,5,6,7,8,9,10]){
 const data=await page.evaluate(id=>{
  const {m,c,a}=window;
  c.current.arena.arenaPreset=id;
  for(let i=0;i<8;i++){if(!m.slots[i].isJoined)m.toggleSlotMode(i);m.setSlotClass(i,i)}
  c.current.match.roundStartCountdown=0;
  m.startNewMatch();
  const ls=[], mats=new Map(),geo=new Set();let verts=0,total=0;
  a.arenaRoot.traverse(o=>{
   if(o.parent===a.arenaRoot&&!o.isInstancedMesh)ls.push(o.name+'('+o.children.length+')');
   if(!o.isMesh)return;
   const g=o.geometry; if(!geo.has(g)){geo.add(g);verts+=g.attributes.position.count}
   total+=g.attributes.position.count*(o.count||1);
   let t=o.material.map;
   mats.set(o.material,(t?t.image?.width+'x'+t.image?.height:'')+o.material.type);
  });
  return {id,ls:[...new Set(ls)],geo:geo.size,mats:mats.size,types:[...new Set(mats.values())],verts,total,anim:a.animatedDecor.children.length}
 },id);
 console.log(JSON.stringify(data));
 await page.waitForTimeout(350);
 await page.screenshot({path:out+'arena-'+id+'.png'});
}
}finally{await b.close();await server.close()}
