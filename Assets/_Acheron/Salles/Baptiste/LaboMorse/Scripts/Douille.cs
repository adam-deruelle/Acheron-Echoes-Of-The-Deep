using System.Collections.Generic;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Douille éjectée (vide après un tir, ou cartouche pleine quand on arme avec une balle
    /// déjà chambrée). Objet physique qui rebondit et tinte au sol, puis disparaît.
    /// </summary>
    public class Douille : MonoBehaviour
    {
        private const int MaxDouilles = 30;
        private static readonly Queue<GameObject> existantes = new Queue<GameObject>();

        private int rebonds;
        private float derniereFrappe;

        public static GameObject Creer(bool pleine, Vector3 position, Quaternion rotation, Vector3 vitesse, Vector3 rotationVitesse,
                                       Material laiton, Material ogive)
        {
            while (existantes.Count >= MaxDouilles)
            {
                GameObject vieille = existantes.Dequeue();
                if (vieille != null) Destroy(vieille);
            }

            float longueur = pleine ? 0.029f : 0.019f;
            GameObject go = new GameObject(pleine ? "Cartouche_9mm" : "Douille_9mm");
            go.transform.SetPositionAndRotation(position, rotation);

            GameObject etui = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(etui.GetComponent<Collider>());
            etui.name = "Etui";
            etui.transform.SetParent(go.transform, false);
            etui.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            etui.transform.localPosition = new Vector3(0f, 0f, pleine ? -0.005f : 0f);
            etui.transform.localScale = new Vector3(0.0099f, 0.0095f, 0.0099f);
            etui.GetComponent<Renderer>().sharedMaterial = laiton;

            if (pleine)
            {
                GameObject bout = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(bout.GetComponent<Collider>());
                bout.name = "Ogive";
                bout.transform.SetParent(go.transform, false);
                bout.transform.localPosition = new Vector3(0f, 0f, 0.0065f);
                bout.transform.localScale = new Vector3(0.0088f, 0.0088f, 0.013f);
                bout.GetComponent<Renderer>().sharedMaterial = ogive;
            }

            CapsuleCollider col = go.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.005f;
            col.height = longueur;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = pleine ? 0.012f : 0.006f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = vitesse;
            rb.angularVelocity = rotationVitesse;

            go.AddComponent<Douille>();
            existantes.Enqueue(go);
            Destroy(go, 45f);
            return go;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (rebonds >= 5 || Time.time - derniereFrappe < 0.06f) return;
            float force = collision.relativeVelocity.magnitude;
            if (force < 0.35f) return;
            rebonds++;
            derniereFrappe = Time.time;
            SonsArme.JouerA(SonsArme.Douille(), transform.position, Mathf.Clamp01(force / 3f) * 0.55f, 0.15f);
        }
    }
}
