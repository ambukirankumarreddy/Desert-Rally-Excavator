using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]

public sealed partial class DesertYard
{
    [StructLayout(LayoutKind.Sequential)]
    struct HitachiVertex
    {
        public float px, py, pz;
        public float nx, ny, nz;
        public float u, v;
    }

    [Serializable] struct RigHandle
    {
        public GameObject root;
        public Transform tower, boom, stick, bucket, tip;
        public float boomRestDeg, stickRestDeg, bucketRestDeg;
    }

    // Verified joint pivots in Hitachi.bytes rest-pose Unity coordinates (before X centering / pad grounding):
    // Part 0: Undercarriage + blade (slew bearing center ~ (0.036, 0.86, -0.014), tracks minY = -0.0119)
    // Part 1: Upper house / cab / engine
    // Part 2: Boom + boom lights (boom foot pin inside house ears at (0.03, 1.58, 0.26))
    // Part 3: Stick / dipper (boom-to-stick hinge pin at (0.03, 3.24, 4.78))
    // Part 4: Bucket + pins (stick-to-bucket main hinge pin Obj 15 at (0.03, 1.185, 5.00))
    static readonly Vector3 HitachiCenterPivot = new(0.03f, 0.86f, 0.00f);
    static readonly Vector3 HitachiBoomPivot   = new(0.03f, 1.58f, 0.26f);
    static readonly Vector3 HitachiStickPivot  = new(0.03f, 3.24f, 4.78f);
    static readonly Vector3 HitachiBucketPivot = new(0.03f, 1.185f, 5.00f);

    readonly List<UnityEngine.Object> hitachiAssets = new();
    [SerializeField] RigHandle placeholderRig;
    [SerializeField] RigHandle hitachiRig;
    bool hitachiAvailable;
    bool usingHitachi;
    [SerializeField] Vector3 hitachiTeethRestPos;
    [SerializeField] int hitachiTeethVertexCount;
    [SerializeField] float hitachiTeethSpanX;

    public bool IsUsingHitachi => usingHitachi;
    public bool IsHitachiAvailable => hitachiAvailable;
    public Vector3 HitachiTeethRestPos => hitachiTeethRestPos;
    public int HitachiTeethVertexCount => hitachiTeethVertexCount;
    public float HitachiTeethSpanX => hitachiTeethSpanX;

    static string FindHitachiRigDirectory()
    {
        string streaming = Path.Combine(Application.streamingAssetsPath, "HitachiRig");
        if (File.Exists(Path.Combine(streaming, "Hitachi.bytes")))
            return streaming;

        var projectDir = Directory.GetParent(Application.dataPath);
        if (projectDir != null)
        {
            string prep = Path.Combine(projectDir.FullName, "Prep", "Rig");
            if (File.Exists(Path.Combine(prep, "Hitachi.bytes")))
                return prep;
        }
        return null;
    }

