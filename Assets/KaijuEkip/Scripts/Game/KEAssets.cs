// Asset yükleme + yerleştirme. Katalogdaki modellerin pivotları dağınık olabilir (URBAN paketi gibi):
// burada her modelin mesh sınırları ölçülür, model merkeze alınır, gerekirse döndürülür/ölçeklenir.
//  · Duvar: en uzun yatay kenar X'e, 3x3 m'ye oturtulur; tek yüzlü olduğu için malzemesi çift yüzlü yapılır.
//  · Araba: uzun kenar Z'ye.  · Diğer objeler: birim hatası varsa beklenen yüksekliğe ölçeklenir.
// Katalog yoksa her şey basit küp/silindir prototip olarak çizilir.
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    public static class KEAssets
    {
        static KECatalog cat; static bool catTried;
        public static KECatalog Catalog
        {
            get
            {
                if (!catTried) { catTried = true; cat = Resources.Load<KECatalog>("KECatalog"); }
                return cat;
            }
        }

        // Editörde şehir sahneye kurulurken: prefab bağlantılı kopya + oluşturulan malzemelerin asset olarak kaydı.
        public static System.Func<GameObject, Transform, GameObject> InstantiateHook;
        public static System.Func<Material, string, Material> PersistHook;
        public static Material Persist(Material m, string key) => PersistHook != null ? PersistHook(m, key) : m;
        public static void Kill(Object o) { if (!o) return; if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        /// <summary>Katalog yenilenince (editör) önbellekleri boşalt.</summary>
        public static void ResetCache() { cat = null; catTried = false; kit = null; norms.Clear(); twoSided.Clear(); facingKnown.Clear(); ghost = null; }

        class Norm { public Vector3 center, scale = Vector3.one, size; public Quaternion rot = Quaternion.identity; }
        static readonly Dictionary<GameObject, Norm> norms = new Dictionary<GameObject, Norm>();
        enum Mode { Keep, Wall, LongZ, Height }

        // ---------------- ölçüm ----------------
        // Ölçüm uzayı = prefab kökünün EBEVEYN uzayı: kökün kendi dönüşü/ölçeği dahil (Blender FBX'lerinde kök -90° döner).
        static Bounds MeshBounds(GameObject root)
        {
            var inv = Matrix4x4.TRS(root.transform.localPosition, root.transform.localRotation, root.transform.localScale) * root.transform.worldToLocalMatrix;
            bool any = false; var b = new Bounds();
            void Add(Matrix4x4 m, Bounds lb)
            {
                var c = lb.center; var e = lb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh) Add(inv * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds);
            foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (sm.sharedMesh) Add(inv * sm.transform.localToWorldMatrix, sm.sharedMesh.bounds);
            return any ? b : new Bounds(Vector3.zero, Vector3.one);
        }
        /// <summary>Modelin ortalama yüz normali (prefab uzayında). Mesh okunamıyorsa sıfır.</summary>
        static Vector3 AvgNormal(GameObject root)
        {
            var inv = Matrix4x4.TRS(root.transform.localPosition, root.transform.localRotation, root.transform.localScale) * root.transform.worldToLocalMatrix; var sum = Vector3.zero;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (!m || !(m.isReadable || Application.isEditor)) continue;
                var mat = inv * mf.transform.localToWorldMatrix;
                var ns = m.normals; if (ns == null) continue;
                foreach (var nn in ns) sum += mat.MultiplyVector(nn);
            }
            return sum;
        }
        static readonly HashSet<GameObject> facingKnown = new HashSet<GameObject>();
        /// <summary>Duvar modelinin ön yüzü +Z'ye (dışa) çevrildiyse true; o zaman çift yüz gerekmez.</summary>
        static bool FacingKnown(GameObject pf) => facingKnown.Contains(pf);

        static Norm Measure(GameObject prefab, Mode mode, float targetH)
        {
            if (norms.TryGetValue(prefab, out var n)) return n;
            n = new Norm();
            var b = MeshBounds(prefab);
            n.center = b.center;
            var sz = b.size;
            bool rot90 = (mode == Mode.Wall && sz.z > sz.x) || (mode == Mode.LongZ && sz.x > sz.z);
            if (rot90) n.rot = Quaternion.Euler(0, 90, 0);
            if (mode == Mode.Wall)
            {
                var an = AvgNormal(prefab);
                if (an.sqrMagnitude > 1e-6f)
                {
                    if ((n.rot * an).z < 0) n.rot = Quaternion.Euler(0, 180, 0) * n.rot;
                    facingKnown.Add(prefab);
                }
            }
            float wide = rot90 ? sz.z : sz.x;        // dönüş sonrası X'e düşen kenar
            float deep = rot90 ? sz.x : sz.z;
            if (mode == Mode.Wall)
            {
                float sx = KE.WALL / Mathf.Max(0.01f, wide), sy = KE.WALL / Mathf.Max(0.01f, sz.y);
                n.scale = rot90 ? new Vector3(1, sy, sx) : new Vector3(sx, sy, 1);
                n.size = new Vector3(KE.WALL, KE.WALL, Mathf.Max(deep, 0.02f));
            }
            else
            {
                float k = 1;
                if (mode == Mode.Height) k = targetH / Mathf.Max(0.01f, sz.y);
                else if (mode == Mode.LongZ && Mathf.Max(sz.x, sz.z) > 5.2f) k = 4.6f / Mathf.Max(sz.x, sz.z);   // PSX arabaları gerçeğin ~1.4 katı
                else if (targetH > 0 && (sz.y < targetH * 0.3f || sz.y > targetH * 3f)) k = targetH / Mathf.Max(0.01f, sz.y);   // birim hatası
                n.scale = Vector3.one * k;
                n.size = new Vector3(wide, sz.y, deep) * k;
            }
            norms[prefab] = n; return n;
        }
        /// <summary>Modeli merkezi parent'ın orijininde olacak şekilde yerleştirir.</summary>
        static GameObject Place(GameObject prefab, Norm n, Transform parent, bool doubleSided)
        {
            var holder = new GameObject(prefab.name).transform; holder.SetParent(parent, false);
            // holder > "Ayar" (döndür/ölçekle/ortala) > model (kendi kök dönüşü ve ölçeği korunur)
            var fit = new GameObject("Ayar").transform; fit.SetParent(holder, false);
            fit.localRotation = n.rot; fit.localScale = n.scale;
            fit.localPosition = -(n.rot * Vector3.Scale(n.center, n.scale));
            var go = InstantiateHook != null ? InstantiateHook(prefab, fit) : Object.Instantiate(prefab, fit, false);
            go.transform.localPosition = prefab.transform.localPosition; go.transform.localRotation = prefab.transform.localRotation; go.transform.localScale = prefab.transform.localScale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;   // prefab kopyasında bileşen silinmez
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            if (doubleSided) foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterials = TwoSided(r.sharedMaterials);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                }
            return holder.gameObject;
        }

        // ---------------- malzeme ----------------
        static readonly Dictionary<Material, Material> twoSided = new Dictionary<Material, Material>();
        /// <summary>Malzemelerin iki yüzlü (arka yüz de çizilen) kopyaları. Zaten iki yüzlüyse aynısı döner.</summary>
        public static Material[] TwoSided(Material[] ms)
        {
            var o = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i]; if (!m) continue;
                if (m.HasProperty("_Cull") && m.GetFloat("_Cull") == 0) { o[i] = m; continue; }
                if (!twoSided.TryGetValue(m, out var t))
                {
                    t = new Material(m) { name = m.name + " (çift yüz)" };
                    if (t.HasProperty("_Cull")) t.SetFloat("_Cull", 0);          // URP Lit/Unlit: Render Face = Both
                    if (t.HasProperty("_CullMode")) t.SetFloat("_CullMode", 0);  // bazı shader graph / eski shader'lar
                    t.doubleSidedGI = true;
                    t = Persist(t, "TwoSided_" + m.name);
                    twoSided[m] = t;
                }
                o[i] = t;
            }
            return o;
        }
        static readonly Dictionary<Material, Material> oneSided = new Dictionary<Material, Material>();
        static Material OneSided(Material m)
        {
            if (!m || !m.HasProperty("_Cull") || m.GetFloat("_Cull") == 2) return m;
            if (!oneSided.TryGetValue(m, out var t))
            {
                t = new Material(m) { name = m.name.Replace(" (çift yüz)", "") + " (tek yüz)" };
                t.SetFloat("_Cull", 2);
                oneSided[m] = t;
            }
            return t;
        }
        static readonly Dictionary<Mesh, Mesh> flipped = new Dictionary<Mesh, Mesh>();
        static Mesh Flipped(Mesh m)
        {
            if (flipped.TryGetValue(m, out var f)) return f;
            f = null;
            if (m.isReadable || Application.isEditor)
            {
                f = Object.Instantiate(m); f.name = m.name + " (arka)";
                var ns = f.normals; for (int i = 0; i < ns.Length; i++) ns[i] = -ns[i]; f.normals = ns;
                var ts = f.tangents; for (int i = 0; i < ts.Length; i++) ts[i] = new Vector4(-ts[i].x, -ts[i].y, -ts[i].z, ts[i].w); f.tangents = ts;
                for (int sm = 0; sm < f.subMeshCount; sm++)
                {
                    var tr = f.GetTriangles(sm);
                    for (int i = 0; i + 2 < tr.Length; i += 3) { int a = tr[i]; tr[i] = tr[i + 1]; tr[i + 1] = a; }
                    f.SetTriangles(tr, sm);
                }
            }
            flipped[m] = f; return f;
        }
        /// <summary>
        /// Tek düzlem duvar modeline ters normalli arka yüz kopyası ekler (oyun sırasında).
        /// Cull Off yetmez: arka yüz ön yüzün normaliyle ışıklanır, yüzüstü düşen duvar kapkara kalır.
        /// Mesh okunamıyorsa (build, Read/Write kapalı) çift yüzlü malzemeye düşer.
        /// </summary>
        public static void AddBackFaces(Transform vis)
        {
            var mfs = vis.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in mfs)
            {
                if (mf.name == "Arka" || mf.transform.Find("Arka")) continue;
                var r = mf.GetComponent<MeshRenderer>(); if (!r || !mf.sharedMesh) continue;
                var fm = Flipped(mf.sharedMesh);
                var ms = r.sharedMaterials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                if (!fm) { r.sharedMaterials = TwoSided(ms); continue; }
                for (int i = 0; i < ms.Length; i++) ms[i] = OneSided(ms[i]);
                r.sharedMaterials = ms;
                var b = new GameObject("Arka"); b.transform.SetParent(mf.transform, false);
                b.AddComponent<MeshFilter>().sharedMesh = fm;
                var br = b.AddComponent<MeshRenderer>(); br.sharedMaterials = ms;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Material ghost;
        /// <summary>Şeffaf "hayalet" malzeme: kopmuş parçanın yerini gösterir.</summary>
        public static Material Ghost
        {
            get
            {
                if (ghost) return ghost;
                if (Catalog && Catalog.ghost) { ghost = new Material(Catalog.ghost); return ghost; }
                var sh = Shader.Find("Universal Render Pipeline/Unlit"); if (!sh) sh = Shader.Find("Sprites/Default");
                ghost = new Material(sh) { name = "Hayalet" };
                MakeTransparent(ghost, new Color(0.4f, 1f, 0.6f, 0.28f));
                return ghost;
            }
        }
        public static void MakeTransparent(Material m, Color c)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        // ---------------- ölçüler (sunucu da kullanır) ----------------
        static KEKit kit;
        public static KEKit Kit
        {
            get
            {
                if (kit != null) return kit;
                kit = KEKit.Default();
                var C = Catalog; if (!C) return kit;
                kit.wallSets = Mathf.Max(1, C.wallSets != null ? C.wallSets.Length : 0);
                for (int k = 1; k < KE.SKINDS; k++)
                {
                    var arr = C.Props((SKind)k);
                    if (arr == null) continue;
                    var list = new List<Vector3>();
                    foreach (var g in arr) if (g) list.Add(Measure(g, (SKind)k == SKind.Araba ? Mode.LongZ : Mode.Keep, KE.ExpectedH((SKind)k)).size);
                    if (list.Count > 0) kit.sizes[k] = list.ToArray();
                }
                return kit;
            }
        }
        static GameObject PropPrefab(SKind k, int v)
        {
            var C = Catalog; if (!C) return null;
            var arr = C.Props(k); if (arr == null) return null;
            var list = new List<GameObject>(); foreach (var g in arr) if (g) list.Add(g);   // Kit ile aynı sıra
            return list.Count > 0 ? list[Mathf.Abs(v) % list.Count] : null;
        }

        // ---------------- yerleştirme ----------------
        /// <summary>Parçanın görüntüsü; merkezi parent orijininde. Model yoksa null (çağıran prototip çizer).</summary>
        public static GameObject SpawnPiece(SData d, Transform parent)
        {
            var C = Catalog; if (!C) return null;
            if (d.k == SKind.Duvar)
            {
                if (C.wallSets == null || C.wallSets.Length == 0) return null;
                var set = C.wallSets[(d.v / 8) % C.wallSets.Length];
                var pf = set != null ? set.Get(d.v % 8) : null;
                if (!pf) return null;
                var nw = Measure(pf, Mode.Wall, 0);
                return Place(pf, nw, parent, !FacingKnown(pf));   // arka yüz oyunda AddBackFaces ile eklenir
            }
            var p = PropPrefab(d.k, d.v);
            if (!p) return null;
            return Place(p, Measure(p, d.k == SKind.Araba ? Mode.LongZ : Mode.Keep, KE.ExpectedH(d.k)), parent, false);
        }
        /// <summary>Uzak siluet bina (kırılmaz). Tabanı y=0'da.</summary>
        public static GameObject SpawnBig(int i, Transform parent, out Vector3 size)
        {
            size = Vector3.zero;
            var C = Catalog; if (!C || C.bigBuildings == null || C.bigBuildings.Length == 0) return null;
            var pf = C.bigBuildings[Mathf.Abs(i) % C.bigBuildings.Length]; if (!pf) return null;
            var n = Measure(pf, Mode.Keep, 0);
            var go = Place(pf, n, parent, false);
            go.transform.GetChild(0).localPosition += Vector3.up * n.size.y * 0.5f;
            size = n.size; return go;
        }
        /// <summary>İskeletli modeli (animator açık kalır) verilen boyda, tabanı y=0'da yerleştirir. Dönen: modelin kopyası.</summary>
        public static GameObject SpawnRigged(GameObject pf, Transform parent, float height, float yaw)
        {
            if (!pf) return null;
            var n = Measure(pf, Mode.Height, height);
            var holder = new GameObject(pf.name).transform; holder.SetParent(parent, false);
            holder.localRotation = Quaternion.Euler(0, yaw, 0);
            var fit = new GameObject("Ayar").transform; fit.SetParent(holder, false);
            fit.localScale = n.scale;
            var c = Vector3.Scale(n.center, n.scale);
            fit.localPosition = new Vector3(-c.x, -c.y + n.size.y * 0.5f, -c.z);
            var go = Object.Instantiate(pf, fit, false);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sm.updateWhenOffscreen = true;
            return go;
        }

        public static AnimationClip[] AvatarClips(int i)
        {
            var C = Catalog; if (!C || C.workers == null || C.workers.Length == 0) return null;
            var w = C.workers[Mathf.Abs(i) % C.workers.Length]; return w != null ? w.clips : null;
        }
        public static KECatalog.AnimModel KaijuModel(int type)
        {
            var C = Catalog; if (!C || C.kaijus == null || C.kaijus.Length == 0) return null;
            var k = C.kaijus[Mathf.Abs(type) % C.kaijus.Length]; return k != null && k.model ? k : null;
        }

        /// <summary>Oyuncu karakteri (1.8 m), tabanı y=0'da, yüzü +Z.</summary>
        public static GameObject SpawnAvatar(int i, Transform parent)
        {
            var C = Catalog; if (!C) return null;
            if (C.workers != null && C.workers.Length > 0)
            {
                var w = C.workers[Mathf.Abs(i) % C.workers.Length];
                if (w != null && w.model) return SpawnRigged(w.model, parent, 1.8f, w.yaw);
            }
            if (C.avatars == null || C.avatars.Length == 0) return null;
            var pf = C.avatars[Mathf.Abs(i) % C.avatars.Length]; if (!pf) return null;
            var n = Measure(pf, Mode.Height, 1.8f);
            var go = Place(pf, n, parent, false);
            go.transform.GetChild(0).localPosition += Vector3.up * 0.9f;
            return go;
        }
    }
}
