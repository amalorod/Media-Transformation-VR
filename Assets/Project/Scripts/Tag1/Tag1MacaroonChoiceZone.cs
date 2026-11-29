using System.Collections.Generic;
using UnityEngine;

public sealed class Tag1MacaroonChoiceZone : MonoBehaviour
{
    public enum ZoneKind { Eat, Burn, Hide }

    private static readonly List<Tag1MacaroonChoiceZone> Registry = new List<Tag1MacaroonChoiceZone>();

    [SerializeField] private ZoneKind kind;
    private readonly Dictionary<Tag1MacaroonChoiceItem, HashSet<EntityId>> overlappingColliders =
        new Dictionary<Tag1MacaroonChoiceItem, HashSet<EntityId>>();

    private void OnEnable()
    {
        if (!Registry.Contains(this)) Registry.Add(this);
    }

    private void OnDisable()
    {
        Registry.Remove(this);
        overlappingColliders.Clear();
    }

    private void OnTriggerEnter(Collider other)
    {
        TrackHeldMacaroon(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TrackHeldMacaroon(other);
    }

    private void TrackHeldMacaroon(Collider other)
    {
        if (!isActiveAndEnabled)
            return;

        Tag1MacaroonChoiceItem macaroon = other.GetComponentInParent<Tag1MacaroonChoiceItem>();
        if (macaroon == null || !macaroon.IsHeld)
            return;

        if (!overlappingColliders.TryGetValue(macaroon, out HashSet<EntityId> colliders))
        {
            colliders = new HashSet<EntityId>();
            overlappingColliders.Add(macaroon, colliders);
        }

        bool firstContact = colliders.Add(other.GetEntityId()) && colliders.Count == 1;
        if (firstContact)
        {
            string action = kind == ZoneKind.Eat ? "EAT" : kind == ZoneKind.Burn ? "BURN" : "HIDE";
            Debug.Log("MACAROON ZONE DETECTED: " + action, this);
        }

        if (kind == ZoneKind.Eat)
        {
            // A first callback can arrive before the choice step is active. Keep
            // trying on TriggerStay while held; CompleteChoice remains one-shot.
            macaroon.CompleteChoice(MacaroonChoice.Eat, "tag1.macaroons.eat");
            return;
        }

        if (!firstContact)
            return;

        if (kind == ZoneKind.Hide)
            macaroon.CompleteChoice(MacaroonChoice.Hide, "tag1.macaroons.hide", transform.Find("HideAnchor"));
        else if (kind == ZoneKind.Burn)
            macaroon.CompleteChoice(MacaroonChoice.Burn, "tag1.macaroons.burn");
    }

    private void OnTriggerExit(Collider other)
    {
        Tag1MacaroonChoiceItem macaroon = other.GetComponentInParent<Tag1MacaroonChoiceItem>();
        if (macaroon == null || !overlappingColliders.TryGetValue(macaroon, out HashSet<EntityId> colliders))
            return;

        colliders.Remove(other.GetEntityId());
        if (colliders.Count == 0)
            overlappingColliders.Remove(macaroon);
    }

    // These compatibility methods remain for the existing item and state scripts.
    internal bool TryGetReleaseOverlap(Tag1MacaroonChoiceItem candidate, out float penetrationDepth)
    {
        penetrationDepth = 0f;
        return false;
    }

    internal bool IsOverlappingMacaroons(Tag1MacaroonChoiceItem candidate) => false;

    internal static IEnumerable<Tag1MacaroonChoiceZone> GetRegisteredZones() => Registry;

    public static void DisableAll()
    {
        Tag1MacaroonChoiceZone[] zones = Registry.ToArray();
        foreach (Tag1MacaroonChoiceZone zone in zones)
        {
            if (zone == null)
                continue;

            string zoneName = zone.gameObject.name;
            if (zoneName != "Tag1_MacaroonEatZone" &&
                zoneName != "Tag1_MacaroonBurnZone" &&
                zoneName != "Tag1_MacaroonHideZone")
                continue;

            Collider zoneCollider = zone.GetComponent<Collider>();
            if (zoneCollider != null)
                zoneCollider.enabled = false;
            zone.enabled = false;
        }

        SetMarkerInactive("Tag1_MacaroonEatZone_Marker");
        SetMarkerInactive("Tag1_MacaroonBurnZone_Marker");
        SetMarkerInactive("Tag1_MacaroonHideZone_Marker");
    }

    private static void SetMarkerInactive(string markerName)
    {
        GameObject marker = GameObject.Find(markerName);
        if (marker != null)
            marker.SetActive(false);
    }

    public static MacaroonChoice ToChoice(ZoneKind value)
    {
        switch (value)
        {
            case ZoneKind.Eat: return MacaroonChoice.Eat;
            case ZoneKind.Burn: return MacaroonChoice.Burn;
            case ZoneKind.Hide: return MacaroonChoice.Hide;
            default: return MacaroonChoice.None;
        }
    }
}
