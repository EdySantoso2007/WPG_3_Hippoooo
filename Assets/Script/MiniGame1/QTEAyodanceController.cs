using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.Serialization;

public class QTEAyodanceController : MonoBehaviour
{
    public enum QTEKey { A, X, B, Y }
    public enum InputScheme { Xbox, PlayStation, Keyboard }

    private class IconSlot
    {
        public GameObject obj;
        public Transform transform;
        public RectTransform rectTransform;
        public Image image;
        public Outline outline;
        public bool hasColorInitialized;
        public Color lastBaseColor;
    }

    [Header("Pengaturan Player / PC")]
    [Tooltip("1-4. Harus sama dengan index warna di lobi: 1 Merah, 2 Biru, 3 Hijau, 4 Kuning.")]
    public int playerID = 1;

    [Header("Fallback (hanya kalau tes langsung di MiniGame1, tanpa lewat lobi)")]
    [Tooltip("Centang hanya di SATU PC yang memakai keyboard saat tes tanpa lobi.")]
    public bool useKeyboard = true;

    [Header("Input Actions")]
    public InputActionAsset inputActionsAsset;
    public string actionMapName = "Rhythm";
    public string hitAName = "HitA";
    public string hitXName = "HitX";
    public string hitBName = "HitB";
    public string hitYName = "HitY";

    [Header("Pengaturan Permainan")]
    public int totalQueueLength = 4;
    public int playerScore = 0;

    [Header("UI References (World Space Canvas)")]
    public Transform hudContainer;
    public GameObject iconPrefab;
    [Tooltip("Objek yang disembunyikan kalau slot warna ini tidak ada pemainnya. Kosong = hudContainer.")]
    public GameObject hudRoot;

    [Header("Highlight Tombol Paling Kiri (Target Berikutnya)")]
    public bool highlightFirstIcon = true;
    [Tooltip("Skala tombol paling kiri. Jika sebelumnya kamu mengecilkan lewat iconPrefab scale, sesuaikan angkanya.")]
    public float firstIconScale = 1.12f;
    [Tooltip("Besar denyut naik-turun di sekitar First Icon Scale.")]
    public float pulseAmount = 0.05f;
    public float pulseSpeed = 6f;

    [Header("Redupkan Tombol Antrean (Indeks 2-4)")]
    public bool dimOtherIcons = true;
    public float otherIconScale = 0.82f;
    public Color otherIconColor = new Color(0.62f, 0.62f, 0.62f, 0.72f);

    [Header("Outline Highlight Tombol Paling Kiri")]
    public bool useFirstIconOutline = true;
    public Color firstIconOutlineColor = new Color(1f, 0.92f, 0.2f, 1f);
    [Range(0.01f, 0.15f)]
    public float outlineThicknessPercent = 0.04f;

    [Header("Efek Feedback (opsional)")]
    public QTEFeedbackEffect feedback;
    public Transform wrongFlashObject;

    [Header("Sprite XBOX")]
    public Sprite xboxA;
    public Sprite xboxX;
    public Sprite xboxB;
    public Sprite xboxY;

    [Header("Sprite PLAYSTATION")]
    public Sprite psCross;
    public Sprite psSquare;
    public Sprite psCircle;
    public Sprite psTriangle;

    [Header("Sprite KEYBOARD")]
    [FormerlySerializedAs("kbA")] public Sprite kbS;
    [FormerlySerializedAs("kbX")] public Sprite kbA;
    [FormerlySerializedAs("kbB")] public Sprite kbD;
    [FormerlySerializedAs("kbY")] public Sprite kbW;

    private InputScheme currentScheme = InputScheme.Keyboard;
    private readonly List<QTEKey> visibleQueue = new List<QTEKey>();
    private readonly List<IconSlot> iconPool = new List<IconSlot>();

    private Transform firstIconTransform;
    private Outline firstIconOutline;
    private float pulseTimer;

    private InputActionAsset actions;
    private InputActionMap map;
    private InputAction actA, actX, actB, actY;
    private InputDevice[] myDevices = new InputDevice[0];
    private bool playerActive = false;

    // ───────────────────────── Lifecycle ─────────────────────────

    void OnEnable()
    {
        if (inputActionsAsset == null)
        {
            Debug.LogError($"PC {playerID}: Input Actions Asset belum diisi!");
            return;
        }

        ResolveDevices();

        GameObject root = hudRoot != null ? hudRoot : (hudContainer != null ? hudContainer.gameObject : null);

        if (!playerActive)
        {
            // Tidak ada pemain di slot warna ini
            if (root != null) root.SetActive(false);
            return;
        }
        if (root != null) root.SetActive(true);

        actions = Instantiate(inputActionsAsset);
        map = actions.FindActionMap(actionMapName, true);

        actA = map.FindAction(hitAName, true);
        actX = map.FindAction(hitXName, true);
        actB = map.FindAction(hitBName, true);
        actY = map.FindAction(hitYName, true);

        actA.performed += OnHitA;
        actX.performed += OnHitX;
        actB.performed += OnHitB;
        actY.performed += OnHitY;

        actions.devices = myDevices;
        map.Enable();
    }

