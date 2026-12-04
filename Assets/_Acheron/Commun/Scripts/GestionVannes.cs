using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Vanne tournante (XR Grab Interactable + ConfigurableJoint libre sur l'axe X local).
///
/// Probleme d'origine : en Velocity Tracking, XRI essaie de faire suivre a la vanne la position ET
/// l'orientation complete de la manette. Comme la vanne ne peut tourner qu'autour d'un axe, elle
/// suivait en pratique l'orientation du poignet projetee sur cet axe : des que la manette n'etait pas
/// parfaitement dans le plan de la vanne, la cible sautait d'un cote a l'autre et la vanne partait
/// dans tous les sens (et etait "lancee" au moment du lacher).
///
/// Correctif (pilotageParLaMain) :
///  - XRI garde la saisie (selection, retour haptique...) mais ne deplace plus la vanne
///    (trackPosition / trackRotation / throwOnDetach desactives) ;
///  - pendant la saisie, on mesure l'angle de la main autour de l'axe (comme un volant) et on applique
///    la variation a la vanne, bornee par les limites du joint. Seule la position de la main compte,
///    l'orientation du poignet est ignoree ;
///  - hors saisie, la vanne est maintenue sur son axe (pas de derive).
/// </summary>
[DefaultExecutionOrder(100)] // apres XRInteractionManager
public class GestionVannes : MonoBehaviour
{
    public float valeurMaxPression = 0;
    public float angleXMin = 177;
    public float angleXMax = 0;
    public float angle;
    public float pression;

    [Tooltip("Bloque les mouvements parasites (deplacement et rotation hors axe X).")]
    public bool bloquerHorsAxe = true;

    [Tooltip("La vanne suit l'angle de la main autour de son axe (comme un volant) au lieu du Velocity Tracking de XRI.")]
    public bool pilotageParLaMain = true;

    [Tooltip("En dessous de cette distance a l'axe (m), la main est trop proche du centre pour donner un angle fiable.")]
    public float rayonMinMain = 0.02f;

    Rigidbody rb;
    XRGrabInteractable grab;
    Vector3 positionLocaleInitiale;
    Quaternion rotationLocaleInitiale;

    // XRI detache la vanne de son parent pendant la saisie (retainTransformParent la remet au lacher) :
    // tous les calculs se font donc par rapport au parent d'origine, jamais par rapport a transform.parent.
    Transform parentInitial;
    float angleMinRotation, angleMaxRotation; // plage autorisee (twist autour de X, en degres)
    float angleCible;
    float angleMainPrecedent;
    bool angleMainValide;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        positionLocaleInitiale = transform.localPosition;
        rotationLocaleInitiale = transform.localRotation;
        parentInitial = transform.parent;

        // Plage de rotation : celle du joint s'il y en a un (les angles du joint sont de signe oppose
        // au twist du transform), sinon celle definie par angleXMin / angleXMax.
        var joint = GetComponent<ConfigurableJoint>();
        if (joint != null && joint.angularXMotion == ConfigurableJointMotion.Limited)
        {
            angleMinRotation = -joint.highAngularXLimit.limit;
            angleMaxRotation = -joint.lowAngularXLimit.limit;
        }
        else if (joint != null && joint.angularXMotion == ConfigurableJointMotion.Free)
        {
            angleMinRotation = -180f;
            angleMaxRotation = 180f;
        }
        else
        {
            angleMinRotation = Mathf.Min(angleXMin, angleXMax);
            angleMaxRotation = Mathf.Max(angleXMin, angleXMax);
        }

        if (pilotageParLaMain && grab != null)
        {
            grab.trackPosition = false;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
        }
    }

    void OnEnable()
    {
        if (grab != null) grab.selectEntered.AddListener(QuandSaisie);
    }

    void OnDisable()
    {
        if (grab != null) grab.selectEntered.RemoveListener(QuandSaisie);
    }

    void QuandSaisie(SelectEnterEventArgs args)
    {
        angleCible = AngleActuel();
        angleMainValide = MesurerAngleMain(out angleMainPrecedent);
    }

    void FixedUpdate()
    {
        if (rb == null || rb.isKinematic) return;

        bool tenue = pilotageParLaMain && grab != null && grab.isSelected;
        if (!tenue && !bloquerHorsAxe) return;

        float a;
        if (tenue)
        {
            // Variation de l'angle de la main autour de l'axe depuis le dernier pas physique
            if (MesurerAngleMain(out float angleMain))
            {
                if (angleMainValide)
                    angleCible += Mathf.DeltaAngle(angleMainPrecedent, angleMain);
                angleMainPrecedent = angleMain;
                angleMainValide = true;
            }
            else
            {
                angleMainValide = false; // main sur l'axe : on attend qu'elle s'en eloigne
            }
            angleCible = Mathf.Clamp(angleCible, angleMinRotation, angleMaxRotation);
            a = angleCible;
        }
        else
        {
            a = AngleActuel();
        }

        // Pose recalee sur l'axe, sans vitesse parasite
        Quaternion rotParent = RotationParent();
        rb.linearVelocity = Vector3.zero;
        if (tenue)
            rb.angularVelocity = Vector3.zero;
        else
            rb.angularVelocity = Vector3.Project(rb.angularVelocity, rotParent * rotationLocaleInitiale * Vector3.right);

        rb.rotation = rotParent * rotationLocaleInitiale * Quaternion.AngleAxis(a, Vector3.right);
        rb.position = Pivot();
    }

    void Update()
    {
        angle = AngleAutourDeX(RotationLocale());

        float t = Mathf.InverseLerp(angleXMin, angleXMax, angle);
        pression = t * valeurMaxPression;
    }

    Quaternion RotationParent() => parentInitial != null ? parentInitial.rotation : Quaternion.identity;

    /// <summary>Position du pivot (fixe) en coordonnees monde.</summary>
    Vector3 Pivot() => parentInitial != null ? parentInitial.TransformPoint(positionLocaleInitiale) : positionLocaleInitiale;

    /// <summary>Rotation de la vanne dans le repere de son parent d'origine (meme pendant la saisie).</summary>
    Quaternion RotationLocale() => Quaternion.Inverse(RotationParent()) * transform.rotation;

    /// <summary>Angle actuel de la vanne autour de son axe, par rapport a sa pose de depart.</summary>
    float AngleActuel()
    {
        return AngleAutourDeX(Quaternion.Inverse(rotationLocaleInitiale) * RotationLocale());
    }

    /// <summary>Angle (degres) de la main autour de l'axe de la vanne, dans le repere de la vanne au repos.</summary>
    bool MesurerAngleMain(out float angleMain)
    {
        angleMain = 0f;
        if (grab == null || !grab.isSelected || grab.interactorsSelecting.Count == 0) return false;

        var interactor = grab.interactorsSelecting[0];
        Vector3 main = interactor.GetAttachTransform(grab).position;

        Quaternion repere = RotationParent() * rotationLocaleInitiale;
        Vector3 pivot = Pivot();
        Vector3 p = Quaternion.Inverse(repere) * (main - pivot);

        // Une rotation de +theta autour de X envoie Y vers Z : l'angle dans le plan YZ croit avec le twist
        if (p.y * p.y + p.z * p.z < rayonMinMain * rayonMinMain) return false;
        angleMain = Mathf.Atan2(p.z, p.y) * Mathf.Rad2Deg;
        return true;
    }

    /// <summary>Partie "twist" d'une rotation autour de X, en degres dans [-180, 180].</summary>
    static float AngleAutourDeX(Quaternion q)
    {
        return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.x, q.w) * Mathf.Rad2Deg);
    }
}
