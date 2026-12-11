using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Pompe hydraulique alimentant une vanne. Chaque pompe a un numero de serie (plaque signaletique)
/// et un ordre de cablage propre : la notice de raccordement donne, pour chaque numero de serie,
/// la couleur de cable a brancher sur L1, L2 et L3 dans le tableau electrique.
///
/// Bien cablee, la pompe demarre (voyants verts, rotor qui tourne, bruit de moteur) et sa vanne
/// devient manipulable. Mal cablee ou debranchee, elle s'arrete et sa vanne est bloquee.
/// </summary>
public class Pompe : MonoBehaviour
{
    [Header("Identification")]
    public string nomPompe = "A";
    public string numeroSerie = "HX-0000-A";

    [Tooltip("Couleur de cable attendue sur L1, L2 et L3 (dans cet ordre).")]
    public CouleurCable[] cablageAttendu = { CouleurCable.Rouge, CouleurCable.Bleu, CouleurCable.Jaune };

    [Header("Tableau electrique")]
    [Tooltip("Bornes L1, L2, L3 de cette pompe dans le tableau.")]
    public BorneCable[] bornes;

    [Header("Vanne")]
    public GestionVannes vanne;
    [Tooltip("La vanne ne peut etre tournee que si la pompe tourne.")]
    public bool vanneBloqueeSansCourant = true;
    [Tooltip("Si renseigne : une fois la pression validee, la vanne reste bloquee meme si la pompe tourne.")]
    public ControlePressionPortes controle;

    [Header("Retours")]
    public Renderer[] voyants;
    public Material materiauArret;
    public Material materiauMarche;
    [Tooltip("Pieces qui tournent autour de leur axe Z local quand la pompe tourne (rotor, ventilateur).")]
    public Transform[] piecesTournantes;
    public float vitesseRotation = 900f;
    public AudioSource sonMoteur;
    public float volumeMoteur = 0.5f;

    [Header("Evenements")]
    public UnityEvent OnDemarrage = new UnityEvent();
    public UnityEvent OnArret = new UnityEvent();

    /// <summary>Vrai si la pompe est correctement cablee (donc alimentee).</summary>
    public bool Alimentee { get; private set; }

    float regime; // 0 = arretee, 1 = plein regime (montee / descente progressive)

    void Start()
    {
        Alimentee = EstBienCablee();
        AppliquerVoyants();
        regime = Alimentee ? 1f : 0f;
        MettreAJourVanne();
    }

    void Update()
    {
        bool ok = EstBienCablee();
        if (ok != Alimentee)
        {
            Alimentee = ok;
            AppliquerVoyants();
            if (ok) OnDemarrage.Invoke(); else OnArret.Invoke();
        }

        regime = Mathf.MoveTowards(regime, Alimentee ? 1f : 0f, Time.deltaTime / 1.5f);

        if (piecesTournantes != null)
            foreach (var piece in piecesTournantes)
                if (piece != null) piece.Rotate(0f, 0f, vitesseRotation * regime * Time.deltaTime, Space.Self);

        if (sonMoteur != null)
        {
            sonMoteur.volume = regime * volumeMoteur;
            sonMoteur.pitch = Mathf.Lerp(0.55f, 1f, regime);
            if (regime > 0f && !sonMoteur.isPlaying) sonMoteur.Play();
            else if (regime <= 0f && sonMoteur.isPlaying) sonMoteur.Stop();
        }

        MettreAJourVanne();
    }

    /// <summary>Vrai si chaque borne L1..L3 porte la fiche de la couleur attendue.</summary>
    public bool EstBienCablee()
    {
        if (bornes == null || cablageAttendu == null || bornes.Length < cablageAttendu.Length) return false;
        for (int i = 0; i < cablageAttendu.Length; i++)
        {
            var fiche = bornes[i] != null ? bornes[i].FicheBranchee : null;
            if (fiche == null || fiche.couleur != cablageAttendu[i]) return false;
        }
        return true;
    }

    void MettreAJourVanne()
    {
        if (!vanneBloqueeSansCourant || vanne == null) return;
        var grab = vanne.GetComponent<XRGrabInteractable>();
        if (grab == null) return;
        bool autorisee = Alimentee && !(controle != null && controle.PressionAtteinte);
        if (grab.enabled != autorisee) grab.enabled = autorisee;
    }

    void AppliquerVoyants()
    {
        Material m = Alimentee ? materiauMarche : materiauArret;
        if (m == null || voyants == null) return;
        foreach (var v in voyants)
            if (v != null) v.sharedMaterial = m;
    }
}
