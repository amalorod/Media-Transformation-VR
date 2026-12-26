using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Kommt auf das leere Wurzelobjekt der Puppe (Pivot am Boden)
public class PlushGame : MonoBehaviour
{
    enum State { Waiting, Intro, Hidden, Running, Peeking, Fleeing, SittingDown, OnX, Warning, Behind, Jumpscare, Won }

    [Header("Laterne")]
    public Wick lanternWick;
    public LanternLever lever;
    public Light spotLight;

    [Header("Szene")]
    public BoxCollider startArea;          // Trigger am Flureingang
    public Transform xPoint;               // das X auf dem Boden
    public PlushRoom[] rooms;

    [Header("Puppe")]
    public Animator animator;              // optional
    public float height = 1f;
    public float runSpeed = 2.5f;

    [Header("Verhalten (Sekunden)")]
    public Vector2 hideTime = new Vector2(1.5f, 4f);
    public float peekDuration = 2.5f;
    [Range(0f, 1f)] public float peekChance = 0.3f;
    [Range(0f, 1f)] public float xChance = 0.35f;
    public float earliestX = 40f;          // Mindestspielzeit: vorher nie aufs X
    public float sitDownTime = 1f;         // Licht in dieser Zeit = zu früh
    public Vector2 xWindow = new Vector2(3f, 6f);

    [Header("Zu viel Licht")]
    public Vector2 overshineLimit = new Vector2(3f, 5f);
    public float cooldownRate = 1f;        // wie schnell sich die Anzeige bei Blende zu leert
    public float reactionTime = 1.5f;

    [Header("Zu lange dunkel")]
    public Vector2 darkLimit = new Vector2(8f, 20f);
    public float warningTime = 2.5f;       // so lange steht er vor dem Angriff auf dem X

    [Header("Schonung bei ausgegangener Kerze")]
    [Range(0.1f, 1f)] public float candleOutDarkRate = 0.5f;  // Dunkel-Timer läuft langsamer
    public float relightBonus = 4f;        // zusätzliche Sekunden auf dem X

    [Header("Seitenwechsel")]
    [Range(0f, 1f)] public float crossChance = 0.65f;

    [Header("Game Over / Sieg")]
    public GameObject gameOverScreen;      // optional
    public GameObject winScreen;           // optional
    public InputActionReference restartButton;
    public float autoRestartAfter = 8f;
    public float jumpscareDistance = 0.6f;
    public float jumpscareHeightOffset = 0f;
    public UnityEvent onWin;

    [Header("Sounds (optional)")]
    public MoveSound footsteps;
    public AudioClip startSound;
    public AudioClip runCue;
    public AudioClip peekCue;
    public AudioClip sitOnXCue;            // wichtig: daran hört man, dass er auf dem X sitzt
    public AudioClip behindCue;
    public AudioClip blowSound;
    public AudioClip darkWarning;
    public AudioClip jumpscareSound;
    public AudioClip winSound;

    public bool logStates = true;

    static int stockAtStart = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => stockAtStart = -1;

    State state = State.Waiting;
    Coroutine routine;
    PlushRoom room;
    Renderer[] renderers;
    Transform head;
    float heat, heatLimit, dark, darkMax, openTime, startedAt;
    bool warned, moved;
    float nextReport;

    void Awake()
    {
        if (stockAtStart < 0) stockAtStart = Match.Stock;
        renderers = GetComponentsInChildren<Renderer>();
    }

    void Start()
    {
        head = Camera.main.transform;
        if (gameOverScreen != null) gameOverScreen.SetActive(false);
        if (winScreen != null) winScreen.SetActive(false);
        NewHeatLimit();
        NewDarkLimit();
        Anim("Sit");
    }

    bool LightOpen => lanternWick.IsLit && !lever.IsClosed && spotLight.isActiveAndEnabled;

    void Update()
    {
        footsteps.Tick(moved, transform);
        moved = false;

        if (state == State.Jumpscare || state == State.Won || state == State.Intro) return;

        if (state == State.Waiting)
        {
            Vector3 p = head.position;
            bool inside = Vector3.Distance(startArea.ClosestPoint(p), p) < 0.01f;
            if (inside && PuppetIsLit()) Begin();
            else if (logStates && Time.time >= nextReport)
            {
                nextReport = Time.time + 1f;
                Debug.Log("Start wartet: " + (inside ? WhyNotLit() : "Kopf ist nicht in der Start Area"));
            }
            return;
        }

        if (state == State.Behind) return;

        bool lit = state != State.Hidden && PuppetIsLit();

        if (lit && (state == State.OnX || state == State.Warning)) { Win(); return; }
        if (lit && (state == State.Running || state == State.Peeking ||
                    state == State.SittingDown))
        {
            NewDarkLimit();
            Switch(FleeAndHide());
            return;
        }

        // Auf dem X zählt nur noch sein eigenes Zeitfenster
        if (state == State.OnX || state == State.SittingDown || state == State.Warning) return;

        UpdateTimers();
    }

