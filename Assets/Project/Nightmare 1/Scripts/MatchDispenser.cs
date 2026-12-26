using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Unsichtbarer Greifbereich im Tray. Gibt der Hand ein neues Streichholz.
[RequireComponent(typeof(XRSimpleInteractable))]
public class MatchDispenser : MonoBehaviour
{
    public Match matchPrefab;
    public XRGrabInteractable matchbox;
    public TraySlider tray;
    [Tooltip("Easy Mode: Streichholz brennt schon beim Rausnehmen")]
    public bool easyMode;

    public AudioClip takeSound;           // optional

    XRSimpleInteractable interactable;

    void Awake() => interactable = GetComponent<XRSimpleInteractable>();
    void OnEnable() => interactable.selectEntered.AddListener(OnGrab);
    void OnDisable() => interactable.selectEntered.RemoveListener(OnGrab);

    void OnGrab(SelectEnterEventArgs args) => StartCoroutine(GiveMatch(args));

    IEnumerator GiveMatch(SelectEnterEventArgs args)
    {
        var hand = args.interactorObject;
        yield return null;

        if (!matchbox.isSelected || !tray.IsOpen || Match.Stock <= 0) yield break;
        if (!interactable.IsSelected(hand)) yield break;

        var manager = interactable.interactionManager;
        var attach = hand.GetAttachTransform(interactable);
        Match match = Instantiate(matchPrefab, attach.position, attach.rotation);
        Match.Stock--;
        Sfx.Play(takeSound, attach.position);

        manager.SelectExit(hand, interactable);
        manager.SelectEnter(hand, match.GetComponent<XRGrabInteractable>());
        tray.Close();
        if (easyMode) match.Ignite();
    }
}