    bool TryBuildHitachiRig(out RigHandle rig)
    {
        rig = default;
        string dir = FindHitachiRigDirectory();
        if (string.IsNullOrEmpty(dir))
            return false;

        string bytesPath = Path.Combine(dir, "Hitachi.bytes");
        byte[] raw = File.ReadAllBytes(bytesPath);
        int len = raw.Length;

        // Pass 1: count vertices/indices per (part, mat), measure undercarriage minY and actual Obj 4 bucket teeth.
        var counts = new Dictionary<long, (int nv, int ni)>();
        float trackMinY = float.PositiveInfinity;
        float bucketMinZ = float.PositiveInfinity;
        var bucketVerts = new List<Vector3>(8000);
        var scratchFloats = new float[8 * 1024];

        int pos = 0;
        while (pos + 20 <= len)
        {
            int part = BitConverter.ToInt32(raw, pos);
            int mat = BitConverter.ToInt32(raw, pos + 4);
            int nv = BitConverter.ToInt32(raw, pos + 8);
            int ni = BitConverter.ToInt32(raw, pos + 12);
            int objIndex = BitConverter.ToInt32(raw, pos + 16);
            pos += 20;

            int vBytes = nv * 32;
            int iBytes = ni * 4;
            if (nv < 0 || ni < 0 || pos + vBytes + iBytes > len)
                throw new InvalidDataException($"Corrupt Hitachi.bytes chunk at offset {pos - 20}.");

            long key = ((long)part << 32) | (uint)(mat + 1);
            if (counts.TryGetValue(key, out var cur))
                counts[key] = (cur.nv + nv, cur.ni + ni);
            else
                counts[key] = (nv, ni);

            if (part == 0 || objIndex == 4)
            {
                if (scratchFloats.Length < nv * 8)
                    scratchFloats = new float[nv * 8];
                Buffer.BlockCopy(raw, pos, scratchFloats, 0, vBytes);

                if (part == 0)
                {
                    for (int k = 0; k < nv; k++)
                    {
                        float vy = scratchFloats[k * 8 + 1];
                        if (vy < trackMinY) trackMinY = vy;
                    }
                }
                if (objIndex == 4)
                {
                    for (int k = 0; k < nv; k++)
                    {
                        float vx = scratchFloats[k * 8];
                        float vy = scratchFloats[k * 8 + 1];
                        float vz = scratchFloats[k * 8 + 2];
                        if (vz < bucketMinZ) bucketMinZ = vz;
                        bucketVerts.Add(new Vector3(vx, vy, vz));
                    }
                }
            }

            pos += vBytes + iBytes;
        }

        // Measure actual bucket teeth leading edge from Obj 4 mesh vertices (within 2 cm of leading tooth tip).
        Vector3 teethSum = Vector3.zero;
        int teethCount = 0;
        float teethMinX = float.PositiveInfinity, teethMaxX = float.NegativeInfinity;
        if (bucketVerts.Count > 0 && !float.IsInfinity(bucketMinZ))
        {
            float zCut = bucketMinZ + 0.02f;
            for (int k = 0; k < bucketVerts.Count; k++)
            {
                var v = bucketVerts[k];
                if (v.z <= zCut)
                {
                    teethSum += v;
                    teethCount++;
                    if (v.x < teethMinX) teethMinX = v.x;
                    if (v.x > teethMaxX) teethMaxX = v.x;
                }
            }
        }

        if (teethCount == 0)
            throw new InvalidDataException("Could not locate bucket teeth vertices in Obj 4 of Hitachi.bytes.");

        Vector3 teethRest = teethSum / teethCount;
        hitachiTeethRestPos = teethRest;
        hitachiTeethVertexCount = teethCount;
        hitachiTeethSpanX = teethMaxX - teethMinX;

        // Ground undercarriage cleanly on the concrete pad top (y = 0.03f) and center X around 0.
        float padTopY = 0.03f;
        float groundOffsetY = float.IsInfinity(trackMinY) ? 0.042f : (padTopY - trackMinY);
        Vector3 rootOffset = new(-HitachiCenterPivot.x, groundOffsetY, 0f);

        // Allocate merged vertex/index buffers per (part, mat).
        var vBuffers = new Dictionary<long, HitachiVertex[]>(counts.Count);
        var iBuffers = new Dictionary<long, uint[]>(counts.Count);
        var vCursors = new Dictionary<long, int>(counts.Count);
        var iCursors = new Dictionary<long, int>(counts.Count);
        foreach (var kv in counts)
        {
            vBuffers[kv.Key] = new HitachiVertex[kv.Value.nv];
            iBuffers[kv.Key] = new uint[kv.Value.ni];
            vCursors[kv.Key] = 0;
            iCursors[kv.Key] = 0;
        }

        // Pivot in Hitachi.bytes space for each part (0..4) so vertices are stored in each joint's local space.
        Vector3[] partPivots =
        {
            Vector3.zero,       // Part 0: Undercarriage (relative to hitachiRoot)
            HitachiCenterPivot, // Part 1: Swing / Upper house
            HitachiBoomPivot,   // Part 2: Boom
            HitachiStickPivot,  // Part 3: Stick
            HitachiBucketPivot  // Part 4: Bucket
        };

        var scratchTris = new int[3 * 1024];
        pos = 0;
        while (pos + 20 <= len)
        {
            int part = BitConverter.ToInt32(raw, pos);
            int mat = BitConverter.ToInt32(raw, pos + 4);
            int nv = BitConverter.ToInt32(raw, pos + 8);
            int ni = BitConverter.ToInt32(raw, pos + 12);
            pos += 20;

            int vBytes = nv * 32;
            int iBytes = ni * 4;
            if (scratchFloats.Length < nv * 8) scratchFloats = new float[nv * 8];
            if (scratchTris.Length < ni) scratchTris = new int[ni];

            Buffer.BlockCopy(raw, pos, scratchFloats, 0, vBytes);
            Buffer.BlockCopy(raw, pos + vBytes, scratchTris, 0, iBytes);
            pos += vBytes + iBytes;

            long key = ((long)part << 32) | (uint)(mat + 1);
            var vb = vBuffers[key];
            var ib = iBuffers[key];
            int vBase = vCursors[key];
            int iBase = iCursors[key];
            Vector3 pivot = part >= 0 && part < partPivots.Length ? partPivots[part] : Vector3.zero;

            for (int k = 0; k < nv; k++)
            {
                int f = k * 8;
                vb[vBase + k] = new HitachiVertex
                {
                    px = scratchFloats[f]     - pivot.x,
                    py = scratchFloats[f + 1] - pivot.y,
                    pz = scratchFloats[f + 2] - pivot.z,
                    nx = scratchFloats[f + 3],
                    ny = scratchFloats[f + 4],
                    nz = scratchFloats[f + 5],
                    u  = scratchFloats[f + 6],
                    v  = scratchFloats[f + 7]
                };
            }
            for (int k = 0; k < ni; k++)
                ib[iBase + k] = (uint)(vBase + scratchTris[k]);

            vCursors[key] = vBase + nv;
            iCursors[key] = iBase + ni;
        }

        // Build URP materials for Hitachi material slots 0..14.
        var matCache = new Dictionary<int, Material>();
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        Material GetHitachiMaterial(int matIdx)
        {
            if (matCache.TryGetValue(matIdx, out var existing))
                return existing;

            var m = new Material(litShader) { name = $"Hitachi_M{matIdx}" };
            hitachiAssets.Add(m);

            if (matIdx == 8)
            {
                // Translucent cab glass so the interior and seat remain visible.
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetColor("_BaseColor", new Color(0.20f, 0.30f, 0.37f, 0.36f));
                m.SetFloat("_Smoothness", 0.85f);
                m.SetFloat("_Metallic", 0.05f);
            }
            else
            {
                string texPath = Path.Combine(dir, $"M{matIdx}.png");
                if (matIdx >= 0 && File.Exists(texPath))
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
                    {
                        name = $"Hitachi_Tex_M{matIdx}",
                        wrapMode = TextureWrapMode.Repeat
                    };
                    tex.LoadImage(File.ReadAllBytes(texPath), markNonReadable: Application.isPlaying);
                    hitachiAssets.Add(tex);
                    m.SetTexture("_BaseMap", tex);
                    m.SetColor("_BaseColor", Color.white);
                    bool paintedBody = matIdx == 4 || matIdx == 5 || matIdx == 6 || matIdx == 9;
                    m.SetFloat("_Smoothness", paintedBody ? 0.38f : 0.22f);
                    m.SetFloat("_Metallic", matIdx == 14 ? 0.25f : 0.08f);
                }
                else
                {
                    m.SetColor("_BaseColor", Ink("2E2A32"));
                    m.SetFloat("_Smoothness", 0.2f);
                }
            }

            matCache[matIdx] = m;
            return m;
        }

