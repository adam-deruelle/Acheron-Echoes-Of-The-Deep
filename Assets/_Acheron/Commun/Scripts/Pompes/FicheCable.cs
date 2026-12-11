using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Fiche au bout d'un cable d'alimentation de pompe. On l'attrape a la main et on la branche
/// dans une borne (BorneCable) du tableau electrique.
///  - le cable est dessine entre le presse-etoupe (origineCable) et l'arriere de la fiche, avec un
///    leger affaissement ;
///  - lachee dans le vide, la fiche revient a sa place de repos ;
///  - tiree plus loin que "longueurMax", elle echappe a la main (le cable est trop court).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class FicheCable : MonoBehaviour
{
    [Header("Identification")]
    public Pompe pompe;
    public CouleurCable couleur;

    [Header("Cable")]
    [Tooltip("Point fixe d'ou sort le cable (presse-etoupe en bas du tableau).")]
    public Transform origineCable;
    [Tooltip("Point de la fiche ou arrive le cable.")]
    public Transform arriereFiche;
    public LineRenderer ligne;
    public int segments = 16;
    [Tooltip("Affaissement du cable (m) quand il est detendu.")]
    public float affaissement = 0.12f;
    [Tooltip("Longueur du cable (m) : au-dela, la fiche echappe a la main.")]
    public float longueurMax = 0.9f;

    [Header("Son")]
    public AudioSource source;
    public AudioClip sonBranchement;

    XRGrabInteractable grab;
    Vector3 positionRepos;
    Quaternion rotationRepos;
    Coroutine retour;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        positionRepos = transform.localPosition;
        rotationRepos = transform.localRotation;
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(QuandSaisie);
        grab.selectExited.AddListener(QuandLachee);
    }

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(QuandSaisie);
        grab.selectExited.RemoveListener(QuandLachee);
    }

    void QuandSaisie(SelectEnterEventArgs args)
    {
        if (retour != null) { StopCoroutine(retour); retour = null; }
        if (args.interactorObject is XRSocketInteractor && source != null && sonBranchement != null)
            source.PlayOneShot(sonBranchement);
    }

    void QuandLachee(SelectExitEventArgs args)
    {
        // Sortie d'une borne = la main vient de la reprendre : rien a faire
        if (args.interactorObject is XRSocketInteractor) return;
        retour = StartCoroutine(RevenirSiLibre());
    }

    IEnumerator RevenirSiLibre()
    {
        // Laisser le temps a une borne proche de capter la fiche
        yield return new WaitForSeconds(0.2f);
        if (grab.isSelected) { retour = null; yield break; }

        Vector3 p0 = transform.localPosition;
        Quaternion r0 = transform.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.localPosition = Vector3.Lerp(p0, positionRepos, k);
            transform.localRotation = Quaternion.Slerp(r0, rotationRepos, k);
            yield return null;
        }
        transform.localPosition = positionRepos;
        transform.localRotation = rotationRepos;
        retour = null;
    }

    void LateUpdate()
    {
        // Cable trop tendu : la fiche echappe a la main
        if (grab.isSelected && origineCable != null &&
            Vector3.Distance(origineCable.position, transform.position) > longueurMax)
        {
            var interactor = grab.firstInteractorSelecting;
            if (!(interactor is XRSocketInteractor))
                grab.interactionManager.SelectExit(interactor, grab);
        }
        DessinerCable();
    }

    void DessinerCable()
    {
        if (ligne == null || origineCable == null) return;
        Vector3 a = origineCable.position;
        Vector3 b = (arriereFiche != null ? arriereFiche : transform).position;
        float d = Vector3.Distance(a, b);
        // Plus le cable est tendu, moins il pend
        float pend = affaissement * Mathf.Clamp01(1.2f - d / Mathf.Max(0.01f, longueurMax));
        Vector3 c = (a + b) * 0.5f + Vector3.down * pend;

        ligne.useWorldSpace = true;
        ligne.positionCount = segments + 1;
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            Vector3 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
            ligne.SetPosition(i, p);
        }
    }
}
