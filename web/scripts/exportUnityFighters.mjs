// Run from web/ with node scripts/exportUnityFighters.mjs after changing the models.
// Bake static details into the articulated parts moved by Unity's FighterController.
import { writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { createServer } from 'vite';

const server = await createServer({
  root: fileURLToPath(new URL('../', import.meta.url)),
  server: { host: '127.0.0.1', port: 0, hmr: false },
});
let browser;
try {
  await server.listen();
  browser = await chromium.launch({channel:process.env.CHROME_CHANNEL || undefined});
  const page = await browser.newPage();
  await page.goto(server.resolvedUrls.local[0] + 'game_config.json');
  for (const name of ['Templar', 'Ranger', 'Necromancer', 'Pyromancer', 'Bandit', 'Warlord', 'Witch', 'Priest']) {
    const data = await page.evaluate(async name => {
      const { Group, Vector3, Color } = await import('/node_modules/three/build/three.module.js');
      const { ClassVisualBuilder } = await import('/src/classes/classVisualBuilder.ts');
      const { ClassCatalog } = await import('/src/classes/classCatalog.ts');
      const { ClassId } = await import('/src/config/types.ts');
      const rig = ClassVisualBuilder.buildCharacterMesh(new Group(), ClassCatalog.get(ClassId[name]), false);
      rig.root.updateMatrixWorld(true);
      const joints = [rig.root, rig.leftFoot, rig.rightFoot, rig.leftArm, rig.rightArm];
      if (rig.nockedArrow) joints.push(rig.nockedArrow);
      const parts = joints.map(joint => ({
        position: joint.getWorldPosition(new Vector3()).toArray(),
        triangles: [],
      }));
      const point = new Vector3(), color = new Color();
      for (const mesh of rig.bodyMeshes) {
        let joint = mesh;
        while (!joints.includes(joint)) joint = joint.parent;
        const part = parts[joints.indexOf(joint)];
        const pivot = joint.getWorldPosition(new Vector3());
        const { position, color: paint } = mesh.geometry.attributes;
        if (mesh.geometry.index || position.count % 3) throw Error('Expected unindexed triangles');
        for (let i = 0; i < position.count; i += 3) {
          const triangle = [color.fromBufferAttribute(paint, i).getHex()];
          for (let j = 0; j < 3; j++) {
            point.fromBufferAttribute(position, i + j).applyMatrix4(mesh.matrixWorld).sub(pivot);
            triangle.push(...point.toArray());
          }
          part.triangles.push(triangle);
        }
      }
      return { muzzle: rig.weaponMuzzle.getWorldPosition(point).toArray(), parts };
    }, name);

    // Little-endian muzzle, then five pivots and triangle lists plus Ranger’s arrow. Coordinates
    // are signed tenths of a millimetre. Each triangle has one sRGB colour.
    const count = data.parts.reduce((n, p) => n + p.triangles.length, 0);
    const bytes = Buffer.alloc(6 + data.parts.length * 8 + count * 21);
    let offset = 0;
    function coordinates(values) {
      for (const value of values) {
        if (!Number.isFinite(value)) throw Error('Invalid coordinate');
        offset = bytes.writeInt16LE(Math.round(value * 10000), offset);
      }
    }
    coordinates(data.muzzle);
    for (const part of data.parts) {
      coordinates(part.position);
      offset = bytes.writeUInt16LE(part.triangles.length, offset);
      for (const [rgb, ...points] of part.triangles) {
        offset = bytes.writeUIntBE(rgb, offset, 3);
        coordinates(points);
      }
    }
    if (offset !== bytes.length) throw Error('Incomplete model');
    await writeFile(new URL(`../../Assets/Resources/Fighters/${name}.bytes`, import.meta.url), bytes);
    console.log(name, count, 'triangles');
  }
} finally {
  await browser?.close();
  await server.close();
}