    void UpdateTimers()
    {
        float dt = Time.deltaTime;

        if (LightOpen)
        {
            heat += dt;
            openTime += dt;
            if (openTime > 0.5f && dark > 0f) NewDarkLimit();   // kurzes Aufblitzen reicht nicht
            if (heat >= heatLimit) Switch(Behind());
        }
        else
        {
            openTime = 0f;
            heat = Mathf.Max(0f, heat - dt * cooldownRate);
            dark += dt * (lanternWick.IsLit ? 1f : candleOutDarkRate);

            if (!warned && dark > darkMax * 0.6f)
            {
                warned = true;
                Sfx.Play(darkWarning, transform.position);
            }
            if (dark >= darkMax)
            {
                NewDarkLimit();
                bool inRoom = state == State.Hidden || state == State.Peeking;
                // Vor der Mindestzeit kommt er nur näher
                if (Time.time - startedAt < earliestX) Switch(Sneak(inRoom));
                else Switch(Charge(inRoom));
            }
        }
    }

    void NewHeatLimit()
    {
        heat = 0f;
        heatLimit = Random.Range(overshineLimit.x, overshineLimit.y);
    }

    void NewDarkLimit()
    {
        dark = 0f;
        warned = false;
        darkMax = Random.Range(darkLimit.x, darkLimit.y);
    }

    void Begin()
    {
        startedAt = Time.time;
        NewHeatLimit();
        NewDarkLimit();
        SetState(State.Intro);
        Switch(Intro());
    }

    IEnumerator Intro()
    {
        Sfx.Play(startSound, transform.position);
        Anim("Fall");
        yield return new WaitForSeconds(1.5f);
        yield return FleeAndHide();
    }

    IEnumerator FleeAndHide()
    {
        yield return Flee();
        yield return HideLoop();
    }

    // In den nächstgelegenen Raum
    IEnumerator Flee()
    {
        SetState(State.Fleeing);
        room = NearestRoom(transform.position);
        Sfx.Play(runCue, transform.position);
        Anim("Run");
        yield return MoveTo(room.doorPoint.position, runSpeed * 1.3f);
        yield return MoveTo(room.hidePoint.position, runSpeed);
    }

    // Verstecken, etwas tun, wieder verstecken
    IEnumerator HideLoop()
    {
        while (true) yield return HideOnce();
    }

    IEnumerator HideOnce()
    {
        SetState(State.Hidden);
        SetVisible(false);
        Anim("Idle");

        float wait = Random.Range(hideTime.x, hideTime.y);
        if (!LightOpen) wait *= 0.6f;     // im Dunkeln ist er mutiger
        yield return new WaitForSeconds(wait);

        SetVisible(true);
        bool mayUseX = Time.time - startedAt > earliestX && lanternWick.IsLit;

        if (mayUseX && Random.value < xChance) yield return GoToX();
        else if (Random.value < peekChance) yield return Peek();
        else yield return RunToRoom();
    }

    IEnumerator Peek()
    {
        transform.position = room.peekPoint.position;
        transform.rotation = room.peekPoint.rotation;
        SetState(State.Peeking);
        Sfx.Play(peekCue, transform.position);
        Anim("Peek");
        yield return new WaitForSeconds(peekDuration);
        transform.position = room.hidePoint.position;
    }

    IEnumerator RunToRoom()
    {
        PlushRoom target = PickRoom();
        SetState(State.Running);
        Sfx.Play(runCue, transform.position);
        Anim("Run");
        yield return MoveTo(room.doorPoint.position, runSpeed);
        yield return MoveTo(target.doorPoint.position, runSpeed);
        yield return MoveTo(target.hidePoint.position, runSpeed);
        room = target;
    }

    // Wechselt oft die Flurseite, im Dunkeln bevorzugt er Räume näher am X
    PlushRoom PickRoom()
    {
        bool cross = Random.value < crossChance;
        var options = new List<PlushRoom>();
        foreach (var r in rooms)
            if (r != room && (Side(r) != Side(room)) == cross) options.Add(r);

        if (options.Count == 0)
            foreach (var r in rooms)
                if (r != room) options.Add(r);
        if (options.Count == 0) return room;

        if (!LightOpen)
        {
            var closer = options.FindAll(r => DistanceToX(r) < DistanceToX(room));
            if (closer.Count > 0) options = closer;
        }
        return options[Random.Range(0, options.Count)];
    }

