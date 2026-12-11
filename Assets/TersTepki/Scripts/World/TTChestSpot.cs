// Sandık yeri: oyun başlayınca burada sandık çıkar. Yerden fazla yer koyarsan her bölümde
// aralarından rastgele seçilir (TTLevel.chestCount kadar). Yükseklik yok sayılır, sandık yere konur.
using UnityEngine;

namespace TersTepki
{
    [AddComponentMenu("Ters Tepki/Sandık Yeri")]
    public class TTChestSpot : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.25f, 0.9f);
            Gizmos.matrix = Matrix4x4.TRS(new Vector3(transform.position.x, 0, transform.position.z), Quaternion.Euler(0, transform.eulerAngles.y, 0), Vector3.one);
            Gizmos.DrawWireCube(new Vector3(0, 0.4f, 0), new Vector3(1.3f, 0.8f, 0.9f));
            Gizmos.DrawLine(new Vector3(0, 0.8f, 0), new Vector3(0, 3f, 0));
        }
    }
}
