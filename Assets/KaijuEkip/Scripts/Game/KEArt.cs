// Görsel ayarlar: malzemeler + PSX ekran. Modeller artık otomatik katalogdan gelir
// (Resources/KECatalog, editörde kendiliğinden güncellenir — bkz. KECatalogBuilder).
using UnityEngine;

namespace KaijuEkip
{
    public class KEArt : MonoBehaviour
    {
        public static KEArt I;

        [Header("Malzemeler (Sahneyi Kur doldurur; boşsa kodla bulunur)")]
        public Material lit;          // URP Lit
        public Material unlit;        // URP Unlit
        public Material psxScreen;    // düşük çözünürlük + renk kısma + dither

        [Header("PSX görünümü")]
        [Tooltip("İç çözünürlük yüksekliği (piksel). Lethal Company havası için 240-400 arası.")]
        public int psxHeight = 300;
        [Range(4, 64)] public int colorLevels = 20;
        [Range(0, 2)] public float dither = 1f;

        void Awake() { I = this; }
    }
}
