// Sahnedeki bina kökü: altındaki KEPiece duvarları bu binaya aittir. Nesnenin konumu = binanın zemin merkezi.
// Binayı taşıyabilirsin; döndürme yapma (çatı/çarpışma eksene hizalı kabul edilir).
using UnityEngine;

namespace KaijuEkip
{
    [DisallowMultipleComponent]
    public class KEBuilding : MonoBehaviour
    {
        public int floors = 3;
        public int style;
        [Tooltip("Genişlik (x), yükseklik (y), derinlik (z), metre")]
        public Vector3 size = new Vector3(9, 9, 9);
        public Color color = Color.grey;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * 0.5f, size);
        }
    }
}
