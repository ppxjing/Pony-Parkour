using UnityEngine;

namespace ToyDash
{
    // Face orientation is shared by the mesh baker and the roll animator.
    public static class CrownDie
    {
        public static readonly int[] Values = {17, 100, 39, 90, 40, 80, 41, 72, 42, 58, 43, 30};
        public static readonly Quaternion[] Faces = BuildFaces();

        static Quaternion[] BuildFaces()
        {
            const float phi = 1.618034f;
            var normals = new Vector3[12];
            int i = 0;
            for (int a = -1; a <= 1; a += 2)
            for (int b = -1; b <= 1; b += 2)
            {
                normals[i++] = new Vector3(0,a,b*phi).normalized;
                normals[i++] = new Vector3(a,b*phi,0).normalized;
                normals[i++] = new Vector3(b*phi,0,a).normalized;
            }
            var result = new Quaternion[12];
            for (i = 0; i < normals.Length; i++)
            {
                var n = normals[i];
                // An adjacent face projects towards the middle of an edge.
                var neighbor = System.Array.Find(normals, v => Mathf.Abs(Vector3.Dot(v,n)-.4472136f)<.001f);
                result[i] = Quaternion.LookRotation(-n,-neighbor);
            }
            return result;
        }
    }
}