    // Links oder rechts vom X (das X muss dafür etwa in der Flurmitte liegen)
    bool Side(PlushRoom r) => Vector3.Dot(r.doorPoint.position - xPoint.position, xPoint.right) > 0f;

    float DistanceToX(PlushRoom r) => Vector3.Distance(r.doorPoint.position, xPoint.position);

    IEnumerator GoToX()
    {
        SetState(State.Running);
        Sfx.Play(runCue, transform.position);
        Anim("Run");
        yield return MoveTo(room.doorPoint.position, runSpeed);
        yield return MoveTo(xPoint.position, runSpeed);

        transform.rotation = xPoint.rotation;
        SetState(State.SittingDown);
        Sfx.Play(sitOnXCue, transform.position);
        Anim("SitX");
        yield return new WaitForSeconds(sitDownTime);

        SetState(State.OnX);
        yield return new WaitForSeconds(Random.Range(xWindow.x, xWindow.y));
        Jumpscare();      // zu spät
    }

    // Zu lange dunkel, aber noch zu früh für das X: in den Raum am nächsten zum X
    IEnumerator Sneak(bool inRoom)
    {
        PlushRoom target = room;
        float best = float.MaxValue;
        foreach (var r in rooms)
            if (r != room && DistanceToX(r) < best) { best = DistanceToX(r); target = r; }

        SetState(State.Running);
        SetVisible(true);
        Sfx.Play(runCue, transform.position);
        Anim("Run");
        if (inRoom) yield return MoveTo(room.doorPoint.position, runSpeed);
        yield return MoveTo(target.doorPoint.position, runSpeed);
        yield return MoveTo(target.hidePoint.position, runSpeed);
        room = target;
        yield return HideLoop();
    }

    // Zu lange dunkel: aufs X, kurz stehen bleiben, dann Angriff
    IEnumerator Charge(bool inRoom)
    {
        SetState(State.Running);
        SetVisible(true);
        Sfx.Play(runCue, transform.position);
        Anim("Run");
        if (inRoom) yield return MoveTo(room.doorPoint.position, runSpeed);
        yield return MoveTo(xPoint.position, runSpeed);

        transform.rotation = xPoint.rotation;
        SetState(State.SittingDown);       // Licht jetzt = zu früh
        Sfx.Play(sitOnXCue, transform.position);
        Anim("SitX");
        yield return new WaitForSeconds(sitDownTime);

        SetState(State.Warning);           // Licht jetzt = gewonnen
        yield return new WaitForSeconds(warningTime + (lanternWick.IsLit ? 0f : relightBonus));
        Jumpscare();
    }

    IEnumerator Behind()
    {
        SetState(State.Behind);
        SetVisible(true);

        Vector3 back = -Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        Vector3 position = head.position + back * 0.8f;
        position.y = xPoint.position.y;
        transform.position = position;
        Face(head.position);
        Sfx.Play(behindCue, position);
        Anim("Idle");

        yield return new WaitForSeconds(reactionTime);

        if (LightOpen)
        {
            Anim("Blow");
            Sfx.Play(blowSound, head.position - head.forward * 0.3f);
            yield return new WaitForSeconds(0.4f);
            lanternWick.Extinguish();
            yield return new WaitForSeconds(0.6f);
        }

        NewHeatLimit();
        NewDarkLimit();
        room = rooms[Random.Range(0, rooms.Length)];
        transform.position = room.hidePoint.position;
        yield return HideLoop();
    }

    void Jumpscare()
    {
        if (state == State.Jumpscare || state == State.Won) return;
        SetState(State.Jumpscare);
        Switch(JumpscareRoutine());
    }

    IEnumerator JumpscareRoutine()
    {
        SetVisible(true);
        Anim("Run");

        // Erst auf den Spieler zurennen ...
        float timeout = 3f;
        while (timeout > 0f && Flat(head.position - transform.position).magnitude > 1.2f)
        {
            Vector3 target = head.position;
            target.y = transform.position.y;
            Step(target, runSpeed * 2f);
            timeout -= Time.deltaTime;
            yield return null;
        }

        // ... dann direkt ins Gesicht
        Anim("Jumpscare");
        Sfx.Play(jumpscareSound, head.position);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            Vector3 forward = Flat(head.forward).normalized;
            transform.position = head.position + forward * jumpscareDistance
                                 + Vector3.up * (jumpscareHeightOffset - height * 0.8f);
            Face(head.position);
            yield return null;
        }

