using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Ralentit l'animation d'un modèle (créature en suspension dans le liquide) :
    /// fonctionne avec un Animator comme avec l'ancien composant Animation.
    /// </summary>
    public class AnimationLente : MonoBehaviour
    {
        [Tooltip("Vitesse de l'animation (1 = normale)")]
        [Range(0f, 2f)]
        [SerializeField] private float vitesse = 0.3f;

        private void Start()
        {
            foreach (Animator animator in GetComponentsInChildren<Animator>())
            {
                animator.speed = vitesse;
            }

            foreach (Animation animation in GetComponentsInChildren<Animation>())
            {
                foreach (AnimationState etat in animation)
                {
                    etat.speed = vitesse;
                    etat.wrapMode = WrapMode.Loop;
                }
                if (!animation.isPlaying) animation.Play();
            }
        }
    }
}