        // Build articulated transform hierarchy matching DesertYard's control chain:
        // HitachiRig (rootOffset) -> Undercarriage (Part 0)
        //                         -> Swing (Part 1, yaw = swing)
        //                            -> Boom (Part 2, pitch = -(elevation - boomRestDeg))
        //                               -> Stick (Part 3, pitch = -(extension - stickRestDeg))
        //                                  -> Bucket (Part 4, pitch = -(curl - bucketRestDeg))
        //                                     -> Tip (exact centroid of Obj 4 bucket teeth tips)
        var root = Part("HitachiRig", transform, rootOffset);
        var undercarriage = Part("Undercarriage", root, Vector3.zero);
        var hTower  = Part("Swing",  root,   HitachiCenterPivot);
        var hBoom   = Part("Boom",   hTower, HitachiBoomPivot   - HitachiCenterPivot);
        var hStick  = Part("Stick",  hBoom,  HitachiStickPivot  - HitachiBoomPivot);
        var hBucket = Part("Bucket", hStick, HitachiBucketPivot - HitachiStickPivot);
        var hTip    = Part("Tip",    hBucket, teethRest         - HitachiBucketPivot);

        // Small coral marker right at the measured bucket teeth centerline for visual confirmation.
        Block(hTip, Red, Vector3.zero, new(0.12f, 0.06f, 0.12f), true);

