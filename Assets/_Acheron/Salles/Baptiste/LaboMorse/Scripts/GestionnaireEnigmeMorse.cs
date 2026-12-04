using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Cerveau de l'énigme des lampes.
    ///
    /// Déroulement :
    ///   1. Le mot secret ("GEII") est traduit en morse : --. / . / .. / ..
    ///   2. Chaque symbole est attribué à UNE lampe, dans l'ordre : il faut donc
    ///      autant de lampes que de symboles (GEII = 8 symboles = 8 lampes).
    ///   3. Les lampes s'allument l'une après l'autre : 0,5 s = court, 1,5 s = long.
    ///      Une pause plus longue sépare les lettres (les lampes sont aussi groupées
    ///      physiquement par lettre sur le panneau).
    ///   4. La séquence tourne en boucle jusqu'à ce que le coffre soit ouvert.
    ///
    /// Le joueur décode le morse (dicté de l'extérieur), obtient GEII, convertit en
    /// ASCII (71 69 73 73) et tape ces chiffres sur le clavier du coffre.
    /// </summary>
    public class GestionnaireEnigmeMorse : MonoBehaviour
    {
        [Header("Message")]
        [Tooltip("Le mot transmis en morse par les lampes. 'GEII' = 8 symboles = 8 lampes.\n" +
                 "Changer ce mot met automatiquement à jour les lampes ET le code du coffre.")]
        [SerializeField] private string motSecret = "GEII";

        [Header("Lampes")]
        [Tooltip("Les lampes, dans l'ordre de lecture (gauche -> droite). " +
                 "Il en faut exactement une par symbole morse du mot secret.")]
        [SerializeField] private LampeMorse[] lampes = new LampeMorse[0];

        [Header("Durées (secondes)")]
        [Tooltip("Durée d'un éclat court (un point)")]
        [SerializeField] private float dureeCourt = 0.5f;

        [Tooltip("Durée d'un éclat long (un trait)")]
        [SerializeField] private float dureeLong = 1.5f;

        [Tooltip("Silence entre deux symboles d'une même lettre")]
        [SerializeField] private float pauseEntreSymboles = 0.45f;

        [Tooltip("Silence entre deux lettres")]
        [SerializeField] private float pauseEntreLettres = 1.6f;

        [Tooltip("Silence avant que la séquence ne recommence")]
        [SerializeField] private float pauseAvantRepetition = 4f;

        [Header("Comportement")]
        [Tooltip("Démarrer la séquence dès le lancement de la scène")]
        [SerializeField] private bool demarrerAuLancement = true;

        [Tooltip("Arrêter les lampes (et les laisser éteintes) quand le coffre est ouvert")]
        [SerializeField] private bool arreterQuandResolu = true;

        [Header("Événements")]
        [Tooltip("À chaque symbole affiché (utile pour des sous-titres ou du debug)")]
        public UnityEvent<SymboleMorse> OnSymboleAffiche = new UnityEvent<SymboleMorse>();

        [Tooltip("À chaque fois que la séquence complète vient d'être jouée")]
        public UnityEvent OnSequenceTerminee = new UnityEvent();

        /// <summary>Le code ASCII que le joueur doit taper sur le coffre ("GEII" -> "71697373").</summary>
        public string CodeAttendu => OutilsMorse.CodeAscii(motSecret);

        /// <summary>Le mot transmis par les lampes.</summary>
        public string MotSecret => motSecret;

        /// <summary>Nombre de lampes nécessaires pour ce mot.</summary>
        public int NombreDeLampesNecessaires => OutilsMorse.NombreDeSymboles(motSecret);

        private Coroutine boucle;

        private void Start()
        {
            if (!VerifierLampes()) return;
            Debug.Log("[Labo] Énigme morse : " + OutilsMorse.Resume(motSecret));
            if (demarrerAuLancement) Demarrer();
        }

        /// <summary>Lance (ou relance) la diffusion en boucle du message.</summary>
        public void Demarrer()
        {
            Arreter();
            boucle = StartCoroutine(RoutineBoucle());
        }

        /// <summary>Arrête la diffusion et éteint toutes les lampes.</summary>
        public void Arreter()
        {
            if (boucle != null)
            {
                StopCoroutine(boucle);
                boucle = null;
            }
            EteindreToutesLesLampes();
        }

        /// <summary>À brancher sur l'ouverture du coffre : arrête les lampes si l'option est cochée.</summary>
        public void QuandEnigmeResolue()
        {
            if (arreterQuandResolu) Arreter();
        }

        private IEnumerator RoutineBoucle()
        {
            List<List<SymboleMorse>> lettres = OutilsMorse.Lettres(motSecret);

            while (true)
            {
                int indexLampe = 0;

                for (int l = 0; l < lettres.Count; l++)
                {
                    List<SymboleMorse> lettre = lettres[l];

                    for (int s = 0; s < lettre.Count; s++)
                    {
                        if (indexLampe >= lampes.Length) break;

                        LampeMorse lampe = lampes[indexLampe];
                        float duree = lettre[s] == SymboleMorse.Long ? dureeLong : dureeCourt;

                        if (lampe != null) lampe.Eclat(duree);
                        OnSymboleAffiche.Invoke(lettre[s]);

                        yield return new WaitForSeconds(duree);

                        indexLampe++;

                        // Pause entre deux symboles de la même lettre
                        if (s < lettre.Count - 1) yield return new WaitForSeconds(pauseEntreSymboles);
                    }

                    // Pause plus longue entre deux lettres
                    if (l < lettres.Count - 1) yield return new WaitForSeconds(pauseEntreLettres);
                }

                OnSequenceTerminee.Invoke();
                yield return new WaitForSeconds(pauseAvantRepetition);
            }
        }

        private void EteindreToutesLesLampes()
        {
            foreach (LampeMorse lampe in lampes)
            {
                if (lampe != null) lampe.Eteindre();
            }
        }

        /// <summary>Prévient dans la console si le nombre de lampes ne colle pas au mot.</summary>
        private bool VerifierLampes()
        {
            int necessaires = NombreDeLampesNecessaires;

            if (lampes == null || lampes.Length == 0)
            {
                Debug.LogError("[Labo] Aucune lampe assignée sur " + name + " : l'énigme ne peut pas démarrer.", this);
                return false;
            }

            if (lampes.Length != necessaires)
            {
                Debug.LogWarning("[Labo] " + lampes.Length + " lampe(s) assignée(s) alors que \"" + motSecret +
                                 "\" demande " + necessaires + " symbole(s). Les symboles en trop ne seront pas affichés.", this);
            }

            return true;
        }

        private void OnValidate()
        {
            dureeCourt = Mathf.Max(0.05f, dureeCourt);
            dureeLong = Mathf.Max(dureeCourt + 0.05f, dureeLong);
        }

        [ContextMenu("Afficher le code attendu dans la console")]
        private void AfficherCode()
        {
            Debug.Log("[Labo] " + OutilsMorse.Resume(motSecret) + "   (code du coffre : " + CodeAttendu + ")", this);
        }
    }
}
