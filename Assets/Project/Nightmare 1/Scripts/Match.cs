using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable))]
public class Match : MonoBehaviour
{
    // Gesammelte Streichhölzer ("Munition" der Schachtel)
    public static int Stock;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStock() => Stock = 0;

    public Transform head;
    public GameObject flame;
    public float burnTime = 15f;
    [Header("Anzünden (höher = schwerer, außer Touch Range)")]
    public float minStrokeSpeed = 0.35f;  // m/s
    public float minStrokeLength = 0.015f;
    public float touchRange = 0.01f;      // höher = leichter
    public int minStrikes = 1;            // so viele Versuche braucht es (zufällig)
    public int maxStrikes = 3;

    [Header("Ausschütteln")]
    public float shakeSpeed = 1f;         // m/s
    public float shakeTime = 0.25f;       // s

    [Header("Verbrannter Kopf")]
    public Renderer matchRenderer;
    public Material burntMaterial;
    public int headMaterialSlot;          // Nummer des Kopf-Materials im Renderer

    [Header("Sounds (optional)")]
    public AudioClip strikeSound;         // jeder Versuch
    public AudioClip igniteSound;
    public AudioClip burnLoopSound;
    public AudioClip extinguishSound;
    public AudioClip collectSound;        // wandert ins Inventar

    AudioSource burnLoop;
    XRGrabInteractable grab;
    bool lit, burnt, hasLast, armed;
    int strikesLeft;
    Striker currentStriker;
    Transform player;
    Vector3 lastShakePosition;
    float stress, litTime;
    Vector3 lastHead;                     // relativ zur Reibefläche
    float rubbed;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        flame.SetActive(false);
        strikesLeft = Random.Range(minStrikes, maxStrikes + 1);
    }

    // Der Kopf stößt überall an, außer an Objekten mit Docht (damit er in die Laterne passt)
    void Start()
    {
        var controller = FindFirstObjectByType<CharacterController>();
        if (controller != null) player = controller.transform;

        Collider headCollider = head.GetComponent<Collider>();
        if (headCollider == null) return;

        foreach (var wick in Wick.All)
        {
            var body = wick.GetComponentInParent<Rigidbody>();
            var root = body != null ? body.transform : wick.transform.parent;
            if (root == null) continue;
            foreach (var other in root.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(headCollider, other, true);
        }
    }

    void OnEnable() => grab.selectExited.AddListener(OnRelease);
    void OnDisable() => grab.selectExited.RemoveListener(OnRelease);

    void Update()
    {
        if (lit) { LightWicks(); CheckShake(); }
        else if (!burnt && grab.isSelected)
        {
            CheckStrike();
            if (!lit) CheckFlames();   // an brennender Kerze anzünden
        }
        else { hasLast = false; armed = false; rubbed = 0f; }
    }

    void CheckStrike()
    {
        Vector3 now = head.position;

        // Die nächstgelegene Reibefläche verwenden
        Striker striker = null;
        float nearest = float.MaxValue;
        foreach (var candidate in Striker.All)
        {
            float d = Vector3.Distance(candidate.Area.ClosestPoint(now), now);
            if (d < nearest) { nearest = d; striker = candidate; }
        }
        if (striker == null) return;
        if (striker != currentStriker) { currentStriker = striker; hasLast = false; }

        bool touching = Touches(striker.Area, now, now);

        // Erst nach Abstand zur Reibefläche zählt ein neuer Versuch
        if (!armed)
        {
            armed = !touching;
            rubbed = 0f;
        }
        else if (hasLast)
        {
            Vector3 before = striker.transform.TransformPoint(lastHead);
            float distance = Vector3.Distance(before, now);

            if (distance / Time.deltaTime >= minStrokeSpeed && Touches(striker.Area, before, now))
            {
                rubbed += distance;
                if (rubbed >= minStrokeLength) Strike(striker, now);
            }
            else if (!touching) rubbed = 0f;
        }
        lastHead = striker.transform.InverseTransformPoint(now);
        hasLast = true;
    }

    // Prüft auch Zwischenpunkte, damit schnelle Bewegungen nicht übersprungen werden
    bool Touches(Collider area, Vector3 from, Vector3 to)
    {
        for (int i = 0; i <= 8; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / 8f);
            if (Vector3.Distance(area.ClosestPoint(p), p) <= touchRange) return true;
        }
        return false;
    }

    void Strike(Striker striker, Vector3 position)
    {
        armed = false;
        rubbed = 0f;
        Sfx.Play(strikeSound, position);

        if (striker.sparks != null)
        {
            striker.sparks.transform.position = position;
            striker.sparks.Emit(15);
        }

        if (--strikesLeft <= 0) Ignite();
    }

    public void Ignite()
    {
        lit = true;
        litTime = Time.time;
        stress = 0f;
        lastShakePosition = PlayerRelativeHead();
        flame.SetActive(true);
        Sfx.Play(igniteSound, head.position);
        if (burnLoop == null) burnLoop = Sfx.CreateLoop(burnLoopSound, head);
        if (burnLoop != null) burnLoop.Play();
        StartCoroutine(Burn());
    }

    IEnumerator Burn()
    {
        yield return new WaitForSeconds(burnTime);
        Extinguish();
    }

    void Extinguish()
    {
        if (lit) Sfx.Play(extinguishSound, head.position);
        if (burnLoop != null) burnLoop.Stop();
        lit = false;
        burnt = true;
        flame.SetActive(false);
        ShowBurntHead();
    }

    void ShowBurntHead()
    {
        if (matchRenderer == null || burntMaterial == null) return;

        var materials = matchRenderer.materials;
        if (headMaterialSlot < 0 || headMaterialSlot >= materials.Length) return;
        materials[headMaterialSlot] = burntMaterial;
        matchRenderer.materials = materials;
    }

    // Relativ zum Spieler, damit Laufen die Flamme nicht löscht
    Vector3 PlayerRelativeHead()
    {
        return player != null ? player.InverseTransformPoint(head.position) : head.position;
    }

    void CheckShake()
    {
        Vector3 position = PlayerRelativeHead();
        float step = Vector3.Distance(position, lastShakePosition);
        lastShakePosition = position;

        float dt = Time.deltaTime;
        if (dt <= 0f || step > 0.5f || Time.time - litTime < 0.5f) return;

        stress = step / dt > shakeSpeed ? stress + dt : Mathf.Max(0f, stress - dt * 0.3f);
        if (stress > shakeTime)
        {
            StopAllCoroutines();
            Extinguish();
        }
    }

    void CheckFlames()
    {
        foreach (var wick in Wick.All)
            if (wick.IsLit && Vector3.Distance(head.position, wick.transform.position) <= wick.igniteRadius)
            {
                Ignite();
                return;
            }
    }

    void LightWicks()
    {
        foreach (var wick in Wick.All)
            if (Vector3.Distance(head.position, wick.transform.position) <= wick.igniteRadius)
                wick.TryLight();
    }

    void OnRelease(SelectExitEventArgs args)
    {
        if (gameObject.activeInHierarchy) StartCoroutine(AfterRelease());
    }

    IEnumerator AfterRelease()
    {
        yield return null;
        if (grab.isSelected) yield break;   // nur Handwechsel

        if (!lit && !burnt)
        {
            Stock++;                        // ins Inventar
            Sfx.Play(collectSound, transform.position);
            Destroy(gameObject);
        }
        else
        {
            Extinguish();
            GetComponent<Rigidbody>().isKinematic = false;
            Destroy(gameObject, 5f);
        }
    }
}