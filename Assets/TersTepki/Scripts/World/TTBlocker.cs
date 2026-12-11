// Engel: oyuncunun içinden geçemediği, üstüne çıkabildiği ve nişanı kesen dikey silindir.
// Kayalara, sütunlara ya da kendi modellerine ekle. Eklenince modelin boyutuna kendiliğinden oturur;
// Inspector'da yarıçap ve yüksekliği elle düzeltebilirsin (turuncu çizgiler Scene'de gösterir).
using UnityEngine;

namespace TersTepki
{
    [AddComponentMenu("Ters Tepki/Engel (çarpışma)")]
    public class TTBlocker : MonoBehaviour
    {
        [Tooltip("İçinden geçilemeyen yarıçap (m). Nesnenin ölçeği ayrıca uygulanır.")]
        public float radius = 1f;
        [Tooltip("Engelin yüksekliği (m). Bunun üstüne çıkılabilir; 6 m'den alçaksa üstünde durulur.")]
        public float height = 1f;

        public float WorldRadius { get { var s = transform.lossyScale; return radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)); } }
        public float WorldTop => transform.position.y + height * Mathf.Abs(transform.lossyScale.y);

        // bileşen eklenince (ya da Inspector'da Reset) modelin sınırlarına otur
        void Reset() => FitToRenderers();

        [ContextMenu("Modele Oturt")]
        public void FitToRenderers()
        {
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            var s = transform.lossyScale; float sxz = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z), 0.0001f), sy = Mathf.Max(Mathf.Abs(s.y), 0.0001f);
            radius = Mathf.Min(b.extents.x, b.extents.z) * 0.9f / sxz;
            height = Mathf.Max(0.1f, b.max.y - transform.position.y) / sy;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            Vector3 p = transform.position; float r = WorldRadius, top = WorldTop;
            const int N = 24;
            for (int i = 0; i < N; i++)
            {
                float a0 = i / (float)N * Mathf.PI * 2, a1 = (i + 1) / (float)N * Mathf.PI * 2;
                var o0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r); var o1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                Gizmos.DrawLine(p + o0, p + o1);
                Gizmos.DrawLine(new Vector3(p.x, top, p.z) + o0, new Vector3(p.x, top, p.z) + o1);
                if (i % 6 == 0) Gizmos.DrawLine(p + o0, new Vector3(p.x, top, p.z) + o0);
            }
        }
    }
}
