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
    private List<QTEKey> visibleQueue = new List<QTEKey>();
    private List<GameObject> spawnedIcons = new List<GameObject>();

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

    void UpdateUI()
    {
        foreach (var icon in spawnedIcons)
        {
            if (icon != null)
            {
                icon.transform.SetParent(null, false);
                Destroy(icon);
            }
        }
        spawnedIcons.Clear();

        // Loop maju: visibleQueue[0] di paling kiri, antrean baru masuk dari paling kanan
        for (int i = 0; i < visibleQueue.Count; i++)
        {
            GameObject obj = Instantiate(iconPrefab, hudContainer);

            obj.transform.localScale = Vector3.one;
            obj.transform.localPosition = new Vector3(obj.transform.localPosition.x, obj.transform.localPosition.y, 0f);

            Image img = obj.GetComponent<Image>();
            if (img != null)
                img.sprite = GetSprite(visibleQueue[i]);

            spawnedIcons.Add(obj);
        }

        if (wrongFlashObject != null)
            wrongFlashObject.SetAsLastSibling();
    }
}