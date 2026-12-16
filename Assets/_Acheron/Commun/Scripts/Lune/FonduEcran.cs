using System.Collections;
using UnityEngine;

/// <summary>
/// Fondu au noir compatible VR : une petite sphere vue de l'interieur, collee a la camera du joueur
/// (un fondu "ecran" classique ne marche pas en VR, chaque oeil a sa propre image).
/// Materiau attendu : shader "Acheron/Fondu" (propriete _Couleur).
/// </summary>
public class FonduEcran : MonoBehaviour
{
    Material materiau;
    Renderer rendu;
    float alpha;

    public float Alpha { get { return alpha; } }

    /// <summary>Renvoie le fondu de cette camera (le cree s'il n'existe pas).</summary>
    public static FonduEcran Sur(Camera cam, Material modele)
    {
        if (cam == null || modele == null) return null;
        var existant = cam.GetComponentInChildren<FonduEcran>(true);
        if (existant != null) return existant;

        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = "Fondu_Ecran";
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(cam.transform, false);
        g.transform.localScale = Vector3.one * 0.3f;   // rayon 15 cm : au-dela du plan proche

        var f = g.AddComponent<FonduEcran>();
        f.rendu = g.GetComponent<Renderer>();
        f.rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        f.rendu.receiveShadows = false;
        f.materiau = new Material(modele);
        f.rendu.sharedMaterial = f.materiau;
        f.Regler(0f);
        return f;
    }

    /// <summary>Camera de la tete du joueur (XR Origin), sinon Camera.main.</summary>
    public static Camera CameraJoueur()
    {
        var origine = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origine != null && origine.Camera != null) return origine.Camera;
        return Camera.main;
    }

    public void Regler(float a)
    {
        alpha = Mathf.Clamp01(a);
        var c = materiau.GetColor("_Couleur");
        c.a = alpha;
        materiau.SetColor("_Couleur", c);
        rendu.enabled = alpha > 0.001f;
    }

    public IEnumerator Fondu(float vers, float duree)
    {
        float depart = alpha;
        // pas de temps borne : la premiere image apres un chargement peut durer plus d'une seconde
        for (float t = 0f; t < duree; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            Regler(Mathf.Lerp(depart, vers, Mathf.SmoothStep(0f, 1f, t / duree)));
            yield return null;
        }
        Regler(vers);
    }

    void OnDestroy()
    {
        if (materiau != null) Destroy(materiau);
    }
}
