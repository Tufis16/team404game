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

        class Norm { public Vector3 center, scale = Vector3.one, size; public Quaternion rot = Quaternion.identity; }
        static readonly Dictionary<GameObject, Norm> norms = new Dictionary<GameObject, Norm>();
        enum Mode { Keep, Wall, LongZ, Height }

        // ---------------- ölçüm ----------------
        static Bounds MeshBounds(GameObject root)
        {
            var inv = root.transform.worldToLocalMatrix;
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
        static Norm Measure(GameObject prefab, Mode mode, float targetH)
        {
            if (norms.TryGetValue(prefab, out var n)) return n;
            n = new Norm();
            var b = MeshBounds(prefab);
            n.center = b.center;
            var sz = b.size;
            bool rot90 = (mode == Mode.Wall && sz.z > sz.x) || (mode == Mode.LongZ && sz.x > sz.z);
            if (rot90) n.rot = Quaternion.Euler(0, 90, 0);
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
            var go = Object.Instantiate(prefab, holder, false);
            go.transform.localRotation = n.rot; go.transform.localScale = n.scale;
            go.transform.localPosition = -(n.rot * Vector3.Scale(n.center, n.scale));
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            if (doubleSided) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = TwoSided(r.sharedMaterials);
            return holder.gameObject;
        }

        // ---------------- malzeme ----------------
        static readonly Dictionary<Material, Material> twoSided = new Dictionary<Material, Material>();
        static Material[] TwoSided(Material[] ms)
        {
            var o = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i]; if (!m) continue;
                if (!twoSided.TryGetValue(m, out var t))
                {
                    t = new Material(m) { name = m.name + " (çift yüz)" };
                    if (t.HasProperty("_Cull")) t.SetFloat("_Cull", 0);
                    t.doubleSidedGI = true;
                    twoSided[m] = t;
                }
                o[i] = t;
            }
            return o;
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
                return Place(pf, Measure(pf, Mode.Wall, 0), parent, true);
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
        /// <summary>Oyuncu karakteri (1.8 m), tabanı y=0'da, yüzü +Z.</summary>
        public static GameObject SpawnAvatar(int i, Transform parent)
        {
            var C = Catalog; if (!C || C.avatars == null || C.avatars.Length == 0) return null;
            var pf = C.avatars[Mathf.Abs(i) % C.avatars.Length]; if (!pf) return null;
            var n = Measure(pf, Mode.Height, 1.8f);
            var go = Place(pf, n, parent, false);
            go.transform.GetChild(0).localPosition += Vector3.up * 0.9f;
            return go;
        }
    }
}
