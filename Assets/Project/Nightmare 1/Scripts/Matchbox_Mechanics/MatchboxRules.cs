using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Kommt auf die Matchbox. Regelt, was die Hände wann greifen dürfen.
[RequireComponent(typeof(XRGrabInteractable))]
public class MatchboxRules : MonoBehaviour
{
    public TraySlider tray;
    public XRSimpleInteractable dispenser;

    XRGrabInteractable box;

    void Awake() => box = GetComponent<XRGrabInteractable>();

    void Start()
    {
        var trayInteractable = tray.GetComponent<XRSimpleInteractable>();

        // Schachtel: die zweite Hand kann sie nicht wegnehmen
        box.selectFilters.Add(new XRSelectFilterDelegate((hand, target) =>
            !box.isSelected || box.IsSelected(hand)));

        // Tray: nur wenn die Schachtel gehalten wird und er zu ist (oder nichts drin ist)
        trayInteractable.selectFilters.Add(new XRSelectFilterDelegate((hand, target) =>
            box.isSelected && !box.IsSelected(hand) &&
            (trayInteractable.IsSelected(hand) || !tray.IsOpen || Match.Stock <= 0)));

        // Streichholz nehmen: nur bei offenem Tray
        dispenser.selectFilters.Add(new XRSelectFilterDelegate((hand, target) =>
            box.isSelected && !box.IsSelected(hand) &&
            (dispenser.IsSelected(hand) || (tray.IsOpen && Match.Stock > 0))));

        // Schachtel losgelassen: Tray geht zu
        box.selectExited.AddListener(args => tray.Close());
    }
}