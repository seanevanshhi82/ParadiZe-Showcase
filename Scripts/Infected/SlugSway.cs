using System.Collections.Generic;
using UnityEngine;

// Procedural idle for the rigged Slug (no animation clips needed): every bone chain that hangs off the body
// (Sean's 2 arms + 3 tentacles) ripples with a wave that travels down the chain. Short chains (arms) move less.
// Put it on the Slug's root object. Body bones listed in bodyBones stay still.
public class SlugSway : MonoBehaviour
{
    public string rootBone = "Bone";
    public string[] bodyBones = { "Bone.001", "Bone.002" };
    [Tooltip("degrees at the tip of a long chain (tentacle)")] public float tentacleAmount = 14f;
    [Tooltip("degrees for short chains (arms, 2-3 bones)")] public float armAmount = 5f;
    public float speed = 0.45f;          // waves per second
    public float lag = 0.6f;             // phase delay per bone down the chain (radians)
    public int shortChain = 3;           // chains with this many bones or fewer count as arms

    class Link { public Transform t; public Quaternion rest; public float k; public Vector3 axis; public float phase; }
    readonly List<Link> links = new List<Link>();

    void Awake()
    {
        var root = Find(transform, rootBone);
        if (!root) { Debug.LogWarning("[SlugSway] no bone named " + rootBone); enabled = false; return; }
        var body = new HashSet<string>(bodyBones);
        int chainNo = 0;
        foreach (var start in ChainStarts(root, body))
        {
            var chain = new List<Transform>();
            for (var t = start; t; t = t.childCount > 0 ? t.GetChild(0) : null) chain.Add(t);
            bool arm = chain.Count <= shortChain;
            float amt = arm ? armAmount : tentacleAmount;
            var rnd = new System.Random(17 + chainNo);
            var axis = new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f).normalized;
            if (axis == Vector3.zero) axis = Vector3.right;
            float basePhase = chainNo * 1.7f;
            for (int i = 0; i < chain.Count; i++)
                links.Add(new Link { t = chain[i], rest = chain[i].localRotation, axis = axis,
                    k = amt * (i + 1f) / chain.Count / Mathf.Max(1, chain.Count) * 1.6f, phase = basePhase - i * lag });
            chainNo++;
        }
    }

    // first bones of the limb/tentacle chains: children of the root or of body bones that aren't body bones
    static IEnumerable<Transform> ChainStarts(Transform root, HashSet<string> body)
    {
        var stack = new Stack<Transform>(); stack.Push(root);
        while (stack.Count > 0)
        {
            var b = stack.Pop();
            foreach (Transform c in b)
            {
                if (body.Contains(c.name)) stack.Push(c);
                else if (c.name.StartsWith("Bone")) yield return c;
            }
        }
    }

    static Transform Find(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { var r = Find(c, n); if (r) return r; }
        return null;
    }

    void LateUpdate()
    {
        float w = Time.time * speed * Mathf.PI * 2f;
        foreach (var l in links)
        {
            float a = Mathf.Sin(w + l.phase) * l.k + Mathf.Sin(w * 0.37f + l.phase * 1.3f) * l.k * 0.35f;
            l.t.localRotation = l.rest * Quaternion.AngleAxis(a, l.axis);
        }
    }
}
