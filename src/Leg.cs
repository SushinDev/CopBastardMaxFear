using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MaxFear
{
    // The cop has no first-person legs, so borrow one: a stripped copy of an enemy's body
    // with everything but the right leg shrunk away.
    internal class Leg
    {
        private GameObject body;
        private Transform thigh, shin, foot;

        internal void Show(Camera camera, float t, bool sliding)
        {
            if (body == null && !Build()) return;
            body.SetActive(true);

            // 0-1: snap out, hold, draw back.
            float extend = t < 0.3f ? Mathf.SmoothStep(0f, 1f, t / 0.3f)
                : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.7f) / 0.3f);
            float raise = Mathf.SmoothStep(0f, 1f, t / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.2f));

            Transform view = camera.transform;
            Vector3 hip = view.position + view.TransformDirection(new Vector3(0.14f, Mathf.Lerp(-1f, sliding ? -0.3f : -0.38f, raise), 0.12f));
            Aim(thigh, shin, view.TransformDirection(Vector3.Lerp(new Vector3(0f, 0.5f, 0.7f), new Vector3(-0.1f, sliding ? 0.32f : 0.24f, 1f), extend)));
            Aim(shin, foot, view.TransformDirection(Vector3.Lerp(new Vector3(0f, -0.8f, 0.3f), new Vector3(-0.1f, sliding ? 0.36f : 0.28f, 1f), extend)));
            body.transform.position += hip - thigh.position;
        }

        internal void Hide()
        {
            if (body != null) body.SetActive(false);
        }

        private static void Aim(Transform bone, Transform child, Vector3 direction)
        {
            bone.rotation = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;
        }

        private bool Build()
        {
            var source = Resources.FindObjectsOfTypeAll<Animator>().FirstOrDefault(a => a.runtimeAnimatorController != null
                && a.runtimeAnimatorController.name.Contains("Enemy_NewAnim")
                && a.GetComponentsInChildren<Transform>(true).Any(x => x.name == "thigh.R"));
            if (source == null) { MaxFearPlugin.Log.LogWarning("No enemy body with a thigh.R bone to borrow"); return false; }

            // Cloned under an inactive parent so none of the enemy's scripts ever wake up.
            var holder = new GameObject("KickHolder");
            holder.SetActive(false);
            body = Object.Instantiate(source.gameObject, holder.transform);

            foreach (var items in body.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Items").ToArray())
                Object.DestroyImmediate(items.gameObject);
            Strip<MonoBehaviour>();
            Strip<Animator>();
            Strip<Joint>();
            Strip<Rigidbody>();
            Strip<Collider>();
            Strip<AudioSource>();
            Strip<ParticleSystemRenderer>();
            Strip<ParticleSystem>();
            Strip<MeshRenderer>();

            var bones = body.GetComponentsInChildren<Transform>(true);
            thigh = bones.First(x => x.name == "thigh.R");
            shin = bones.FirstOrDefault(x => x.name == "shin.R");
            foot = bones.FirstOrDefault(x => x.name == "foot.R");
            if (shin == null || foot == null)
            {
                MaxFearPlugin.Log.LogWarning("Leg bones missing under " + source.name + ": " + string.Join(",", bones.Select(x => x.name).ToArray()));
                Object.Destroy(holder);
                body = null;
                return false;
            }

            // Shrink every branch that does not lead to the right leg.
            for (var bone = thigh; bone != body.transform; bone = bone.parent)
                foreach (Transform other in bone.parent)
                    if (other != bone && other.GetComponent<SkinnedMeshRenderer>() == null)
                        other.localScale = Vector3.one * 0.001f;

            foreach (var mesh in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                mesh.gameObject.layer = 0;
                mesh.updateWhenOffscreen = true;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
            }

            body.SetActive(false);
            body.transform.SetParent(null, true);
            Object.Destroy(holder);
            MaxFearPlugin.Log.LogInfo("Kick leg borrowed from " + source.name);
            return true;
        }

        private void Strip<T>() where T : Component
        {
            foreach (var component in body.GetComponentsInChildren<T>(true).Reverse())
                if (component != null) Object.DestroyImmediate(component);
        }
    }
}
