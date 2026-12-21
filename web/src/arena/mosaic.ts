import * as THREE from 'three';
import { weatherGround } from '../core/weathering';
import type { ArenaThemeBlueprint, RuneKind } from './arenaThemeBlueprints';
import { runeColors, isHazard, runeRadius } from './arenaRunes';

// Base stone, enamel, metal and number of points on the central medallion.
const schemes: Record<RuneKind, [string, string, string, number]> = {
  sun: ['#dfc79e','#622b20','#d9a75a',16],
  tide: ['#80959d','#184452','#65eddc',8],
  arcane: ['#63548d','#382663','#97e6ff',6],
  thorn: ['#8f9c63','#214f35','#fee077',5],
  lava: ['#5c4752','#351e2c','#ff8833',8],
  frost: ['#a3c8dd','#20618b','#e7ffff',6],
  sand: ['#deb17a','#175662','#ffe073',4],
  bloom: ['#ad7867','#592e46','#ffb1bf',5],
  time: ['#80644f','#372836','#ffcc60',12],
  storm: ['#585d91','#262253','#5efbff',8],
};
const tau = Math.PI * 2;
type Point = [number,number];

// Bake paving, inlays, edge wear and contact shading once, in world units.
// ExtrudeGeometry's top UVs are already the local shape coordinates (x,-z).
export function mosaic(bp: ArenaThemeBlueprint, poly: Point[], w: number, d: number, count: number) {
  const kind = bp.rune;
  const [stone,ink,gold,n] = schemes[kind];
  const canvas = document.createElement('canvas');
  canvas.width = 1280;
  canvas.height = 800;
  const c = canvas.getContext('2d')!;
  const width = w + 2, depth = d + 2;
  c.translate(640,400);
  c.scale(1280/width,800/depth);
  let seed = 4049 + bp.id;
  const rand = () => (seed = seed * 16807 % 2147483647) / 2147483647;

  function path(points: Point[]) {
    c.beginPath();
    points.forEach(([x,z]) => c.lineTo(x,z));
    c.closePath();
  }
  function stroke(color: string, weight: number) {
    c.lineWidth = weight;
    c.strokeStyle = color;
    c.stroke();
  }
  function fill(color: string) {
    c.fillStyle = color;
    c.fill();
  }
  function circle(r: number) {
    c.beginPath();
    c.arc(0,0,r,0,tau);
  }
  function repeat(times: number, draw: (i: number) => void) {
    c.save();
    for (let i=0;i<times;i++) {
      draw(i);
      c.rotate(tau/times);
    }
    c.restore();
  }
  c.fillStyle = stone;
  c.fillRect(-width/2,-depth/2,width,depth);
  c.fillStyle = '#170e10aa';
  c.fillRect(-width/2,-depth/2,width,depth);
  const wood = kind === 'bloom' || kind === 'tide';
  const hex = kind === 'frost' || kind === 'storm' || kind === 'lava';
  const tw = hex ? 2.08 : wood ? 4.8 : kind === 'sand' ? 3 : 2.12;
  const th = hex ? Math.sqrt(3)*tw/2 : wood ? .75 : 1.62;
  for (let j=-Math.ceil(depth/th);j<=Math.ceil(depth/th);j++) {
    for (let i=-Math.ceil(width/tw);i<=Math.ceil(width/tw);i++) {
      const x = (i + (kind !== 'time' ? (j&1)*.5 : 0))*tw, z = j*th;
      if (Math.abs(x)>width/2+tw || Math.abs(z)>depth/2+th) continue;
      c.save();
      c.translate(x,z);
      if (hex) {
        path(Array.from({length:6},(_,k) => [1.18*Math.sin(tau*k/6),1.18*Math.cos(tau*k/6)]));
      } else {
        // Chip each corner independently, keeping the joints aligned.
        const x = tw * .495, z = th * .488;
        const chip = () => wood ? .022 : .035 + .18 * rand();
        path([[-x + chip(), -z], [x - chip(), -z], [x, -z + chip()],
          [x, z - chip()], [x - chip(), z], [-x + chip(), z],
          [-x, z - chip()], [-x, -z + chip()]]);
      }
      fill(stone);
      fill('rgba(36,24,19,' + rand()*.26 + ')');
      stroke('#180d292b',.055);
      c.clip();
      stroke('#24170f55',.124);
      c.translate(.05,.065);
      stroke('#fff4d48c',.07);
      if (!wood && rand() < .32) {
        const side = rand() < .5 ? -1 : 1;
        c.beginPath();
        let x = side * tw / 2, z = (rand() - .5) * th;
        c.moveTo(x,z);
        for (let split = 0; split < 5; split++) {
          x -= side * (.055 + rand() * .21);
          z += (rand() - .5) * .41;
          c.lineTo(x,z);
        }
        stroke('#2a201c71',.041);
      }
      for (let k=0;k<(wood ? 24 : 7);k++) {
        c.fillStyle = k%2 ? '#ffefc319' : '#14082715';
        c.fillRect((rand()-.5)*tw,(rand()-.5)*th,rand()*(wood?2:.24),wood ? .022 : .03+rand()*.045);
      }
      if (wood) {
        c.fillStyle = '#39273488';
        for (const side of [-1,1]) c.fillRect(side*2.14,-.075,.1,.1);
      }
      c.restore();
    }
  }
  // A paired border follows every recess, including the bridge approaches.
  c.lineJoin = 'round';
  path(poly);
  stroke('#1a0a2630',3.1);
  stroke('#18092338',2.42);
  stroke(gold,1.83);
  stroke(ink,1.68);
  stroke(gold,1.04);
  stroke(ink,.89);
  c.save();
  c.setLineDash([.21,.78]);
  stroke(gold,.42);
  c.restore();

  for (const [x,z] of bp.pads) {
    c.save();
    c.globalAlpha = .46;
    c.beginPath();
    c.moveTo(0,0);
    c.lineTo(x*w,z*d);
    stroke(ink,.24);
    stroke(gold,.087);
    c.restore();
  }
  c.save();
  const r = Math.min(1,w/36,d/25);
  c.scale(r,r);
  circle(4.26);
  fill(ink+'42');
  stroke(ink,.22);
  stroke(gold,.073);
  circle(3.77);
  stroke(ink,.31);
  stroke(gold,.065);
  repeat(n*4,i => {
    c.fillStyle = i%4 ? ink : gold;
    c.fillRect(-.05,3.91,.1,i%4 ? .135 : .32);
  });
  repeat(n,i => {
    const len = (kind==='tide' || kind==='sun') && i%2 ? 2.82 : 3.59;
    const span = 3.55/n;
    if (kind === 'thorn' || kind === 'bloom') {
      c.beginPath();
      c.moveTo(0,.43);
      c.bezierCurveTo(-1.18,1.85,-1.23,2.85,0,len);
      c.bezierCurveTo(1.23,2.85,1.18,1.85,0,.43);
      fill(ink);
      stroke(gold,.085);
      path([[0,1.12],[-.31,2.49],[0,3.2],[.31,2.49]]);
      fill(gold);
    } else {
      path([[0,.34],[-span,1.75],[0,len],[span,1.75]]);
      fill(ink);
      stroke(gold,.076);
      path([[0,.6],[-span*.85,1.75],[0,len-.1]]);
      fill(gold);
    }
  });
  circle(1.24);
  fill(ink);
  stroke(gold,.12);
  c.restore();

  // Soil along the foot of the walls, including concave corners.
  path(poly);
  stroke('#1a120c1a', 4.2);
  stroke('#21130527', 2.7);
  stroke('#120e0952', 1.35);
  weatherGround(c, 440, .62);

  for (const [x,z,scale=1] of bp.pillarLayout.slice(0,Math.max(0,count+bp.pillarDelta))) {
    c.save();
    c.translate(x*w,z*d);
    c.scale(scale,scale);
    const shadow = c.createRadialGradient(0,0,.58,0,0,1.9);
    shadow.addColorStop(0,'#100828c4');
    shadow.addColorStop(1,'#11072200');
    c.fillStyle = shadow;
    c.fillRect(-2,-2,4,4);
    circle(1.12);
    stroke(gold+'a9',.066);
    c.restore();
  }
  for (const [nx,nz] of bp.pads) {
    c.save();
    c.translate(nx*w,nz*d);
    const hazard = isHazard(kind);
    const tint = '#' + runeColors[kind].toString(16).padStart(6,'0');
    const size = runeRadius(kind, w, d);
    c.scale(size,size);
    circle(1.03);
    fill('#20162d');
    stroke(tint,.065);
    circle(.79);
    stroke(tint,.04);
    repeat(hazard ? 3 : 4,() => {
      path([[-.21,.63],[0,.18],[.21,.63],[0,.5]]);
      fill(tint);
    });
    c.restore();
  }
  const map = new THREE.CanvasTexture(canvas);
  map.colorSpace = THREE.SRGBColorSpace;
  map.repeat.set(1/width,1/depth);
  map.offset.set(.5,.5);
  return new THREE.MeshStandardMaterial({map,roughness:.92});
}