    void OnDisable()
    {
        if (actions == null) return;

        actA.performed -= OnHitA;
        actX.performed -= OnHitX;
        actB.performed -= OnHitB;
        actY.performed -= OnHitY;

        map.Disable();
        Destroy(actions);
        actions = null;
    }

    void Start()
    {
        if (playerActive) StartQTE();
    }

    void Update()
    {
        if (!highlightFirstIcon || firstIconTransform == null) return;

        pulseTimer += Time.unscaledDeltaTime;
        float wave = Mathf.Sin(pulseTimer * pulseSpeed); // -1..1

        float scale = Mathf.Max(0.1f, firstIconScale + wave * pulseAmount);
        firstIconTransform.localScale = Vector3.one * scale;

        if (useFirstIconOutline && firstIconOutline != null)
        {
            float alphaFactor = Mathf.Lerp(0.55f, 1f, (wave + 1f) * 0.5f);
            Color c = firstIconOutlineColor;
            c.a = firstIconOutlineColor.a * alphaFactor;
            firstIconOutline.effectColor = c;
        }
    }

    // ───────────────────────── Device dari lobi ─────────────────────────

    void ResolveDevices()
    {
        var list = new List<InputDevice>();
        int slot = playerID - 1;

        if (RoomBridge.JoinedPlayers.Count > 0)
        {
            // Mode normal: data dari lobi
            if (RoomBridge.IsSlotActive(slot))
            {
                InputDevice[] devs = RoomBridge.JoinedPlayers[slot].devices;
                if (devs != null)
                {
                    foreach (var d in devs)
                        if (d != null && d.added) list.Add(d);
                }
            }
            playerActive = list.Count > 0;
        }
        else
        {
            // Fallback: tes langsung di MiniGame1 tanpa lobi
            if (useKeyboard && Keyboard.current != null)
                list.Add(Keyboard.current);

            int padIndex = playerID - 1;
            if (Gamepad.all.Count > padIndex)
                list.Add(Gamepad.all[padIndex]);

            playerActive = list.Count > 0;
            Debug.LogWarning($"PC {playerID}: RoomBridge kosong, memakai mode fallback (tes tanpa lobi).");
        }

        myDevices = list.ToArray();
        currentScheme = DetectScheme(myDevices);
    }

    static InputScheme DetectScheme(InputDevice[] devices)
    {
        // Gamepad diprioritaskan kalau ada, supaya ikon sesuai controller
        foreach (var d in devices)
            if (d is DualShockGamepad) return InputScheme.PlayStation;
        foreach (var d in devices)
            if (d is Gamepad) return InputScheme.Xbox;
        return InputScheme.Keyboard;
    }

    // ───────────────────────── Input callback ─────────────────────────

    void OnHitA(InputAction.CallbackContext ctx) { HandleHit(QTEKey.A, ctx); }
    void OnHitX(InputAction.CallbackContext ctx) { HandleHit(QTEKey.X, ctx); }
    void OnHitB(InputAction.CallbackContext ctx) { HandleHit(QTEKey.B, ctx); }
    void OnHitY(InputAction.CallbackContext ctx) { HandleHit(QTEKey.Y, ctx); }

    void HandleHit(QTEKey pressed, InputAction.CallbackContext ctx)
    {
        // Hanya relevan di mode fallback (2 device sekaligus): ikon ikut device terakhir dipakai
        InputDevice device = ctx.control.device;
        if (device is Keyboard) SetScheme(InputScheme.Keyboard);
        else if (device is DualShockGamepad) SetScheme(InputScheme.PlayStation);
        else if (device is Gamepad) SetScheme(InputScheme.Xbox);

        if (visibleQueue.Count > 0 && pressed == visibleQueue[0])
        {
            playerScore += 10;
            Debug.Log($"PC {playerID}: Hit Benar! Skor: {playerScore}");

            visibleQueue.RemoveAt(0);
            visibleQueue.Add(GetRandomKey());
            UpdateUI();
        }
        else
        {
            Debug.Log($"PC {playerID}: Input Salah!");
            if (feedback != null) feedback.PlayWrong();
        }
    }

    // ───────────────────────── Game logic ─────────────────────────

    public void StartQTE()
    {
        playerScore = 0;
        visibleQueue.Clear();

        for (int i = 0; i < totalQueueLength; i++)
            visibleQueue.Add(GetRandomKey());

        UpdateUI();
    }

    QTEKey GetRandomKey()
    {
        return (QTEKey)Random.Range(0, 4);
    }

    void SetScheme(InputScheme scheme)
    {
        if (scheme == currentScheme) return;
        currentScheme = scheme;
        UpdateUI();
    }

