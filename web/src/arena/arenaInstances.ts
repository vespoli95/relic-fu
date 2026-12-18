import * as THREE from 'three';

// The source group stays off-scene, so its world matrices are local to the
// destination. Keep the original pivots for animated decorations.
export function instanceDecor(
  source: THREE.Group,
  destination: THREE.Group,
  animated = false
): () => void {
  const groups = new Map<string, THREE.Mesh[]>();
  source.traverse(obj => {
    if (!(obj instanceof THREE.Mesh)) return;
    const key = [obj.geometry.id, obj.material.id, obj.castShadow, obj.receiveShadow].join('/');
    const meshes = groups.get(key);
    if (meshes) meshes.push(obj);
    else groups.set(key, [obj]);
  });

  const batches: { batch: THREE.InstancedMesh; meshes: THREE.Mesh[] }[] = [];
  for (const meshes of groups.values()) {
    const first = meshes[0];
    if (!animated && meshes.length === 1 && first.parent === source) {
      destination.add(first);
      continue;
    }
    const batch = new THREE.InstancedMesh(first.geometry, first.material, meshes.length);
    batch.name = first.name;
    batch.castShadow = first.castShadow;
    batch.receiveShadow = first.receiveShadow;
    if (animated) {
      batch.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
      // These batches span the arena and move beyond their initial bounds.
      batch.frustumCulled = false;
    }
    destination.add(batch);
    batches.push({ batch, meshes });
  }

  const sync = () => {
    source.updateMatrixWorld();
    for (const { batch, meshes } of batches) {
      for (let i = 0; i < meshes.length; i++) batch.setMatrixAt(i, meshes[i].matrixWorld);
      batch.instanceMatrix.needsUpdate = true;
    }
  };
  sync();
  return sync;
}
