// Bake Three's scene graph, not a camera view. Geometry is shared between instances,
// while interactive objects and moving decorations keep their original pivots.
import { mkdir, writeFile, readFile, copyFile } from 'node:fs/promises';
import { gzipSync, inflateSync } from 'node:zlib';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { createServer } from 'vite';

const root = fileURLToPath(new URL('../', import.meta.url));
const out = new URL('../../Assets/Resources/Scenery/', import.meta.url);
await mkdir(out, { recursive: true });

// Fontsource distributes WOFF1, Unity imports sfnt. Expand the existing tables
// without changing glyphs or metrics, and ship the accompanying OFL licenses.
async function font(family, face, name) {
  const dir = root + 'node_modules/@fontsource/' + family + '/';
  const src = await readFile(dir + 'files/' + family + '-latin-' + face + '.woff');
  const n = src.readUInt16BE(12);
  const ttf = Buffer.alloc(src.readUInt32BE(16));
  src.copy(ttf, 0, 4, 8);
  const power = Math.floor(Math.log2(n));
  [n, 16 << power, power, 16*n - (16 << power)].forEach((v,i) => ttf.writeUInt16BE(v,4+2*i));
  let at = 12 + n*16, head;
  for (let i=0; i<n; i++) {
    const p = 44+i*20, q = 12+i*16;
    const offset = src.readUInt32BE(p+4), len = src.readUInt32BE(p+8), size = src.readUInt32BE(p+12);
    src.copy(ttf,q,p,p+4);
    src.copy(ttf,q+4,p+16,p+20);
    ttf.writeUInt32BE(at,q+8);
    ttf.writeUInt32BE(size,q+12);
    const data = src.subarray(offset, offset+len);
    (len === size ? data : inflateSync(data)).copy(ttf,at);
    if (src.toString('ascii',p,p+4)==='head') head = at;
    at += (size+3)&~3;
  }
  ttf.writeUInt32BE(0,head+8);
  let sum=0;
  for (let i=0; i<ttf.length; i+=4) sum=(sum+ttf.readUInt32BE(i))>>>0;
  ttf.writeUInt32BE((0xb1b0afba-sum)>>>0,head+8);
  await writeFile(new URL(name+'.ttf',out),ttf);
  await copyFile(dir+'LICENSE',new URL(family+'-LICENSE.txt',out));
}
await font('alegreya','700-normal','Alegreya');
await font('alegreya','500-normal','AlegreyaMedium');
await font('alegreya','500-italic','AlegreyaItalic');
await font('grenze-gotisch','700-normal','Grenze');

