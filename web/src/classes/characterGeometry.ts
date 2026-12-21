import * as THREE from 'three';
import { projectWear } from '../core/weathering';

type Point = [number, number, number];
type Ring = [y: number, radiusX: number, radiusZ: number, x?: number, z?: number];
type Shape = [number, number][];

// One vertex-painted surface per independently animated part. The outline
// uses expanded hulls of the large shapes only, leaving fine details legible.
export class CharacterGeometry {
  private vertices: number[] = [];
  private colors: number[] = [];
  private hull: number[] = [];

  private add(shape: THREE.BufferGeometry, paint: number, outline: number, intensity = 1): void {
    const color = new THREE.Color(paint).multiplyScalar(intensity);
    const pos = shape.getAttribute('position');
    const center = new THREE.Vector3();
    const size = new THREE.Vector3();
    if (outline) {
      shape.computeBoundingBox();
      shape.boundingBox!.getCenter(center);
      shape.boundingBox!.getSize(size);
    }
    for (let i = 0; i < (shape.index?.count ?? pos.count); i++) {
      const v = shape.index?.getX(i) ?? i;
      const x = pos.getX(v), y = pos.getY(v), z = pos.getZ(v);
      this.vertices.push(x, y, z);
      this.colors.push(color.r, color.g, color.b);
      if (outline) {
        this.hull.push(
          x + (x - center.x) * outline / Math.max(0.05, size.x),
          y + (y - center.y) * outline / Math.max(0.05, size.y),
          z + (z - center.z) * outline / Math.max(0.05, size.z)
        );
      }
    }
  }

  // Rings run from the hem to the crown. Offsets let fabric lean and fold.
  profile(color: number, rings: Ring[], sides = 10, outline = 0.045, light = 1): void {
    const points: number[] = [], indices: number[] = [];
    for (const [y, w, d, x = 0, z = 0] of rings) {
      for (let j = 0; j < sides; j++) {
        const a = (j + 0.5) * 2 * Math.PI / sides;
        points.push(x + Math.sin(a) * w, y, z + Math.cos(a) * d);
      }
    }
    const last = (rings.length - 1) * sides;
    for (let j = 0; j < sides; j++) {
      const next = (j + 1) % sides;
      for (let k = 0; k < last; k += sides) {
        const a = k + j, b = k + next;
        indices.push(a, b, b + sides, a, b + sides, a + sides);
      }
      if (j > 0 && j < sides - 1) indices.push(0, next, j, last, last + j, last + next);
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(points, 3));
    geo.setIndex(indices);
    this.add(geo, color, outline, light);
  }

  panel(color: number, path: Shape, z: number, depth = 0.035, outline = 0, light = 1): void {
    const shape = new THREE.Shape(path.map(([x, y]) => new THREE.Vector2(x, y)));
    const geo = new THREE.ExtrudeGeometry(shape, { depth, bevelEnabled: false });
    this.add(geo.translate(0, 0, z - depth / 2), color, outline, light);
  }

  line(color: number, a: Point, b: Point, radius: number, end = radius, outline = 0): void {
    const start = new THREE.Vector3(...a), finish = new THREE.Vector3(...b);
    const dir = finish.clone().sub(start);
    const geo = new THREE.CylinderGeometry(end, radius, dir.length(), 6);
    geo.applyQuaternion(new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), dir.normalize()));
    const mid = start.lerp(finish, 0.5);
    this.add(geo.translate(mid.x, mid.y, mid.z), color, outline);
  }

  jewel(color: number, x: number, y: number, z: number, w: number, h: number, d: number, light = 1): void {
    this.add(new THREE.OctahedronGeometry().scale(w, h, d).translate(x, y, z), color, 0, light);
  }

  oval(color: number, x: number, y: number, z: number, w: number, h: number, d: number, outline = 0): void {
    this.add(new THREE.SphereGeometry(1, 9, 5).scale(w, h, d).translate(x, y, z), color, outline);
  }

  finish() {
    const surface = new THREE.BufferGeometry();
    surface.setAttribute('position', new THREE.Float32BufferAttribute(this.vertices, 3));
    surface.setAttribute('color', new THREE.Float32BufferAttribute(this.colors, 3));
    surface.computeVertexNormals();
    projectWear(surface, 0.83);
    const outline = this.hull.length ? new THREE.BufferGeometry() : null;
    outline?.setAttribute('position', new THREE.Float32BufferAttribute(this.hull, 3));
    return { surface, outline };
  }
}
