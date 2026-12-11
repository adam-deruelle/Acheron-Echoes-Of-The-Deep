using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Gyrophare d'alarme : deux faisceaux rouges qui tournent en permanence,
    /// comme si le confinement avait été rompu.
    /// </summary>
    public class Gyrophare : MonoBehaviour
    {
        [Tooltip("Le pivot qui porte les spots (tourne autour de son axe Y)")]
        [SerializeField] private Transform pivot;

        [Tooltip("Vitesse de rotation, en tours par minute")]
        [SerializeField] private float toursParMinute = 55f;

        private void Update()
        {
            if (pivot == null) return;
            pivot.Rotate(0f, toursParMinute * 6f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
