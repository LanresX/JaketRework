namespace Jaket.Net.Types;

using HarmonyLib;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.IO;

/// <summary> Tangible entity of any plushie type. </summary>
public class Plushie : Item
{
    static GameObject trashBlack, trashWhite;
    static readonly HashSet<ObjectActivator> hookedActivators = new();

    Agent agent;
    ItemIdentifier itemId;
    AudioClip hootClip;
    float[] hootData;

    public Plushie(uint id, EntityType type) : base(id, type) { }

    #region logic

    public override Vector3 HoldRotation => new(30f, 0f, 180f);

    public override void Assign(Agent agent)
    {
        base.Assign(this.agent = agent);

        agent.Get(out itemId);
        agent.Rem("GlassesHitbox");

        if (!itemId) return;
        itemId.onPickUp ??= new();
        itemId.onPickUp.onActivate ??= new();
        itemId.onPickUp.onActivate.AddListener(() =>
        {
            if (!agent) return;
            agent.Rem("RageEffect(Clone)", true);
            agent.StopAllCoroutines();

            if (Type == EntityType.xzxADIxzx) agent.StartCoroutine(ShakeYourHead(42));
            if (Type == EntityType.Sowler   ) agent.StartCoroutine(Hoot());
        });
        agent.transform.Each(c => c.gameObject.layer = 22); // the plushie of lizard has an issue with layers
    }

    public override void Killed(Reader r, int left)
    {
        if (hootClip)
        {
            Dest(hootClip);
            hootClip = null;
        }
        base.Killed(r, left);
    }

    #endregion
    #region other

    /// <summary> Special feature of the plushie of xzxADIxzx. </summary>
    public IEnumerator ShakeYourHead(int shakes)
    {
        if (!agent) yield break;
        var head = agent.transform.Find("Model/Head");
        if (!head) yield break;

        while (shakes-- > 1 && head)
        {
            head.localEulerAngles = new(90f * Random.Range(0, 3), 90f * Random.Range(0, 3), 90f * Random.Range(0, 3));
            yield return new WaitForSeconds(.4f / shakes);
        }

        if (head) head.localEulerAngles = new(270f, Random.value < .042f ? 45f : 0f, 0f);
    }