const server = await createServer({root,server:{host:'127.0.0.1',port:0,hmr:false}});
let browser;
try {
  await server.listen();
  browser = await chromium.launch({channel:process.env.CHROME_CHANNEL || undefined});
  const page = await browser.newPage();
  await page.goto(server.resolvedUrls.local[0]+'game_config.json');
  const count = await page.evaluate(async () => {
    const T = await import('/node_modules/three/build/three.module.js');
    const {ArenaBuilder:arena} = await import('/src/arena/arenaBuilder.ts');
    const {ARENA_THEME_BLUEPRINTS:layouts} = await import('/src/arena/arenaThemeBlueprints.ts');
    const {ConfigManager} = await import('/src/config/configManager.ts');
    const {weatheringReady,patina} = await import('/src/core/weathering.ts');
    await weatheringReady;
    if (patina.image.width !== 1024) throw Error('Missing patina');
    const cfg = ConfigManager.current.arena;
    Object.assign(cfg,(await (await fetch('/game_config.json')).json()).arena);
    const scene = new T.Scene(), sun = new T.DirectionalLight(), hemi = new T.HemisphereLight(), ambient = new T.AmbientLight();
    arena.attachScene(scene);
    arena.attachLighting(ambient,hemi,sun);
    window.bake = (id,clip) => {
      if (!clip) {
        arena.buildArena(id);
        // The rules editor can add more pillars than the default configuration.
        // Preserve the default mosaic and spawn layout, then export the extra towers.
        const bp = layouts[id-1];
        const pillars = arena.arenaRoot.children.filter(o=>o.name.startsWith('RunePillar_'));
        if (pillars.length < bp.pillarLayout.length) {
          for (const o of pillars) o.removeFromParent();
          arena.buildThemedPillars(bp,arena.createThemeMaterials(bp),cfg.arenaWidth,cfg.arenaDepth,bp.pillarLayout.length-bp.pillarDelta);
        }
      }
      const geometries = new Map(), materials = new Map(), animations = new Map();
      const images = {}, paints = [], nodes = [], chunks = [];
      const light = (c,k) => c.toArray().map(v=>v*k);
      const lights = [light(sun.color,sun.intensity),light(ambient.color,ambient.intensity),
        light(hemi.color,hemi.intensity),light(hemi.groundColor,hemi.intensity)];
      const meshId = g => {
        if (geometries.has(g)) return geometries.get(g);
        const index = geometries.size;
        geometries.set(g,index);
        if (!g.attributes.normal) g.computeVertexNormals();
        const {position:p, normal:n, color:c, uv} = g.attributes;
        const v = new Float32Array(p.count*11);
        for (let i=0;i<p.count;i++) {
          v.set([p.getX(i),p.getY(i),-p.getZ(i),n.getX(i),n.getY(i),-n.getZ(i),
            uv?.getX(i)??0,uv?.getY(i)??0,c?.getX(i)??1,c?.getY(i)??1,c?.getZ(i)??1],11*i);
        }
        const tris = new Uint32Array(g.index?.count??p.count);
        for (let i=0;i<tris.length;i++) tris[i]=g.index?g.index.getX(i):i;
        chunks.push(new Uint32Array([p.count,tris.length]),v,tris);
        return index;
      };
      const paintId = m => {
        if (materials.has(m)) return materials.get(m);
        const index = paints.length;
        materials.set(m,index);
        const u = m.uniforms;
        const kind = u?.ripples ? 'Water' : u?.tint ? 'Portal' : 'Surface';
        if (m.isShaderMaterial && kind==='Surface') throw Error('Unknown effect');
        const map = m.map;
        let texture = '';
        if (map) {
          texture = map===patina ? 'Patina' : m===arena.floorMaterial ? 'Floor'+id : 'Terrain'+id;
          if (m!==arena.floorMaterial && !images[texture] && (map!==patina || id===1))
            images[texture]=map.image.toDataURL('image/jpeg',.97).split(',')[1];
        }
        paints.push({kind,texture,repeat:map?.repeat.toArray(),offset:map?.offset.toArray(),
          color:(m.color??u.tint?.value??u.water.value).toArray(), emission:m.emissive?.toArray(),
          metal:m.metalness??0,rough:m.roughness??1,alpha:m.opacity,unlit:!!m.isMeshBasicMaterial,
          doubleSided:m.side===T.DoubleSide,transparent:m.transparent,vertex:m.vertexColors,
          foam:u?.foam?.value.toArray(),glow:u?.glow?.value.toArray(),size:u?.size?.value.toArray()});
        return index;
      };
      for(const a of arena.bobbingDecor) animations.set(a.obj,[1,a.phase,a.speed,a.amp,a.spinY]);
      for(const a of arena.driftingMotes) animations.set(a.mesh,[2,a.phase,a.speed]);
      for(const a of arena.wavingBanners) animations.set(a.pivot,[3,a.phase]);
      for(const a of arena.brazierFlames) animations.set(a.mesh,[4,a.phase]);
      // Give interactive submeshes stable names independent of the art's labels.
      for(const b of arena.barrels) {
        b.bodyMesh.name='Body'; b.fuseSpark.name='Spark'; b.warningRing.name='Warning';
      }
      for(const f of arena.foliage) f.swayGroup.name='Sway';
      if(arena.fountain) {
        const f=arena.fountain;
        f.waterRing.name='Water'; f.crystal.name='Crystal'; f.chargeRing.name='Charge';
      }
      const skip = new Set([arena.suddenDeathRing,...arena.runes.flatMap(r=>[r.gem,r.halo])]);
      const add = (o,parent) => {
        if(skip.has(o)) return;
        // The dynamic instance buffers are replaced with their unbatched articulated source.
        if(o.isInstancedMesh && o.instanceMatrix.usage===T.DynamicDrawUsage) return;
        const emit = (p,q,s) => {
          const index=nodes.length;
          nodes.push({parent,name:o.name,p:[p.x,p.y,-p.z],q:[-q.x,-q.y,q.z,q.w],s:s.toArray(),
            mesh:o.isMesh?meshId(o.geometry):-1,paint:o.isMesh?paintId(o.material):-1,
            cast:o.castShadow,receive:o.receiveShadow,hidden:!o.visible,anim:animations.get(o)});
          for(const child of o.children) add(child,index);
        };
        if(o.isInstancedMesh){
          const mat=new T.Matrix4(),p=new T.Vector3(),q=new T.Quaternion(),s=new T.Vector3();
          o.updateMatrix();
          for(let i=0;i<o.count;i++){
            o.getMatrixAt(i,mat);
            mat.premultiply(o.matrix).decompose(p,q,s);
            emit(p,q,s);
          }
        } else emit(o.position,o.quaternion,o.scale);
      };
      if (clip) {
        for (const {object, frames, start} of clip) {
          nodes.push({name:object.name,mesh:object.geometry ? meshId(object.geometry) : -1,
            paint:object.material ? paintId(object.material) : -1,start,frames});
        }
      } else {
        for(const obj of [...arena.arenaRoot.children,...arena.animatedDecor.children]) add(obj,-1);
      }
      const meta={width:cfg.arenaWidth,depth:cfg.arenaDepth,nodes,paints,lights:lights.flat(),meshes:geometries.size};
      let binary='';
      for (const a of chunks) {
        const bytes=new Uint8Array(a.buffer);
        for(let i=0;i<bytes.length;i+=16384) binary+=String.fromCharCode(...bytes.subarray(i,i+16384));
      }
      return {meta,images,geometry:btoa(binary)};
    };
    // Sample the actual web effects as local 3D transform tracks. A seeded
    // export keeps debris trajectories stable across repeated asset builds.
    const {VisualFactory:vfx} = await import('/src/core/visualFactory.ts');
    const {ClassCatalog} = await import('/src/classes/classCatalog.ts');
    const {spawnClassDeathSpectacle} = await import('/src/classes/classDeathEffects.ts');
    const {AbilityVisuals} = await import('/src/classes/abilityVisuals.ts');
    window.effect = id => {
      const stage = new T.Scene(), zero = new T.Vector3(), forward = new T.Vector3(0,0,-1);
      const tracks = new Map(), matrix = new T.Matrix4();
      const p = new T.Vector3(), q = new T.Quaternion(), s = new T.Vector3();
      let seed = 23;
      const random = Math.random;
      Math.random = () => ((seed = (Math.imul(seed,1664525)+1013904223)>>>0) / 4294967296);
      vfx.attachScene(stage);
      if (id==='Slam') AbilityVisuals.spawnAegisShockwave(stage,zero,4);
      else if (id==='Volley') AbilityVisuals.spawnVolleyArcFlash(stage,zero,forward);
      else if (id==='Slash') AbilityVisuals.spawnPhantomSlashTrail(stage,zero,forward,1);
      else spawnClassDeathSpectacle(stage,ClassCatalog.get(id),zero,forward);
      for(let frame=0; frame<160 && stage.children.length; frame++) {
        stage.updateMatrixWorld(true);
        stage.traverseVisible(object=>{
          if (!object.isMesh) return;
          for (let i=0;i<(object.isInstancedMesh ? object.count : 1);i++) {
            const key=object.uuid+':'+i;
            if (!tracks.has(key)) tracks.set(key,{object,start:frame,frames:[]});
            if (object.isInstancedMesh) {
              object.getMatrixAt(i,matrix);
              matrix.premultiply(object.matrixWorld);
            } else matrix.copy(object.matrixWorld);
            matrix.decompose(p,q,s);
            const values=[p.x,p.y,-p.z,-q.x,-q.y,q.z,q.w,s.x,s.y,s.z,object.material.opacity];
            if (!values.every(Number.isFinite)) throw Error('Invalid transform in '+id);
            tracks.get(key).frames.push(...values.map(x=>Math.round(x*10000)/10000));
          }
        });
        vfx.updateEffects(1/30,1/30);
      }
      vfx.clearTransientEffects();
      Math.random = random;
      if (!tracks.size) throw Error('Empty clip '+id);
      return window.bake(0,tracks.values());
    };
    const {ClassVisualBuilder} = await import('/src/classes/classVisualBuilder.ts');
    const {updateCharacterAnimation} = await import('/src/classes/classAnimator.ts');
    window.fighter = id => {
      const rig = ClassVisualBuilder.buildCharacterMesh(new T.Group(),ClassCatalog.get(id),true);
      // Keep each independently moving surface and its outline together. Sample
      // all states in model space, including the weapon tip used for aiming.
      const tracks = [];
      for (const object of [...rig.bodyMeshes,rig.weaponMuzzle]) {
        const start = tracks.length;
        const frames = [];
        tracks.push({object,start,frames});
        const outline = object.children.find(o=>rig.outlineMeshes.includes(o));
        if (outline) tracks.push({object:outline,start,frames:[]});
      }
      const p = new T.Vector3(), q = new T.Quaternion(), s = new T.Vector3();
      const motions = [];
      const stride = [.82,1.12,1,1.06,1.32,.82,1.06,.82][id];
      function sample(name,count,seconds,state) {
        const offset = tracks[0].frames.length/10;
        motions.push({name,count,offset});
        for (let i=0;i<count;i++) {
          const t=i/(count-1);
          const pose = {classId:id, dt:.1, clock:t*seconds, fighterScale:1, planarSpeed:0, walkPhase:0,
            attackAnimProgress:0, attackSwingParity:1, abilityAnimProgress:0, jumpFlipProgress:0,
            bowChargeNorm:0, ...state(t)};
          updateCharacterAnimation(rig,pose);
          if (rig.nockedArrow) rig.nockedArrow.position.z=.05-pose.bowChargeNorm*.32;
          rig.root.updateMatrixWorld(true);
          for (const [index,{object,start,frames}] of tracks.entries()) {
            if (index!==start) continue;
            object.matrixWorld.decompose(p,q,s);
            const values=[p.x,p.y,-p.z,-q.x,-q.y,q.z,q.w,s.x,s.y,s.z];
            if (!values.every(Number.isFinite)) throw Error('Invalid '+name+' pose for '+object.name);
            frames.push(...values.map(x=>Math.round(x*10000)/10000));
          }
        }
      }
      sample('Idle',97,4,()=>({}));
      sample('Run',25,.52,t=>({planarSpeed:7.5,walkPhase:t*Math.PI*2/stride}));
      sample('Dash',9,.2,()=>({isDashing:true,planarSpeed:10}));
      sample('Swim',25,1,t=>({isSwimming:true,planarSpeed:4,walkPhase:t*Math.PI*2}));
      sample('Float',33,2,t=>({isSwimming:true,walkPhase:t*Math.PI*2}));
      for(let jumpVariant=0;jumpVariant<3;jumpVariant++)
        sample('Jump'+jumpVariant,21,.55,t=>({jumpVariant,isAirborne:true,jumpFlipActive:true,jumpFlipProgress:t}));
      for (const parity of [-1,1])
        sample('Attack'+parity,15,.28,t=>({attackSwingParity:parity,attackAnimProgress:t}));
      sample('Cast',21,.45,t=>({abilityAnimProgress:t}));
      if (rig.nockedArrow) sample('Draw',21,.6,t=>({isDrawingBow:true,bowChargeNorm:t}));
      if (id===4) sample('Ambush',25,1,t=>({isEmpowered:true,isStealthed:true,planarSpeed:7.5,walkPhase:t*Math.PI*2/stride}));
      const packed = window.bake(0,tracks);
      packed.meta.motions=motions;
      packed.meta.stride=stride;
      return packed;
    };
    return layouts.length;
  });
  await mkdir(new URL('Effects/',out),{recursive:true});
  await mkdir(new URL('Rigs/',out),{recursive:true});
  const save = async (id,{meta,images,geometry}) => {
    const json=Buffer.from(JSON.stringify(meta));
    const header=Buffer.alloc(8);
    header.write('RF01');
    header.writeUInt32LE(json.length,4);
    const bytes=gzipSync(Buffer.concat([header,json,Buffer.from(geometry,'base64')]));
    await writeFile(new URL(id+'.bytes',out),bytes);
    for(const [key,value] of Object.entries(images)) {
      await writeFile(new URL(key+'.jpg',out),Buffer.from(value,'base64'));
    }
    console.log(id,meta.nodes.length,'nodes',meta.meshes,'meshes',bytes.length,'bytes');
  };
  for (let id=1;id<=count;id++) await save(id,await page.evaluate(i=>window.bake(i),id));
  for (const id of [0,1,2,3,4,5,6,7,'Slam','Volley','Slash'])
    await save('Effects/'+id,await page.evaluate(i=>window.effect(i),id));
  for (let id=0;id<8;id++) await save('Rigs/'+id,await page.evaluate(i=>window.fighter(i),id));
} finally {
  await browser?.close();
  await server.close();
}
