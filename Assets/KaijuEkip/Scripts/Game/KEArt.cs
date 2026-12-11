// Asset yuvaları: kendi modellerini buraya sürükle, oyun küp yerine onları kullanır.
// Boş bırakılan her yuva için basit şekilli (küp/silindir) prototip görüntü üretilir.
// Model, verilen kutu boyutuna oturacak şekilde otomatik ölçeklenir (taban y=0, merkezde).
using UnityEngine;

namespace KaijuEkip
{
    public class KEArt : MonoBehaviour
    {
        public static KEArt I;

        [Header("Malzemeler (Sahneyi Kur doldurur)")]
        public Material lit;          // URP Lit
        public Material unlit;        // URP Unlit
        public Material psxScreen;    // düşük çözünürlük + renk kısma + dither

        [Header("Şehir")]
        [Tooltip("Rastgele seçilir. Boş ise küp binalar.")]
        public GameObject[] buildings;
        public GameObject lamp, trashCan, mailbox, bench, hydrant;
        public GameObject truck;

        [Header("PSX görünümü")]
        [Tooltip("İç çözünürlük yüksekliği (piksel). Lethal Company havası için 240-400 arası.")]
        public int psxHeight = 300;
        [Range(4, 64)] public int colorLevels = 20;
        [Range(0, 2)] public float dither = 1f;

        void Awake() { I = this; }

        public GameObject Prefab(SKind k, int variant)
        {
            switch (k)
            {
                case SKind.Bina: return buildings != null && buildings.Length > 0 ? buildings[Mathf.Abs(variant) % buildings.Length] : null;
                case SKind.Lamba: return lamp;
                case SKind.Cop: return trashCan;
                case SKind.Posta: return mailbox;
                case SKind.Bank: return bench;
                default: return hydrant;
            }
        }

        /// <summary>Prefab'ı kutuya oturtur: tabanı y=0'da, ortası merkezde, boyutu size'a eşit.</summary>
        public static GameObject Fit(GameObject prefab, Transform parent, Vector3 size)
        {
            var go = Instantiate(prefab, parent, false);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return go;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var inv = parent ? parent.lossyScale : Vector3.one;
            var bs = new Vector3(b.size.x / Mathf.Max(1e-4f, inv.x), b.size.y / Mathf.Max(1e-4f, inv.y), b.size.z / Mathf.Max(1e-4f, inv.z));
            var sc = new Vector3(size.x / Mathf.Max(1e-4f, bs.x), size.y / Mathf.Max(1e-4f, bs.y), size.z / Mathf.Max(1e-4f, bs.z));
            go.transform.localScale = sc;
            // yeniden hizala
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var localMin = parent ? parent.InverseTransformPoint(b.min) : b.min;
            var localC = parent ? parent.InverseTransformPoint(b.center) : b.center;
            go.transform.localPosition -= new Vector3(localC.x, localMin.y, localC.z);
            return go;
        }
    }
}
