using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Fusionne les pieces statiques d'un decor : un seul mesh par materiau.
/// Sur Quest, ca divise le nombre de draw calls par 10 ou plus.
/// Ne prend que les objets marques "Batching Static", actifs, a un seul materiau,
/// et jamais les textes TextMeshPro. Les originaux gardent leurs colliders ; leur rendu est coupe.
/// Pour modifier le decor : Defusionner, modifier, puis Fusionner a nouveau.
/// </summary>
public static class FusionDecor
{
    const string DossierMeshes = "Assets/_Acheron/Commun/SalleCentrale_Ambiance/Meshes/";

    [MenuItem("Acheron/Decor/Fusionner la selection")]
    static void FusionnerSelection()
    {
        foreach (var g in Selection.gameObjects) Fusionner(g);
    }

    [MenuItem("Acheron/Decor/Defusionner la selection")]
    static void DefusionnerSelection()
    {
        foreach (var g in Selection.gameObjects) Defusionner(g);
    }

    public static void Defusionner(GameObject racine)
    {
        var df = racine.GetComponent<DecorFusionne>();
        if (df == null) return;
        Undo.RegisterFullObjectHierarchyUndo(racine, "Defusionner le decor");
        if (df.originaux != null)
            foreach (var r in df.originaux) if (r != null) r.enabled = true;
        if (df.fusion != null) Object.DestroyImmediate(df.fusion);
        Object.DestroyImmediate(df);
        EditorUtility.SetDirty(racine);
    }

    public static int Fusionner(GameObject racine)
    {
        Defusionner(racine);
        var groupes = new Dictionary<Material, List<CombineInstance>>();
        var originaux = new List<MeshRenderer>();
        Matrix4x4 versRacine = racine.transform.worldToLocalMatrix;

        foreach (var mr in racine.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
            if (!GameObjectUtility.AreStaticEditorFlagsSet(mr.gameObject, StaticEditorFlags.BatchingStatic)) continue;
            if (mr.GetComponent<TMP_Text>() != null) continue;
            if (mr.sharedMaterials.Length != 1 || mr.sharedMaterial == null) continue;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.subMeshCount != 1) continue;
            List<CombineInstance> liste;
            if (!groupes.TryGetValue(mr.sharedMaterial, out liste)) { liste = new List<CombineInstance>(); groupes[mr.sharedMaterial] = liste; }
            liste.Add(new CombineInstance { mesh = mf.sharedMesh, transform = versRacine * mr.transform.localToWorldMatrix });
            originaux.Add(mr);
        }
        if (originaux.Count == 0) return 0;

        Undo.RegisterFullObjectHierarchyUndo(racine, "Fusionner le decor");
        var fusion = new GameObject("_Fusion");
        fusion.transform.SetParent(racine.transform, false);
        GameObjectUtility.SetStaticEditorFlags(fusion, StaticEditorFlags.BatchingStatic);

        string chemin = DossierMeshes + "Fusion_" + racine.name + ".asset";
        AssetDatabase.DeleteAsset(chemin);
        Mesh conteneur = null;

        foreach (var kv in groupes)
        {
            int sommets = 0;
            foreach (var ci in kv.Value) sommets += ci.mesh.vertexCount;
            // le format d'index doit etre choisi AVANT la combinaison (le changer apres efface les indices)
            var m = new Mesh { name = racine.name + "_" + kv.Key.name, indexFormat = sommets < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            m.CombineMeshes(kv.Value.ToArray(), true, true, false);
            m.RecalculateBounds();
            m.UploadMeshData(false);
            if (conteneur == null) { AssetDatabase.CreateAsset(m, chemin); conteneur = m; }
            else AssetDatabase.AddObjectToAsset(m, conteneur);

            var g = new GameObject(kv.Key.name);
            g.transform.SetParent(fusion.transform, false);
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = kv.Key;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
        }
        AssetDatabase.SaveAssets();

        foreach (var r in originaux) r.enabled = false;
        var df = racine.AddComponent<DecorFusionne>();
        df.fusion = fusion;
        df.originaux = originaux.ToArray();
        EditorUtility.SetDirty(racine);
        Debug.Log("[FusionDecor] " + racine.name + " : " + originaux.Count + " pieces -> " + groupes.Count + " meshes.");
        return groupes.Count;
    }
}