    /// <summary> Special feature of the plushie of OwlNotSowler. </summary>
    public IEnumerator Hoot()
    {
        bool lower = false;

        yield return new WaitForSeconds(1.2f);
        while (IsOwner && itemId && itemId.pickedUp && agent)
        {
            #region sound

            int[] apogeeSample = { 00350, 01400, 02050, 02700, 03900, 05150, 06100, 06950, 08100, 09400, 09850, 11800, 14250, 15850, 17800, 19350 };
            float[] narrowness = { .036f, .008f, .020f, .016f, .032f, .010f, .006f, .016f, .006f, .008f, .001f, .010f, .004f, .010f, .012f, .032f };
            float[] levitation = { .050f, .104f, .122f, .148f, .142f, .106f, .108f, .140f, .160f, .156f, .142f, .124f, .176f, .132f, .148f, .086f };

            float baseFreq = lower ? Random.Range(360f, 380f) : Random.Range(390f, 410f);
            float overFreq = Random.Range(.0000001f, .0000003f);

            hootClip ??= AudioClip.Create("hoot", 20000, 1, 44100, false);
            hootData ??= new float[20000];

            for (int i = 0; i < 20000; i++)
            {
                float amp = 0f, dst;

                for (int j = 0; j < apogeeSample.Length; j++)
                {
                    dst = i - apogeeSample[j];
                    amp = Mathf.Max(amp, -.00001f * narrowness[j] * dst * dst + levitation[j]);
                }

                hootData[i] = Mathf.Sin(i / 20000f * Mathf.PI * (baseFreq - overFreq * (dst = i - 12000) * dst)) * amp;
            }

            hootClip.SetData(hootData, 0);
            var audioSource = agent.GetOrAddComponent<AudioSource>();
            audioSource.pitch = lower ? Random.Range(1.4f, 1.8f) : Random.Range(1.8f, 2.2f);
            audioSource.PlayOneShot(hootClip);

            #endregion
            #region break

            lower = false;

            if (Random.value < .42f)
            {
                lower = true;
                yield return new WaitForSeconds(Random.Range(.6f, .8f));
            }
            else
                yield return new WaitForSeconds(Random.Range(8f, 16f));

            #endregion
        }
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(ItemTrigger), "OnTriggerEnter")]
    [HarmonyPrefix]
    static bool Trash(ItemTrigger __instance, Collider other)
    {
        var agent = other ? other.GetComponentInParent<Agent>() : null;
        if (agent && Scene == "CreditsMuseum2" && __instance.targetType == ItemType.CustomKey1 && agent.Patron is Item i && i.IsOwner)
        {
            if (i.Type == EntityType.xzxADIxzx) Trash(__instance);
            if (i.Type == EntityType.Sowler) Trash(other);
            if (i.Type != EntityType.Sowler) i.Kill(1, w => w.Bool(true));
            return false;
        }
        return true;
    }

    static void Trash(ItemTrigger trigger)
    {
        var sortMe = ObjFind("SORT ME");
        if (!sortMe) return;

        var blackSrc = sortMe.transform.Find("OBJECT Activator Gianni world enemies/time of day changer")?.gameObject;
        var whiteSrc = sortMe.transform.Find("time of day reverser")?.gameObject;
        var music = ObjFind("Music");
        if (!blackSrc || !whiteSrc || !music) return;

        var objs = trigger?.onEvent?.toActivateObjects;
        if (objs == null || objs.Length == 0 || !objs[0]) return;

        var gif = objs[0];
        if (!gif.TryGetComponent(out RandomPitch rnd) || !gif.TryGetComponent(out ObjectActivator act)) return;

        if (!trashBlack) trashBlack = Inst(blackSrc);
        if (!trashWhite) trashWhite = Inst(whiteSrc);

        rnd.defaultPitch = .2f;
        rnd.pitchVariation = .01f;
        act.delay = 8f;

        trashBlack.SetActive(true);
        trashWhite.SetActive(false);
        music.SetActive(false);

        hookedActivators.RemoveWhere(a => !a);
        if (hookedActivators.Add(act))
        {
            act.events ??= new();
            act.events.onActivate ??= new();
            act.events.onActivate.AddListener(() =>
            {
                if (rnd)
                {
                    rnd.defaultPitch = 1f;
                    rnd.pitchVariation = .1f;
                }
                if (act) act.delay = 1f;

                if (trashBlack) trashBlack.SetActive(false);
                if (trashWhite) trashWhite.SetActive(true);
                if (music) music.SetActive(true);
            });
        }
    }

    static void Trash(Collider col)
    {
        if (!col || !NewMovement.Instance || !CameraController.Instance) return;
        var mov = NewMovement.Instance.transform;
        var cam = CameraController.Instance.transform;
        var owl = col.transform.parent?.parent;
        if (!owl) return;

        owl.position = cam.position - mov.forward * 6f - Vector3.up;
        owl.LookAt(cam);
        if (col.attachedRigidbody) col.attachedRigidbody.isKinematic = true;

        GameAssets.Sound("Voices/Gabriel/gab_Intro1d.ogg", c =>
        {
            if (!owl) return;
            var src = Component<AudioSource>(owl.gameObject, src =>
            {
                src.clip = c;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.Play();
            });
            var act = Component<ObjectActivator>(owl.gameObject, act =>
            {
                act.ActivateDelayed(5f);
                act.events = new() { onActivate = new() };
                act.events.onActivate.AddListener(() => { if (src) Dest(src); if (act) Dest(act); });
            });
        });
        GameAssets.Prefab("p/Enemies/RageEffect.prefab", p =>
        {
            if (!owl) return;
            p = Inst(p, owl);

            p.transform.localPosition = Vector3.up  * .3f;
            p.transform.localScale    = Vector3.one * .8f;

            p.GetComponentsInChildren<AudioSource>().Each(s => s.volume = .2f);
            var mr = p.GetComponentInChildren<MeshRenderer>();
            if (mr && mr.sharedMaterial) mr.material.color = new(1f, 0f, 120f);
        });
    }

    #endregion
}