    Sprite GetSprite(QTEKey key)
    {
        switch (currentScheme)
        {
            case InputScheme.PlayStation:
                return key switch
                {
                    QTEKey.A => psCross,
                    QTEKey.X => psSquare,
                    QTEKey.B => psCircle,
                    _ => psTriangle
                };

            case InputScheme.Keyboard:
                return key switch
                {
                    QTEKey.A => kbS,
                    QTEKey.X => kbA,
                    QTEKey.B => kbD,
                    _ => kbW
                };

            default:
                return key switch
                {
                    QTEKey.A => xboxA,
                    QTEKey.X => xboxX,
                    QTEKey.B => xboxB,
                    _ => xboxY
                };
        }
    }

    // ───────────────────────── Object Pool UI ─────────────────────────

    void EnsurePool(int requiredCount)
    {
        // Bersihkan referensi jika ada objek slot yang terhapus dari luar
        for (int i = iconPool.Count - 1; i >= 0; i--)
        {
            if (iconPool[i] == null || iconPool[i].obj == null)
                iconPool.RemoveAt(i);
        }

        bool poolChanged = false;

        while (iconPool.Count < requiredCount)
        {
            GameObject obj = Instantiate(iconPrefab, hudContainer);
            Transform tr = obj.transform;
            tr.localScale = Vector3.one;
            Vector3 lp = tr.localPosition;
            tr.localPosition = new Vector3(lp.x, lp.y, 0f);

            iconPool.Add(new IconSlot
            {
                obj = obj,
                transform = tr,
                rectTransform = obj.GetComponent<RectTransform>(),
                image = obj.GetComponent<Image>(),
                outline = obj.GetComponent<Outline>(),
                hasColorInitialized = false
            });

            poolChanged = true;
        }

        // Aktifkan slot yang dipakai, nonaktifkan sisanya tanpa Destroy
        for (int i = 0; i < iconPool.Count; i++)
        {
            bool shouldBeActive = i < requiredCount;
            if (iconPool[i].obj.activeSelf != shouldBeActive)
            {
                iconPool[i].obj.SetActive(shouldBeActive);
                poolChanged = true;
            }
        }

        if (poolChanged && wrongFlashObject != null)
            wrongFlashObject.SetAsLastSibling();
    }

    void UpdateUI()
    {
        firstIconTransform = null;
        firstIconOutline = null;
        pulseTimer = 0f;

        if (iconPrefab == null || hudContainer == null) return;

        int count = visibleQueue.Count;
        EnsurePool(count);

        // Slot 0 selalu di paling kiri, hanya sprite yang diganti (tanpa Instantiate/Destroy)
        for (int i = 0; i < count; i++)
        {
            IconSlot slot = iconPool[i];
            bool isFirst = (i == 0);

            if (highlightFirstIcon)
            {
                float targetScale = isFirst ? firstIconScale : otherIconScale;
                slot.transform.localScale = Vector3.one * targetScale;
            }
            else
            {
                slot.transform.localScale = Vector3.one;
            }

            if (slot.image != null)
            {
                slot.image.sprite = GetSprite(visibleQueue[i]);

                Color targetBaseColor = (highlightFirstIcon && !isFirst && dimOtherIcons)
                    ? otherIconColor
                    : Color.white;

                // Hanya set warna dasar saat pertama kali atau berubah, agar tidak menimpa flash merah yang sedang berjalan
                if (!slot.hasColorInitialized || slot.lastBaseColor != targetBaseColor)
                {
                    slot.image.color = targetBaseColor;
                    slot.lastBaseColor = targetBaseColor;
                    slot.hasColorInitialized = true;
                }
            }

            if (highlightFirstIcon && isFirst)
            {
                firstIconTransform = slot.transform;

                if (useFirstIconOutline && slot.image != null)
                {
                    if (slot.outline == null)
                        slot.outline = slot.obj.AddComponent<Outline>();

                    RectTransform rt = slot.rectTransform;
                    float refSize = rt != null ? Mathf.Max(rt.rect.width, rt.rect.height) : 0f;
                    if (refSize <= 0.0001f && rt != null)
                        refSize = Mathf.Max(rt.sizeDelta.x, rt.sizeDelta.y);

                    float thickness = Mathf.Max(0.0001f, refSize * outlineThicknessPercent);
                    Vector2 targetDist = new Vector2(thickness, -thickness);

                    slot.outline.enabled = true;
                    slot.outline.effectColor = firstIconOutlineColor;
                    if (slot.outline.effectDistance != targetDist)
                        slot.outline.effectDistance = targetDist;
                    slot.outline.useGraphicAlpha = true;

                    firstIconOutline = slot.outline;
                }
                else if (slot.outline != null)
                {
                    slot.outline.enabled = false;
                }
            }
            else if (slot.outline != null)
            {
                slot.outline.enabled = false;
            }
        }
    }
}