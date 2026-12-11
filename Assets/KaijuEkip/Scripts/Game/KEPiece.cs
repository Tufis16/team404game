// Sahnedeki şehir parçası (duvar modülü, sokak objesi ya da araba). Konum/dönüş Transform'dan okunur:
// editörde elle taşıyabilir, kopyalayabilir, silebilirsin. Oyun başında KECityScene bunları veriye çevirir.
using UnityEngine;

namespace KaijuEkip
{
    [DisallowMultipleComponent]
    public class KEPiece : MonoBehaviour
    {
        public SKind kind;
        [Tooltip("Model çeşidi. Duvarda: stil*8 + tip (0 düz, 1-2 pencere, 3-4 kapı)")]
        public int variant;
        [Tooltip("Çarpışma kutusu boyutu (m), merkez bu nesnenin orijini")]
        public Vector3 size = Vector3.one;
        [Header("Yalnız duvarlar")]
        public int floor;
        [Tooltip("Binanın çevresinde sütun numarası (üst üste parçaları bağlamak için)")]
        public int column;
        public Color tint = Color.grey;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
