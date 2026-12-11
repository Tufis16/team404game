// Işınlayıcı yeri: oyun başlayınca ışınlayıcı burada çıkar. Birden fazla koyarsan her bölümde biri seçilir.
// Mor halka, ışınlayıcı çalışırken oyuncuların içinde durması gereken alanı (14 m) gösterir.
using UnityEngine;

namespace TersTepki
{
    [AddComponentMenu("Ters Tepki/Işınlayıcı Yeri")]
    public class TTTeleSpot : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            var p = new Vector3(transform.position.x, 0.05f, transform.position.z);
            Gizmos.color = new Color(0.75f, 0.4f, 1f, 0.95f);
            Gizmos.DrawWireSphere(p + Vector3.up * 2, 0.65f);
            Gizmos.DrawLine(p, p + Vector3.up * 8);
            Circle(p, 3.2f); Gizmos.color = new Color(0.75f, 0.4f, 1f, 0.4f); Circle(p, 14f);
        }
        static void Circle(Vector3 c, float r)
        {
            const int N = 40;
            for (int i = 0; i < N; i++)
            {
                float a0 = i / (float)N * Mathf.PI * 2, a1 = (i + 1) / (float)N * Mathf.PI * 2;
                Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), c + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r));
            }
        }
    }
}
