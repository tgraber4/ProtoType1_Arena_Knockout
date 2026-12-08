using JetBrains.Annotations;
using System.Collections;
using System.Diagnostics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image; // always use Unity's UI Image, even if another namespace also has one

public class HUDController : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI livesText;
    [SerializeField] private TextMeshProUGUI enemiesText;
    [SerializeField] private TextMeshProUGUI eText;
    [SerializeField] private TextMeshProUGUI endText;
    private float nextPulseTime;
    public float pulseCooldown = 1f;

    [Header("Press E Text")]
    [SerializeField] private float eTextFontSize = 24f;

    [Header("Knockback Cooldown Bar")]
    [Range(0.1f, 1f)]
    [SerializeField] private float barScreenFraction = 0.45f; // portion of screen width the bar covers
    [SerializeField] private float barHeight = 14f;
    [SerializeField] private float barYOffset = 30f;      // distance from bottom of screen
    [SerializeField] private float barPadding = 2f;       // gap between frame and fill
    [SerializeField] private float drainDuration = 0.12f; // how fast it empties after pressing E
    [SerializeField] private Color barBackgroundColor = new Color(0f, 0f, 0f, 0.6f);
    [SerializeField] private Color barFillColor = new Color(1f, 1f, 1f, 1f); // opaque white

    [Header("End Screen")]
    [SerializeField] private Color winColor = new Color(1f, 0.85f, 0.3f);   // gold title on win
    [SerializeField] private Color loseColor = new Color(0.9f, 0.25f, 0.25f); // red title on loss
    [SerializeField] private float slowMoScale = 0.3f;     // timeScale during the final beat
    [SerializeField] private float slowMoDuration = 0.6f;  // real seconds before freezing
    [SerializeField] private float popDuration = 0.5f;     // title pop-in + background dim
    [SerializeField] private float dimAlpha = 0.65f;       // how dark the background gets
    [SerializeField] private float titleYOffset = 90f;     // title moves up to make room for stats/buttons
    [SerializeField] private Color buttonColor = new Color(1f, 1f, 1f, 0.15f);

    private GameObject barRoot;
    private RectTransform barFillRect;
    private float lastPressTime = -999f;

    // End screen state, cached from the Update* calls so the stats line can show them
    private bool gameEnded;
    private float startTime;
    private int currentLives;
    private int enemiesDefeated;
    private int enemiesTotal;

    // Wave banner, created the first time it's shown
    private TextMeshProUGUI waveBanner;
    private Coroutine bannerRoutine;

    private void Awake()
    {
        //Initialize UI on start
        Time.timeScale = 1f; // safety: undo any freeze left over from a previous end screen
        startTime = Time.time;
        PositionTopLeft();
        PositionTopRight();
        PositionBottomMiddle();
        PositionCenter();
        UpdateLives(0);
        UpdateEnemies(0, 5);
        UpdateE();
        CreateCooldownBar();

        if (livesText != null)
            livesText.transform.SetAsLastSibling();
        if (enemiesText != null)
            enemiesText.transform.SetAsLastSibling();

        //end message stays hidden until the game ends
        if (endText != null)
            endText.gameObject.SetActive(false);
    }

    public void Update()
    {
        if (gameEnded) return; // HUD input/bar are hidden once the game is over

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame && Time.time >= nextPulseTime)
        {
            eText.text = "";
            nextPulseTime = Time.time + pulseCooldown;
            lastPressTime = Time.time;
        }
        if (Time.time > nextPulseTime)
        {
            UpdateE();
        }

        UpdateCooldownBar();
    }

    // Builds cooldown bar at runtime. Its width is a fraction of the screen, so it scales with resolution.
    private void CreateCooldownBar()
    {
        if (eText == null) return;

        // Frame / background
        barRoot = new GameObject("KnockbackBar", typeof(RectTransform), typeof(Image));
        barRoot.transform.SetParent(eText.rectTransform.parent, false);

        RectTransform bgRect = barRoot.GetComponent<RectTransform>();
        float half = barScreenFraction * 0.5f;
        bgRect.anchorMin = new Vector2(0.5f - half, 0);
        bgRect.anchorMax = new Vector2(0.5f + half, 0);
        bgRect.pivot = new Vector2(0.5f, 0);
        bgRect.sizeDelta = new Vector2(0f, barHeight);   // width comes from the anchors
        bgRect.anchoredPosition = new Vector2(0f, barYOffset);

        Image bg = barRoot.GetComponent<Image>();
        bg.color = barBackgroundColor;
        bg.raycastTarget = false;

        // Fill area: the frame minus padding
        GameObject areaGO = new GameObject("FillArea", typeof(RectTransform));
        areaGO.transform.SetParent(barRoot.transform, false);
        RectTransform areaRect = areaGO.GetComponent<RectTransform>();
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        areaRect.offsetMin = new Vector2(barPadding, barPadding);
        areaRect.offsetMax = new Vector2(-barPadding, -barPadding);

        // Fill: grows/shrinks from the center by moving its anchors
        GameObject fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGO.transform.SetParent(areaRect, false);

        barFillRect = fillGO.GetComponent<RectTransform>();
        barFillRect.offsetMin = Vector2.zero;
        barFillRect.offsetMax = Vector2.zero;
        SetFillAmount(1f);

        Image fill = fillGO.GetComponent<Image>();
        fill.color = barFillColor;
        fill.raycastTarget = false;
    }

    private void SetFillAmount(float amount)
    {
        float half = Mathf.Clamp01(amount) * 0.5f;
        barFillRect.anchorMin = new Vector2(0.5f - half, 0f);
        barFillRect.anchorMax = new Vector2(0.5f + half, 1f);
    }

    // Full -> quickly drains -> refills from the middle outward, timed when E is ready again.
    private void UpdateCooldownBar()
    {
        if (barFillRect == null) return;

        float drain = Mathf.Min(drainDuration, pulseCooldown * 0.5f);
        float refill = Mathf.Max(0.01f, pulseCooldown - drain);
        float elapsed = Time.time - lastPressTime;

        float amount;
        if (elapsed < drain)
        {
            // Emptying, ease in so it snaps away
            float t = elapsed / drain;
            amount = 1f - t * t;
        }
        else if (elapsed < drain + refill)
        {
            // Refilling from the center outward (linear = honest cooldown readout)
            amount = (elapsed - drain) / refill;
        }
        else
        {
            amount = 1f;
        }

        SetFillAmount(amount);
    }

    public void UpdateLives(int lives)
    {
        currentLives = lives; // cached for the end screen stats
        if (livesText != null)
            livesText.text = "" + lives;
        else
            UnityEngine.Debug.LogError("HUDController: livesText is not assigned in the Inspector.");
    }

    public void UpdateEnemies(int defeated, int total)
    {
        enemiesDefeated = defeated; // cached for the end screen stats
        enemiesTotal = total;
        if (enemiesText != null)
            enemiesText.text = "" + defeated + "/" + total;
        else
            UnityEngine.Debug.LogError("HUDController: enemiesText is not assigned in the Inspector.");
    }

    public void UpdateE()
    {
        if (eText != null)
            eText.text = "Press E to knockback";
        else
            UnityEngine.Debug.LogError("HUDController: eText is not assigned in the Inspector.");
    }

    // Big "WAVE X" text above center that fades in, holds, then fades out
    public void ShowWaveBanner(string message)
    {
        if (endText == null || gameEnded) return;

        if (waveBanner == null)
            waveBanner = CreateLabel("WaveBanner", endText.rectTransform.parent, new Vector2(0f, 120f), 60f);

        if (bannerRoutine != null)
            StopCoroutine(bannerRoutine); // restart if a new wave starts mid-fade
        bannerRoutine = StartCoroutine(WaveBannerRoutine(message));
    }

    private IEnumerator WaveBannerRoutine(string message)
    {
        const float fade = 0.3f;
        const float hold = 1.4f;
        waveBanner.text = message;

        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            waveBanner.alpha = t / fade;
            yield return null;
        }
        waveBanner.alpha = 1f;

        yield return new WaitForSeconds(hold);

        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            waveBanner.alpha = 1f - t / fade;
            yield return null;
        }
        waveBanner.alpha = 0f;
    }

    // won picks the title color; defaults to true so existing ShowEndMessage(msg) calls still compile
    public void ShowEndMessage(string message, bool won = true)
    {
        if (gameEnded) return; // ignore a second call (e.g. last enemy and player die on the same frame)
        gameEnded = true;

        //hide every other element
        if (livesText != null) livesText.gameObject.SetActive(false);
        if (enemiesText != null) enemiesText.gameObject.SetActive(false);
        if (eText != null) eText.gameObject.SetActive(false);
        if (barRoot != null) barRoot.SetActive(false);
        if (waveBanner != null) waveBanner.gameObject.SetActive(false);

        if (endText != null)
        {
            StartCoroutine(EndSequence(message, won, Time.time - startTime));
        }
        else
        {
            UnityEngine.Debug.LogError("HUDController: endText is not assigned in the Inspector.");
        }
    }

    // Slow-mo -> freeze -> dim + title pop -> stats count up -> buttons fade in -> idle pulse.
    // Everything after the freeze runs on unscaled time since timeScale is 0.
    private IEnumerator EndSequence(string message, bool won, float runTime)
    {
        Transform canvas = endText.rectTransform.parent;

        // Final beat in slow motion, then freeze gameplay
        Time.timeScale = slowMoScale;
        yield return new WaitForSecondsRealtime(slowMoDuration);
        Time.timeScale = 0f;

        // Full-screen dim overlay behind the title
        GameObject dimGO = new GameObject("EndDim", typeof(RectTransform), typeof(Image));
        dimGO.transform.SetParent(canvas, false);
        StretchFull(dimGO.GetComponent<RectTransform>());
        Image dim = dimGO.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0f);
        dim.raycastTarget = false;

        // Group for stats + buttons so they can fade in together
        GameObject groupGO = new GameObject("EndDetails", typeof(RectTransform), typeof(CanvasGroup));
        groupGO.transform.SetParent(canvas, false);
        StretchFull(groupGO.GetComponent<RectTransform>());
        CanvasGroup group = groupGO.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;   // no clicks until fully visible
        group.blocksRaycasts = false;

        TextMeshProUGUI statsText = CreateLabel("Stats", groupGO.transform, new Vector2(0f, -10f), 30f);
        CreateButtons(groupGO.transform);
        EnsureClickable();

        // Title setup, kept on top of the overlay
        endText.transform.SetAsLastSibling();
        endText.rectTransform.anchoredPosition = new Vector2(0f, titleYOffset);
        endText.text = message;
        endText.color = won ? winColor : loseColor;
        endText.raycastTarget = false; // title sits on top, so it must not swallow clicks meant for Retry
        endText.alpha = 0f;
        endText.transform.localScale = Vector3.zero;
        endText.gameObject.SetActive(true);

        // Title pops in while the background dims
        float t = 0f;
        while (t < popDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / popDuration);
            dim.color = new Color(0f, 0f, 0f, dimAlpha * p);
            endText.alpha = p;
            endText.transform.localScale = Vector3.one * EaseOutBack(p);
            yield return null;
        }
        endText.transform.localScale = Vector3.one;

        // Stats fade in and the enemy count ticks up
        float countDuration = 0.6f;
        t = 0f;
        while (t < countDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / countDuration);
            group.alpha = p;
            statsText.text = FormatStats(Mathf.RoundToInt(enemiesDefeated * p), runTime);
            yield return null;
        }
        statsText.text = FormatStats(enemiesDefeated, runTime);
        group.interactable = true;
        group.blocksRaycasts = true;

        // Gentle idle pulse on the title until the scene changes
        while (true)
        {
            float s = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 3f);
            endText.transform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    private string FormatStats(int defeatedShown, float runTime)
    {
        int minutes = (int)(runTime / 60f);
        int seconds = (int)(runTime % 60f);
        return "Enemies " + defeatedShown + "/" + enemiesTotal
             + "     Lives " + currentLives
             + "     Time " + minutes + ":" + seconds.ToString("00");
    }

    // Makes sure UI clicks can reach the buttons: free cursor, an EventSystem using the new Input System, and a raycaster on the canvas
    private void EnsureClickable()
    {
        // Gameplay often locks/hides the cursor; free it for the end screen
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // No EventSystem = no UI clicks at all; create one if the scene is missing it
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            eventSystem = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

        // The old StandaloneInputModule doesn't read input under the new Input System; swap it out
        StandaloneInputModule oldModule = eventSystem.GetComponent<StandaloneInputModule>();
        if (oldModule != null)
            Destroy(oldModule);
        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            InputSystemUIInputModule module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions(); // runtime-added modules start with no click/point actions
        }

        // Canvas needs a GraphicRaycaster to detect which button was clicked
        Canvas rootCanvas = endText.canvas.rootCanvas;
        if (rootCanvas.GetComponent<GraphicRaycaster>() == null)
            rootCanvas.gameObject.AddComponent<GraphicRaycaster>();
    }

    // Single centered Retry button that reloads the current scene
    private void CreateButtons(Transform parent)
    {
        CreateButton("Retry", parent, new Vector2(0f, -100f), () =>
        {
            Time.timeScale = 1f; // unfreeze before reloading
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        });
    }

    // Runtime button: tinted Image + Button + centered TMP label, same build-in-code style as the cooldown bar
    private void CreateButton(string label, Transform parent, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(label + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(220f, 56f);
        rect.anchoredPosition = position;

        go.GetComponent<Image>().color = buttonColor;
        go.GetComponent<Button>().onClick.AddListener(onClick);

        TextMeshProUGUI text = CreateLabel("Label", go.transform, Vector2.zero, 28f);
        StretchFull(text.rectTransform); // label fills the button
        text.text = label;
    }

    // Runtime TMP label that reuses endText's font so everything matches
    private TextMeshProUGUI CreateLabel(string name, Transform parent, Vector2 position, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.font = endText.font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false; // don't block button clicks

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(900f, size * 1.5f);
        rect.anchoredPosition = position;
        return text;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // Overshoots slightly past 1 then settles, gives the title its "pop"
    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3) + c1 * Mathf.Pow(x - 1f, 2);
    }

    public void PositionTopLeft(float xOffset = 80f, float yOffset = -15f)
    {
        livesText.rectTransform.anchorMin = new Vector2(0, 1);
        livesText.rectTransform.anchorMax = new Vector2(0, 1);
        livesText.rectTransform.pivot = new Vector2(0, 1);

        livesText.rectTransform.anchoredPosition = new Vector2(xOffset, yOffset);
    }

    public void PositionTopRight(float xOffset = 5f, float yOffset = -76f)
    {
        enemiesText.rectTransform.anchorMin = new Vector2(0, 1);
        enemiesText.rectTransform.anchorMax = new Vector2(0, 1);
        enemiesText.rectTransform.pivot = new Vector2(0, 1);

        enemiesText.rectTransform.anchoredPosition = new Vector2(xOffset, yOffset);
    }

    public void PositionBottomMiddle(float xOffset = 0f, float yOffset = 35f)
    {
        eText.rectTransform.anchorMin = new Vector2(0.5f, 0);
        eText.rectTransform.anchorMax = new Vector2(0.5f, 0);
        eText.rectTransform.pivot = new Vector2(0.5f, 0);
        eText.rectTransform.anchoredPosition = new Vector2(xOffset, yOffset);
        eText.rectTransform.sizeDelta = new Vector2(600f, eTextFontSize * 1.5f);

        eText.fontSize = eTextFontSize;
        eText.enableAutoSizing = false;
        eText.alignment = TextAlignmentOptions.Center;
    }

    public void PositionCenter()
    {
        if (endText == null) return;

        endText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        endText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        endText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        endText.rectTransform.anchoredPosition = Vector2.zero;

        endText.alignment = TextAlignmentOptions.Center;
        endText.fontSize = 75f;
    }
}