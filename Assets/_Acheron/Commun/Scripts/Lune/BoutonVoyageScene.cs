using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Bouton qui emmene le joueur dans une autre scene : fondu au noir, chargement en arriere-plan, puis bascule.
/// S'appuie au doigt (XRPokeFilter) ou en saisissant avec la manette.
/// Organisation : ce script + XRSimpleInteractable + XRPokeFilter + BoxCollider ; enfant "visuel" qui s'enfonce (+Z local).
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class BoutonVoyageScene : MonoBehaviour
{
    /// <summary>Scene d'ou l'on vient (pour le bouton retour).</summary>
    public static string sceneDeDepart;

    [Header("Destination")]
    [Tooltip("Chemin de la scene a charger, ex. Assets/_Acheron/Scenes/Lune.unity")]
    public string sceneCible = "Assets/_Acheron/Scenes/Lune.unity";
    [Tooltip("Si coche : retourne a la scene d'ou l'on vient (sceneCible sert si on a lance cette scene directement)")]
    public bool retourSceneDepart;

    [Header("Retour visuel / son")]
    public Transform visuel;
    public float enfoncement = 0.006f;
    public AudioSource sonClic;

    [Header("Fondu")]
    [Tooltip("Materiau avec le shader Acheron/Fondu")]
    public Material materiauFondu;
    public float dureeFondu = 1.2f;

    XRSimpleInteractable interactable;
    Vector3 positionRepos;
    bool parti;

    // Apparition en fondu dans la scene d'arrivee (sauf si elle a sa propre sequence, comme la Lune)
    static Material fonduAArrivee;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Initialiser()
    {
        fonduAArrivee = null;
        SceneManager.sceneLoaded -= SceneChargee;
        SceneManager.sceneLoaded += SceneChargee;
    }

    static void SceneChargee(Scene scene, LoadSceneMode mode)
    {
        if (fonduAArrivee == null) return;
        var modele = fonduAArrivee;
        fonduAArrivee = null;
        if (FindFirstObjectByType<SequenceLune>() != null) return;
        var fondu = FonduEcran.Sur(FonduEcran.CameraJoueur(), modele);
        if (fondu == null) return;
        fondu.Regler(1f);
        fondu.StartCoroutine(fondu.Fondu(0f, 1.5f));
    }

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        if (visuel != null) positionRepos = visuel.localPosition;
    }

    void OnEnable() { interactable.selectEntered.AddListener(Appui); }
    void OnDisable() { interactable.selectEntered.RemoveListener(Appui); }

    void Appui(SelectEnterEventArgs args)
    {
        if (parti) return;
        parti = true;
        StartCoroutine(Voyage());
    }

    IEnumerator Voyage()
    {
        if (visuel != null) visuel.localPosition = positionRepos + Vector3.forward * enfoncement;
        if (sonClic != null) sonClic.Play();

        string cible = sceneCible;
        if (retourSceneDepart && !string.IsNullOrEmpty(sceneDeDepart)) cible = sceneDeDepart;
        sceneDeDepart = SceneManager.GetActiveScene().path;

        var op = ChargerScene(cible);
        if (op == null) { parti = false; yield break; }
        op.allowSceneActivation = false;

        var fondu = FonduEcran.Sur(FonduEcran.CameraJoueur(), materiauFondu);
        if (fondu != null) yield return fondu.Fondu(1f, dureeFondu);

        while (op.progress < 0.9f) yield return null;
        fonduAArrivee = materiauFondu;
        op.allowSceneActivation = true;
    }

    /// <summary>Charge par chemin ; dans l'editeur, accepte aussi une scene absente des Build Settings.</summary>
    static AsyncOperation ChargerScene(string chemin)
    {
        if (SceneUtility.GetBuildIndexByScenePath(chemin) >= 0)
            return SceneManager.LoadSceneAsync(chemin, LoadSceneMode.Single);
#if UNITY_EDITOR
        return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(chemin, new LoadSceneParameters(LoadSceneMode.Single));
#else
        Debug.LogError("BoutonVoyageScene : la scene " + chemin + " n'est pas dans les Build Settings.");
        return null;
#endif
    }
}