        Transform[] partParents = { undercarriage, hTower, hBoom, hStick, hBucket };
        var vertexLayout = new[]
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        foreach (var kv in vBuffers)
        {
            int part = (int)(kv.Key >> 32);
            int matIdx = (int)(uint)(kv.Key & 0xFFFFFFFFL) - 1;
            var vb = kv.Value;
            var ib = iBuffers[kv.Key];
            if (vb.Length == 0 || ib.Length == 0) continue;

            var mesh = new Mesh { name = $"Hitachi_P{part}_M{matIdx}" };
            mesh.SetVertexBufferParams(vb.Length, vertexLayout);
            mesh.SetVertexBufferData(vb, 0, 0, vb.Length);
            mesh.SetIndexBufferParams(ib.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(ib, 0, 0, ib.Length);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, ib.Length, MeshTopology.Triangles));
            mesh.RecalculateBounds();
            if(part==2 && matIdx==5)PrepareLinkage(mesh,vb);
            else if(Application.isPlaying)mesh.UploadMeshData(markNoLongerReadable: true);
            hitachiAssets.Add(mesh);

            Transform parent = part >= 0 && part < partParents.Length ? partParents[part] : undercarriage;
            var go = new GameObject($"Mesh_P{part}_M{matIdx}");
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetHitachiMaterial(matIdx);
            // The operator looks through clear panes. Avoid opaque fallback when URP strips transparent variants.
            if (matIdx == 8) mr.enabled = false;
        }

        // Compute rest angles directly from the actual joint pivots and actual measured bucket teeth
        // so that existing control ranges (elevation [0..48], extension [-115..-55], curl [-80..15])
        // align cleanly with the Hitachi's physical geometry without changing controls or target ring.
        Vector3 vStick  = HitachiStickPivot  - HitachiBoomPivot;
        Vector3 vBucket = HitachiBucketPivot - HitachiStickPivot;
        Vector3 vTeeth  = teethRest          - HitachiBucketPivot;

        float boomRest   = Mathf.Atan2(vStick.y,  vStick.z)  * Mathf.Rad2Deg;
        float stickWorld = Mathf.Atan2(vBucket.y, vBucket.z) * Mathf.Rad2Deg;
        float stickRest  = stickWorld - boomRest;
        float bucketWorld = Mathf.Atan2(vTeeth.y, vTeeth.z)  * Mathf.Rad2Deg;
        float bucketRest = bucketWorld - stickWorld;

        rig = new RigHandle
        {
            root = root.gameObject,
            tower = hTower,
            boom = hBoom,
            stick = hStick,
            bucket = hBucket,
            tip = hTip,
            boomRestDeg = boomRest,
            stickRestDeg = stickRest,
            bucketRestDeg = bucketRest
        };

        Debug.Log($"[DesertYard] Hitachi rig loaded from {dir}: teethRest={teethRest:F3} ({teethCount} tooth-tip verts, spanX={hitachiTeethSpanX:F2}m), restDeg=({boomRest:F1}, {stickRest:F1}, {bucketRest:F1}).");
        return true;
    }

    void DisposeHitachiAssets()
    {
        for (int i = 0; i < hitachiAssets.Count; i++)
        {
            if (hitachiAssets[i]) Destroy(hitachiAssets[i]);
        }
        hitachiAssets.Clear();
    }
}
