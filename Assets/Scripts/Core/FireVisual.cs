using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Core
{
    internal sealed class FireVisual : MonoBehaviour
    {
        public enum Kind { Fireball, Pool, Nova }
        private static readonly Mesh[] Batches = new Mesh[3];
        private Material _mat;

        public static FireVisual Attach(Transform parent, Kind kind, float radius = 1)
        {
            var go = new GameObject(kind.ToString());
            go.transform.SetParent(parent, false);
            var fire = go.AddComponent<FireVisual>();
            fire._mat = new Material(Resources.Load<Shader>("Elemental"));
            fire._mat.SetFloat("_Seed",Random.Range(0f,20f));
            fire._mat.SetFloat("_Radius",radius);
            fire._mat.SetFloat("_Mode",(int)kind);
            if (Batches[(int)kind]==null)
                Batches[(int)kind] = Batch(kind==Kind.Pool ? 17 : kind==Kind.Nova ? 38 : 1);
            go.AddComponent<MeshFilter>().sharedMesh = Batches[(int)kind];
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fire._mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.localBounds = new Bounds(Vector3.zero,Vector3.one*(radius+3)*2);
            return fire;
        }

        private static Mesh Batch(int count)
        {
            var uv = new List<Vector3>(4*count);
            var triangles = new List<int>(6*count);
            for (int i=0;i<count;i++)
            {
                int j=i*4;
                uv.Add(new Vector3(-1,0,i));
                uv.Add(new Vector3(1,0,i));
                uv.Add(new Vector3(1,1,i));
                uv.Add(new Vector3(-1,1,i));
                triangles.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
            }
            var mesh = new Mesh { vertices = new Vector3[4*count] };
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Progress(float value) => _mat.SetFloat("_Progress",Mathf.Clamp01(value));
        private void OnDestroy() => Destroy(_mat);
    }
}
