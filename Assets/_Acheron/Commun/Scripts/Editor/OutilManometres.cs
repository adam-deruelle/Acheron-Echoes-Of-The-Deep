using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Outils editeur pour remplacer les anciens manometres (modele simple_manometr.glb + GestionValeurManometre)
/// par le ManometreProcedural, dans la scene ouverte uniquement (les prefabs communs ne sont pas modifies :
/// les changements sont enregistres comme overrides dans la scene).
/// </summary>
public static class OutilManometres
{
    const string CHEMIN_PREFAB = "Assets/_Acheron/Commun/Prefabs/ManometreProcedural.prefab";
    const string NOM_NOUVEAU = "Manometre (procedural)";

    [MenuItem("Acheron/Manometres/Remplacer les anciens manometres de la scene")]
    static void RemplacerDansScene()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CHEMIN_PREFAB);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("Manometres", "Prefab introuvable : " + CHEMIN_PREFAB, "OK");
            return;
        }

        var anciens = Object.FindObjectsByType<GestionValeurManometre>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int groupe = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remplacer les manometres");
        int nb = 0;

        foreach (var ancien in anciens)
        {
            Transform racine = RacineAncien(ancien.transform);
            if (!racine.gameObject.activeSelf) continue; // deja remplace

            if (!CalculerPlacement(racine, ancien, out Vector3 centre, out Vector3 face, out float rayon))
            {
                Debug.LogWarning("[Manometres] Impossible de mesurer " + racine.name + ", ignore.", racine);
                continue;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, racine.parent);
            Undo.RegisterCreatedObjectUndo(go, "Nouveau manometre");
            go.name = NOM_NOUVEAU;

            Vector3 haut = Vector3.ProjectOnPlane(Vector3.up, face);
            if (haut.sqrMagnitude < 0.01f) haut = Vector3.ProjectOnPlane(racine.up, face);
            if (haut.sqrMagnitude < 0.01f) haut = Vector3.ProjectOnPlane(Vector3.forward, face);

            go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-face, haut.normalized));
            float echelleMonde = 2f * rayon / 1.1f; // le boitier fait 1.1 unite de diametre
            float echelleParent = go.transform.parent != null ? go.transform.parent.lossyScale.x : 1f;
            go.transform.localScale = Vector3.one * (echelleMonde / Mathf.Max(1e-6f, Mathf.Abs(echelleParent)));

            var mano = go.GetComponent<ManometreProcedural>();
            if (ancien.objetVanne != null) mano.vanne = ancien.objetVanne.GetComponent<GestionVannes>();
            EditorUtility.SetDirty(mano);
            PrefabUtility.RecordPrefabInstancePropertyModifications(mano);
            mano.Reconstruire();

            Undo.RecordObject(racine.gameObject, "Desactiver ancien manometre");
            racine.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(racine.gameObject);

            Debug.Log($"[Manometres] {racine.name} ({CheminComplet(racine)}) remplace. Vanne : " +
                      (mano.vanne != null ? mano.vanne.name + " (max " + mano.vanne.valeurMaxPression + " bar)" : "aucune"), go);
            nb++;
        }

        Undo.CollapseUndoOperations(groupe);
        EditorSceneManager.MarkAllScenesDirty();
        EditorUtility.DisplayDialog("Manometres",
            nb + " manometre(s) remplace(s).\n\nVerifie leur orientation ; si un cadran regarde le mur, " +
            "selectionne-le puis Acheron > Manometres > Retourner le manometre selectionne.\n\nPense a sauvegarder la scene (Ctrl+S).", "OK");
    }

    [MenuItem("Acheron/Manometres/Retourner le manometre selectionne")]
    static void Retourner()
    {
        foreach (var go in Selection.gameObjects)
        {
            var mano = go.GetComponentInParent<ManometreProcedural>();
            if (mano == null) continue;
            Undo.RecordObject(mano.transform, "Retourner manometre");
            mano.transform.Rotate(0f, 180f, 0f, Space.Self);
        }
    }

    [MenuItem("Acheron/Manometres/Retourner le manometre selectionne", true)]
    static bool RetournerValide() => Selection.activeGameObject != null &&
                                     Selection.activeGameObject.GetComponentInParent<ManometreProcedural>() != null;

    // ------------------------------------------------------------------

    static Transform RacineAncien(Transform t)
    {
        var racinePrefab = PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject);
        if (racinePrefab != null && racinePrefab.GetComponent<GestionVannes>() == null &&
            racinePrefab.GetComponentInChildren<GestionVannes>(true) == null)
            return racinePrefab.transform;

        for (Transform p = t; p != null; p = p.parent)
            if (p.name.StartsWith("Manometre")) return p;
        return t.parent != null ? t.parent : t;
    }

    /// <summary>
    /// Mesure l'ancien modele : le plus gros mesh (le boitier cylindrique) donne le centre, le rayon et l'axe ;
    /// la vitre / l'aiguille indiquent de quel cote se trouve le cadran.
    /// </summary>
    static bool CalculerPlacement(Transform racine, GestionValeurManometre ancien,
                                  out Vector3 centre, out Vector3 face, out float rayon)
    {
        centre = face = Vector3.zero; rayon = 0f;
        MeshFilter boitier = null; float meilleur = 0f;
        foreach (var mf in racine.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Vector3 taille = Vector3.Scale(mf.sharedMesh.bounds.size, Abs(mf.transform.lossyScale));
            float vol = taille.x * taille.y * taille.z;
            if (vol > meilleur) { meilleur = vol; boitier = mf; }
        }
        if (boitier == null) return false;

        Transform t = boitier.transform;
        Bounds lb = boitier.sharedMesh.bounds;
        Vector3 tm = Vector3.Scale(lb.size, Abs(t.lossyScale));
        int axe = tm.x <= tm.y && tm.x <= tm.z ? 0 : (tm.y <= tm.z ? 1 : 2);
        Vector3 axeLocal = axe == 0 ? Vector3.right : (axe == 1 ? Vector3.up : Vector3.forward);
        Vector3 axeMonde = t.TransformDirection(axeLocal).normalized;
        float epaisseur = tm[axe];
        rayon = 0.25f * (tm.x + tm.y + tm.z - epaisseur);
        Vector3 c = t.TransformPoint(lb.center);

        // Cote du cadran : la vitre et l'aiguille sont devant le fond du boitier
        float s = 0f;
        foreach (var r in racine.GetComponentsInChildren<Renderer>(true))
        {
            if (r.transform == t) continue;
            string n = r.name.ToLowerInvariant();
            bool aiguille = r.transform.IsChildOf(ancien.transform);
            if (aiguille || n.Contains("glass") || n.Contains("verre") || n.Contains("vitre"))
                s += Vector3.Dot(r.bounds.center - c, axeMonde);
        }
        face = s >= 0f ? axeMonde : -axeMonde;
        centre = c + face * (epaisseur * 0.5f);
        return rayon > 0f;
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    static string CheminComplet(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}
