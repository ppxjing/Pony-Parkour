using UnityEngine;

namespace ToyDash
{
    // Face orientation is shared by the mesh baker and the roll animator.
    public static class CrownDie
    {
        public static readonly int[] Values = {13, 75, 29, 68, 30, 60, 31, 55, 32, 44, 33, 22};
        public static readonly Quaternion[] Faces = BuildFaces();

        // CrownDieBaker emits the same number of vertices per face in Faces order.
        // Keep the existing UV2 layer tags and update just the numerals on a shared runtime copy.
        internal static Mesh CreateNumberedMesh(Mesh source)
        {
            var data = source.uv2;
            int stride = data.Length / Values.Length;
            if (stride == 0 || stride * Values.Length != data.Length)
                throw new System.InvalidOperationException("Unexpected crown die face layout");
            for (int i = 0; i < data.Length; i++)
                data[i].x = Values[i / stride];
            var mesh = Object.Instantiate(source);
            mesh.uv2 = data;
            return mesh;
        }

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
