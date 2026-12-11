using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Chargeur de pistolet 9 mm (17 cartouches). Se prend en main, s'insère dans la crosse
    /// quand on l'approche du puits de chargeur, et ressort quand on appuie sur le bouton
    /// de l'arme (A / X). La cartouche du dessus est visible tant qu'il en reste.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Chargeur : MonoBehaviour
    {
        public static readonly List<Chargeur> Tous = new List<Chargeur>();

        [SerializeField] private int capacite = 17;
        [SerializeField] private int munitions = 17;
        [Tooltip("Point au sommet du chargeur (côté cartouches), sert à détecter l'insertion.")]
        [SerializeField] private Transform pointHaut;
        [Tooltip("Cartouche visible au sommet du chargeur (cachée quand il est vide).")]
        [SerializeField] private GameObject cartoucheVisible;

        private XRGrabInteractable prise;
        private Rigidbody corps;
        private Collider[] colliders;
        private Transform parentOrigine;

        public int Munitions => munitions;
        public int Capacite => capacite;
        public bool EstVide => munitions <= 0;
        public bool EstInsere { get; private set; }
        public bool EstTenuEnMain => prise != null && prise.isSelected && !EstInsere;
        public Transform PointHaut => pointHaut != null ? pointHaut : transform;

        private void Awake()
        {
            prise = GetComponent<XRGrabInteractable>();
            corps = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            parentOrigine = transform.parent;
            MettreAJourVisuel();
        }

        private void OnEnable() { if (!Tous.Contains(this)) Tous.Add(this); }
        private void OnDisable() { Tous.Remove(this); }

        /// <summary>Retire une cartouche (pour la chambrer). Renvoie false si vide.</summary>
        public bool PrendreCartouche()
        {
            if (munitions <= 0) return false;
            munitions--;
            MettreAJourVisuel();
            return true;
        }

        public void Remplir()
        {
            munitions = capacite;
            MettreAJourVisuel();
        }

        private void MettreAJourVisuel()
        {
            if (cartoucheVisible != null) cartoucheVisible.SetActive(munitions > 0);
        }

        /// <summary>Le chargeur quitte la main et se loge dans l'arme.</summary>
        public void Inserer(Transform logement)
        {
            if (prise != null && prise.isSelected && prise.interactionManager != null)
                prise.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)prise);
            if (prise != null) prise.enabled = false;

            corps.isKinematic = true;
            corps.interpolation = RigidbodyInterpolation.None;
            foreach (Collider c in colliders) c.enabled = false;

            EstInsere = true;
            transform.SetParent(logement, true);
            StopAllCoroutines();
            StartCoroutine(Glisser(Vector3.zero, Quaternion.identity, 0.06f));
        }

        /// <summary>Le chargeur tombe de l'arme.</summary>
        public void Liberer(Vector3 vitesse, Collider[] collidersArme)
        {
            StopAllCoroutines();
            EstInsere = false;
            transform.SetParent(parentOrigine, true);

            foreach (Collider c in colliders) c.enabled = true;
            if (collidersArme != null)
                foreach (Collider a in collidersArme) foreach (Collider c in colliders) if (a != null) Physics.IgnoreCollision(a, c, true);

            corps.isKinematic = false;
            corps.interpolation = RigidbodyInterpolation.Interpolate;
            corps.linearVelocity = vitesse;
            corps.angularVelocity = Vector3.zero;
            if (prise != null) prise.enabled = true;

            StartCoroutine(RetablirCollisions(collidersArme));
        }

        private IEnumerator Glisser(Vector3 positionFinale, Quaternion rotationFinale, float duree)
        {
            Vector3 p0 = transform.localPosition;
            Quaternion r0 = transform.localRotation;
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                float k = t / duree;
                transform.localPosition = Vector3.Lerp(p0, positionFinale, k);
                transform.localRotation = Quaternion.Slerp(r0, rotationFinale, k);
                yield return null;
            }
            transform.localPosition = positionFinale;
            transform.localRotation = rotationFinale;
        }

        private IEnumerator RetablirCollisions(Collider[] collidersArme)
        {
            yield return new WaitForSeconds(0.6f);
            if (collidersArme == null) yield break;
            foreach (Collider a in collidersArme) foreach (Collider c in colliders) if (a != null && c != null) Physics.IgnoreCollision(a, c, false);
        }

        [ContextMenu("Remplir le chargeur")]
        private void RemplirMenu() { Remplir(); }
    }
}