        SetVisible(false);
        if (gameOverScreen != null) gameOverScreen.SetActive(true);
        yield return WaitForRestart();
    }

    IEnumerator WaitForRestart()
    {
        if (restartButton != null) restartButton.action.Enable();
        yield return new WaitForSeconds(1f);

        for (float t = 0f; autoRestartAfter <= 0f || t < autoRestartAfter; t += Time.deltaTime)
        {
            if (restartButton != null && restartButton.action.WasPressedThisFrame()) break;
            yield return null;
        }

        Match.Stock = stockAtStart;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void Win()
    {
        SetState(State.Won);
        if (routine != null) StopCoroutine(routine);
        Anim("Fall");
        Sfx.Play(winSound, transform.position);
        if (winScreen != null) winScreen.SetActive(true);
        onWin.Invoke();
    }

    // Steht die Puppe im Lichtkegel, ohne dass eine Wand dazwischen ist?
    bool PuppetIsLit()
    {
        if (!LightOpen) return false;

        Vector3 origin = spotLight.transform.position;
        foreach (float part in new[] { 0.9f, 0.6f, 0.3f })
        {
            Vector3 toTarget = transform.position + Vector3.up * height * part - origin;
            if (toTarget.magnitude > spotLight.range) continue;
            if (Vector3.Angle(spotLight.transform.forward, toTarget) > spotLight.spotAngle * 0.5f) continue;
            if (!Blocked(origin, toTarget)) return true;
        }
        return false;
    }

    // Nur zur Fehlersuche: nennt den Grund, warum die Puppe nicht angeleuchtet ist
    string WhyNotLit()
    {
        if (!lanternWick.IsLit) return "Die Kerze (Lantern Wick) brennt nicht";
        if (lever.IsClosed) return "Die Blende ist zu (Hebel)";
        if (!spotLight.isActiveAndEnabled) return "Das Spot Light ist ausgeschaltet";

        Vector3 origin = spotLight.transform.position;
        Vector3 toTarget = transform.position + Vector3.up * height * 0.6f - origin;
        float distance = toTarget.magnitude;
        float angle = Vector3.Angle(spotLight.transform.forward, toTarget);

        if (distance > spotLight.range)
            return $"Zu weit weg: {distance:F1} m, Reichweite {spotLight.range:F1} m";
        if (angle > spotLight.spotAngle * 0.5f)
            return $"Nicht im Kegel: {angle:F0} Grad daneben, erlaubt {spotLight.spotAngle * 0.5f:F0}";

        foreach (var hit in Physics.RaycastAll(origin, toTarget.normalized, distance,
                                               Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.attachedRigidbody != null || hit.collider is CharacterController) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            return "Verdeckt durch den Collider von: " + hit.collider.name;
        }
        return "Mitte verdeckt oder knapp daneben";
    }

    bool Blocked(Vector3 origin, Vector3 toTarget)
    {
        var hits = Physics.RaycastAll(origin, toTarget.normalized, toTarget.magnitude,
                                      Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider.attachedRigidbody != null) continue;   // Laterne und lose Objekte
            if (hit.collider is CharacterController) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            return true;
        }
        return false;
    }

    PlushRoom NearestRoom(Vector3 from)
    {
        PlushRoom best = rooms[0];
        foreach (var r in rooms)
            if (Vector3.Distance(from, r.doorPoint.position) < Vector3.Distance(from, best.doorPoint.position))
                best = r;
        return best;
    }

    IEnumerator MoveTo(Vector3 target, float speed)
    {
        while (Vector3.Distance(transform.position, target) > 0.02f)
        {
            Step(target, speed);
            yield return null;
        }
    }

    void Step(Vector3 target, float speed)
    {
        Face(target);
        transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        moved = true;
    }

    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

    void Face(Vector3 target)
    {
        Vector3 direction = Flat(target - transform.position);
        if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
    }

    void SetVisible(bool visible)
    {
        foreach (var r in renderers) r.enabled = visible;
    }

    void Switch(IEnumerator next)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Run(next));
    }

    // Führt verschachtelte Abläufe in EINER Coroutine aus, damit Abbrechen alles stoppt
    static IEnumerator Run(IEnumerator root)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            if (!top.MoveNext()) stack.Pop();
            else if (top.Current is IEnumerator child) stack.Push(child);
            else yield return top.Current;
        }
    }

    void SetState(State next)
    {
        state = next;
        if (logStates) Debug.Log("Puppe: " + next);
    }

    // Löst nur Trigger aus, die es im Animator wirklich gibt
    void Anim(string trigger)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var parameter in animator.parameters)
            if (parameter.name == trigger && parameter.type == AnimatorControllerParameterType.Trigger)
                animator.SetTrigger(trigger);
    }
}