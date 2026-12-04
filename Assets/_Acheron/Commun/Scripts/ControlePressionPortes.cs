using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Acheron.Enigmes.Piano;

/// <summary>
/// Salle centrale : surveille la pression des vannes et deverrouille les portes de sortie
/// (Laboratoire, Piano, Finale) quand la pression finale est atteinte.
///
/// Condition (les deux a la fois) :
///  - la pression finale (SOMME des pressions des vannes, comme l'afficheur de la salle) est
///    ENTRE "pressionMin" et "pressionMax" (4 et 5 bar par defaut, bornes comprises) ;
///  - chaque vanne de "vannesObligatoirementFermees" (Vanne_A) est a 0
///    (pression <= "toleranceFermee").
/// La condition doit tenir "dureeValidation" secondes d'affilee (evite de valider en passant
/// dans la plage en tournant). Une fois validee, c'est definitif : les portes restent
/// deverrouillees et les vannes ne peuvent plus etre touchees.
///
///
/// A la validation : le son est joue une fois, les voyants passent au vert, les portes
/// (PorteBattante, verrouillees au demarrage) deviennent ouvrables a la main.
/// </summary>
public class ControlePressionPortes : MonoBehaviour
{
    [Header("Pression")]
    [Tooltip("Vannes dont on additionne la pression (pression finale = somme).")]
    public GestionVannes[] vannes;

    [Tooltip("Pression finale minimale (bar) : la somme des vannes doit etre >= a cette valeur.")]
    public float pressionMin = 4f;

    [Tooltip("Pression finale maximale (bar) : la somme des vannes doit etre <= a cette valeur.")]
    public float pressionMax = 5f;

    [Tooltip("Vannes qui doivent obligatoirement etre fermees (en plus de la pression totale).")]
    public GestionVannes[] vannesObligatoirementFermees;

    [Tooltip("Une vanne est consideree fermee (a 0) si sa pression est inferieure ou egale a cette valeur (bar).")]
    public float toleranceFermee = 0.05f;

    [Tooltip("Temps (s) pendant lequel la condition doit rester remplie avant de valider.")]
    public float dureeValidation = 0.5f;

    [Tooltip("Une fois la pression validee, les vannes ne peuvent plus etre attrapees.")]
    public bool bloquerVannesApresValidation = true;

    [Header("Portes")]
    [Tooltip("Portes deverrouillees quand la pression finale est atteinte.")]
    public PorteBattante[] portes;

    [Header("Son")]
    public AudioSource sourceSon;
    public AudioClip sonPressionAtteinte;

    [Header("Voyants (optionnel)")]
    [Tooltip("Renderers des voyants a cote des pancartes : rouge = verrouille, vert = ouvert.")]
    public Renderer[] voyants;
    public Material materiauVerrouille;
    public Material materiauDeverrouille;

    [Header("Evenements")]
    public UnityEvent OnPressionAtteinte = new UnityEvent();

    /// <summary>Vrai une fois la pression finale atteinte (definitif).</summary>
    public bool PressionAtteinte { get; private set; }

    float tempsCondition;

    void Start()
    {
        // Les portes sont verrouillees tant que la pression n'est pas bonne
        foreach (var porte in portes)
            if (porte != null) porte.Verrouiller(true);
        AppliquerVoyants(false);
    }

    void Update()
    {
        if (PressionAtteinte) return;

        if (ConditionRemplie())
        {
            tempsCondition += Time.deltaTime;
            if (tempsCondition >= dureeValidation) Valider();
        }
        else
        {
            tempsCondition = 0f;
        }
    }

    /// <summary>Pression finale = somme des pressions des vannes (comme l'afficheur de la salle).</summary>
    public float PressionTotale()
    {
        float total = 0f;
        if (vannes != null)
            foreach (var vanne in vannes)
                if (vanne != null) total += vanne.pression;
        return total;
    }

    /// <summary>Vrai si toutes les vannes obligatoires sont fermees.</summary>
    public bool VannesObligatoiresFermees()
    {
        if (vannesObligatoirementFermees == null) return true;
        foreach (var vanne in vannesObligatoirementFermees)
            if (vanne == null || vanne.pression > toleranceFermee) return false;
        return true;
    }

    /// <summary>Vrai si la pression totale est dans la plage attendue [pressionMin, pressionMax].</summary>
    public bool PressionDansLaPlage()
    {
        float p = PressionTotale();
        return p >= pressionMin && p <= pressionMax;
    }

    /// <summary>Vrai si la condition d'ouverture est remplie en ce moment (sans la duree de validation).</summary>
    public bool ConditionRemplie()
    {
        if (vannes == null || vannes.Length == 0) return false;
        return PressionDansLaPlage() && VannesObligatoiresFermees();
    }


    void Valider()
    {
        PressionAtteinte = true;

        if (sourceSon != null)
        {
            if (sonPressionAtteinte != null) sourceSon.PlayOneShot(sonPressionAtteinte);
            else sourceSon.Play();
        }

        foreach (var porte in portes)
            if (porte != null) porte.Deverrouiller();

        if (bloquerVannesApresValidation) BloquerVannes();

        AppliquerVoyants(true);
        OnPressionAtteinte.Invoke();
        Debug.Log("[ControlePressionPortes] Pression finale atteinte : portes deverrouillees.", this);
    }

    /// <summary>Plus personne ne peut attraper les vannes : la pression validee ne bouge plus.</summary>
    void BloquerVannes()
    {
        if (vannes == null) return;
        foreach (var vanne in vannes)
        {
            if (vanne == null) continue;
            // Desactiver l'interactable lache aussi la vanne si le joueur la tient encore
            var grab = vanne.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.enabled = false;
        }
    }

    void AppliquerVoyants(bool ouvert)
    {
        Material m = ouvert ? materiauDeverrouille : materiauVerrouille;
        if (m == null || voyants == null) return;
        foreach (var v in voyants)
            if (v != null) v.sharedMaterial = m;
    }

    // Test sans casque : en Play, clic droit sur le composant
    [ContextMenu("Test : valider la pression")]
    void TestValider()
    {
        if (Application.isPlaying && !PressionAtteinte) Valider();
        else if (!Application.isPlaying) Debug.LogWarning("Lance le mode Play pour tester.");
    }
}
