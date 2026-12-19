using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ditempel di GameObject YANG SAMA dengan komponen PlayerInputManager.
//
// PENTING - Setting di komponen PlayerInputManager (Inspector):
// - Player Prefab       : isi dengan prefab PLACEHOLDER kosong (cukup ada
//   komponen PlayerInput saja, TANPA Renderer/visual apapun). Prefab ini
//   cuma numpang lewat untuk mendeteksi device yang join, lalu langsung
//   dihancurkan di OnPlayerJoined di bawah - jadi TIDAK akan kelihatan.
// - Notification Behavior : Send Messages
// - Joining Behavior      : Join Players When Join Action Is Triggered (X Xbox / Kotak PS / E keyboard)
//
// ALUR LOBI (per player):
// 0. Slot kosong (belum ada controller): notepad abu-abu + prompt "Press [ikon X] [ikon E] to join"
//    di posisi teks "Player N" (teks Player N disembunyikan, jadi hanya satu yang tampil).
//    Begitu gamepad TERDETEKSI tersambung, slot pertama yang kosong otomatis jadi "Player N"
//    (notepad berwarna default, belum memilih). Keyboard masuk lewat tombol E.
// 1. Controller tersambung: teks "Player N" + ikon "press X/Kotak" untuk mulai memilih warna.
// 2. Player tekan X  : mulai memilih warna, notepad berwarna (default posisi 1 Merah, 2 Biru, dst,
//                      loncat ke warna kosong berikutnya kalau sedang dipilih atau sudah dikunci player lain).
//                      Kiri/kanan (analog, D-pad, A/D, panah) = ganti warna.
//                      Sprite kiri/kanan notepad (leftArrows/rightArrows) tampil selama memilih.
// 3. Tekan X lagi    : warna dikunci + ikon check. Warna yang sedang dipilih maupun yang dikunci tidak bisa diambil player lain.
// 4. B / Esc         : setelah confirm = buka kunci warna, saat memilih = kembali ke menu utama.
//                      Dari "Player N" / device yang belum join juga kembali ke menu.
//                      Gamepad dicabut = slot-nya kosong lagi.
// 5. Start (A / Enter, atau klik) hanya bisa kalau minimal minPlayersToStart player sudah
//    confirm DAN tidak ada player yang masih memilih warna. Tombol dibuat transparan selama belum bisa.
//
// Saat game dimulai, RoomBridge.JoinedPlayers disusun ulang supaya index = warna
// (0 Merah, 1 Biru, 2 Hijau, 3 Kuning). Warna yang tidak dipilih diisi slot kosong
// (eliminated = true), jadi scene berikutnya (PlayerManager, Drop Zone, Podium, Fired)
// tetap memakai index sebagai warna tanpa perlu diubah.
[RequireComponent(typeof(PlayerInputManager))]
public class RoomManager : MonoBehaviour
{
    [Header("Scene Tujuan")]
    [Tooltip("Nama scene minigame yang di-load setelah tombol START ditekan")]
    public string gameSceneName = "MainScenery";

    [Header("Notepad (urutan posisi: Player 1, 2, 3, 4)")]
    [Tooltip("Image notepad di billboard, urut sesuai posisi Player 1-4")]
    public Image[] noteImages = new Image[4];
    [Tooltip("Icon check di tiap notepad, urut sesuai posisi Player 1-4")]
    public GameObject[] checkIcons = new GameObject[4];
    [Tooltip("Icon 'press X/Kotak' di tiap notepad, urut sesuai posisi Player 1-4")]
    public GameObject[] pressIcons = new GameObject[4];
    [Tooltip("Sprite di KIRI tiap notepad, tampil hanya saat player memilih warna. Urut posisi Player 1-4")]
    public GameObject[] leftArrows = new GameObject[4];
    [Tooltip("Sprite di KANAN tiap notepad, tampil hanya saat player memilih warna. Urut posisi Player 1-4")]
    public GameObject[] rightArrows = new GameObject[4];

    [Header("Sprite")]
    [Tooltip("Sprite notepad warna, urutan WAJIB: Merah, Biru, Hijau, Kuning (sama dengan PlayerManager)")]
    public Sprite[] colorNoteSprites = new Sprite[4];
    [Tooltip("Sprite notepad abu-abu untuk posisi yang belum join")]
    public Sprite emptyNoteSprite;
    [Tooltip("Dipakai hanya kalau Empty Note Sprite kosong: sprite warna diwarnai (tint) dengan warna ini")]
    public Color emptyNoteTint = new Color(0.55f, 0.55f, 0.55f, 1f);
    [Tooltip("(Opsional) Kalau diisi, dipasang ke Image semua Press Icons saat mulai")]
    public Sprite pressIconSprite;
    [Tooltip("(Opsional) Satu sprite panah untuk kiri & kanan semua notepad. " +
             "Panah di sisi yang berlawanan dengan arah sprite diputar 180 derajat.")]
    public Sprite arrowSprite;
    [Tooltip("Centang kalau sprite panah menghadap ke KANAN, kosongkan kalau menghadap ke KIRI")]
    public bool arrowSpritePointsRight = true;

    [Header("Teks Slot")]
    [Tooltip("Teks 'Player N' yang sudah ada di tiap notepad, urut posisi Player 1-4. " +
             "Kosong = dicari otomatis (TMP anak notepad yang teksnya diawali 'Player').")]
    public TMP_Text[] playerLabels = new TMP_Text[4];
    [Tooltip("Prompt slot kosong: \"<Press Text> [ikon X] [ikon E] <To Join Text>\". " +
             "Tampil menggantikan teks 'Player N' sampai controller tersambung.")]
    public string pressText = "Press";
    [Tooltip("Dipakai hanya kalau teks 'Player N' tidak ada di notepad: teks dibuat otomatis dengan font ini (kosong = font default TMP)")]
    public TMP_FontAsset fallbackLabelFont;
    public Color fallbackLabelColor = Color.white;
    public float fallbackLabelFontSize = 36f;
    [Tooltip("Geser teks 'Player N' & prompt join dari TENGAH notepad (0,0 = tepat di tengah)")]
    public Vector2 labelCenterOffset = Vector2.zero;
    public string toJoinText = "to join";
    [Tooltip("Ikon tombol X (Xbox / gamepad). Kosong = pakai Press Icon Sprite")]
    public Sprite gamepadJoinIcon;
    [Tooltip("Ikon tombol E (keyboard)")]
    public Sprite keyboardJoinIcon;
    [Tooltip("Ukuran ikon di prompt join. 0 = otomatis mengikuti ukuran font teks")]
    public float joinIconSize = 0f;
    [Tooltip("Jarak antar teks dan ikon di prompt join")]
    public float joinPromptSpacing = 8f;
    [Tooltip("Lebar maksimal prompt dibanding lebar notepad. Kalau lebih lebar, prompt diperkecil")]
    [Range(0.3f, 1f)] public float joinPromptMaxWidth = 0.9f;
    [Tooltip("(Opsional) Ikon tombol Kotak, dipakai menggantikan press-icon kalau controller-nya PlayStation")]
    public Sprite pressIconSpritePlayStation;

    [Header("Kedip Saat Warna Diambil")]
    [Tooltip("Lama notepad berkedip saat warnanya diambil player lain dan otomatis digeser")]
    public float bumpBlinkDuration = 0.6f;
    [Tooltip("Jumlah kedipan selama durasi di atas")]
    public int bumpBlinkCount = 3;
    [Tooltip("Alpha notepad saat 'mati' ketika berkedip")]
    [Range(0f, 1f)] public float bumpBlinkMinAlpha = 0.2f;

    [Header("Tombol Start")]
    public Button startButton;
    [Tooltip("Minimal jumlah player yang sudah confirm warna sebelum tombol Start bisa ditekan")]
    public int minPlayersToStart = 2;
    [Tooltip("Alpha tombol Start selama belum bisa ditekan")]
    [Range(0f, 1f)] public float disabledStartAlpha = 0.4f;

    [Header("Panel Room")]
    [Tooltip("Panel room di Canvas. Begitu panel ini aktif, joining otomatis dibuka.")]
    public GameObject roomPanel;
    [Tooltip("Dipanggil saat device yang belum join menekan B / Esc (kembali ke menu). Kosong = dicari otomatis.")]
    public MenutoLobbyTransition menuTransition;

    [Header("Input")]
    [Tooltip("Analog harus digerakkan melewati nilai ini untuk ganti warna")]
    [Range(0.3f, 0.9f)] public float stickThreshold = 0.6f;

    private enum SlotState { Connected, Choosing, Confirmed }

    // Data player di lobi. null = posisi notepad masih kosong.
    private class LobbySlot
    {
        public string controlScheme;
        public InputDevice[] devices;
        public SlotState state;
        public int colorIndex;
        public bool keyboardB;  // NOTE: hanya untuk kebutuhan testing. Player keyboard ke-2 (\ / panah / Backspace)
        public int joinFrame;   // input di frame join diabaikan, supaya tekanan join tidak langsung confirm
        public bool stickHeld;  // analog harus kembali ke tengah dulu sebelum ganti warna lagi
    }

    private LobbySlot[] slots = new LobbySlot[4];
    private bool backToMenuRequested = false;
    private TMP_Text[] labels = new TMP_Text[4];
    private GameObject[] joinPrompts = new GameObject[4];
    private Coroutine[] blinkRoutines = new Coroutine[4];
    private Sprite defaultPressSprite;
    private PlayerInputManager playerInputManager;
    private CanvasGroup startCanvasGroup;
    private bool gameStarting = false;
    private bool roomActive = false;        // true setelah ActivateRoom() dipanggil
    private bool blockAutoActivate = false; // true setelah reset, sampai panel room benar-benar tertutup

    private int ColorCount
    {
        get { return colorNoteSprites != null && colorNoteSprites.Length > 0 ? colorNoteSprites.Length : 4; }
    }

    private void Awake()
    {
        playerInputManager = GetComponent<PlayerInputManager>();

        // Jumlah posisi = jumlah notepad, tapi tidak boleh lebih dari jumlah warna
        int positions = noteImages != null && noteImages.Length > 0 ? noteImages.Length : 4;
        slots = new LobbySlot[Mathf.Min(positions, ColorCount)];

        if (menuTransition == null)
            menuTransition = FindFirstObjectByType<MenutoLobbyTransition>();

        if (startButton != null)
        {
            startButton.onClick.AddListener(StartGame);
            startCanvasGroup = startButton.GetComponent<CanvasGroup>();
            if (startCanvasGroup == null)
                startCanvasGroup = startButton.gameObject.AddComponent<CanvasGroup>();
        }

        SetupIcons(pressIcons, pressIconSprite, "Press Icon");
        defaultPressSprite = pressIconSprite;
        FindPlayerLabels();
        CreateJoinPrompts();
        SetupIcons(leftArrows, arrowSprite, "Left Arrow");
        SetupIcons(rightArrows, arrowSprite, "Right Arrow");
        // Putar panah yang arahnya berlawanan dengan sprite (180 derajat di sumbu Z)
        RotateIcons(arrowSpritePointsRight ? leftArrows : rightArrows, 180f);
        RotateIcons(arrowSpritePointsRight ? rightArrows : leftArrows, 0f);

        ResetRoomState();
        blockAutoActivate = false; // reset awal bukan karena tombol kembali
    }

    // Pakai teks "Player N" yang sudah ada di scene (satu teks per notepad, isinya diganti).
    private void FindPlayerLabels()
    {
        labels = new TMP_Text[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (playerLabels != null && i < playerLabels.Length && playerLabels[i] != null)
            {
                labels[i] = playerLabels[i];
                CenterLabel(labels[i]);
                continue;
            }

            if (noteImages == null || i >= noteImages.Length || noteImages[i] == null) continue;
            foreach (TMP_Text t in noteImages[i].GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.text.TrimStart().StartsWith("Player"))
                {
                    labels[i] = t;
                    CenterLabel(t);
                    break;
                }
            }

            if (labels[i] == null)
            {
                Debug.LogWarning($"[RoomManager] Teks 'Player {i + 1}' tidak ditemukan di notepad posisi {i + 1}, dibuat otomatis.");
                labels[i] = CreateFallbackLabel(noteImages[i].transform, i);
            }
        }
    }

    // Teks "Player N" dari scene juga diratakan ke tengah notepad
    private void CenterLabel(TMP_Text t)
    {
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = labelCenterOffset;
        t.alignment = TextAlignmentOptions.Center;
    }

    private TMP_Text CreateFallbackLabel(Transform note, int i)
    {
        var go = new GameObject("Player Label", typeof(RectTransform));
        go.layer = note.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(note, false);
        // Membentang selebar notepad, teks rata tengah
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.anchoredPosition = labelCenterOffset;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (fallbackLabelFont != null) tmp.font = fallbackLabelFont;
        tmp.fontSize = fallbackLabelFontSize;
        tmp.color = fallbackLabelColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.text = "Player " + (i + 1);
        return tmp;
    }

    // Prompt "Press [X] [E] to join" di posisi teks "Player N" tiap notepad.
    private void CreateJoinPrompts()
    {
        joinPrompts = new GameObject[slots.Length];
        Sprite xIcon = gamepadJoinIcon != null ? gamepadJoinIcon : pressIconSprite;

        for (int i = 0; i < slots.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label == null) continue;

            var root = new GameObject("Join Prompt", typeof(RectTransform));
            root.layer = label.gameObject.layer;
            var rt = (RectTransform)root.transform;
            var lrt = label.rectTransform;
            rt.SetParent(lrt.parent, false);
            // Tepat di tengah notepad
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = labelCenterOffset;
            rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, lrt.localPosition.z);

            var layout = root.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = joinPromptSpacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            // Lebar prompt mengikuti isinya, supaya teks dan ikon tidak saling menimpa
            var fitter = root.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            float fontSize = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            float iconSize = joinIconSize > 0f ? joinIconSize : fontSize * 1.1f;

            AddPromptText(rt, pressText, label);
            AddPromptIcon(rt, xIcon, "X Icon", iconSize);
            AddPromptIcon(rt, keyboardJoinIcon, "E Icon", iconSize);
            AddPromptText(rt, toJoinText, label);

            // Kalau lebih lebar dari notepad, perkecil seluruh prompt
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            var noteRect = lrt.parent as RectTransform;
            if (noteRect != null && rt.rect.width > 0f)
            {
                float maxWidth = noteRect.rect.width * joinPromptMaxWidth;
                if (rt.rect.width > maxWidth)
                {
                    float k = maxWidth / rt.rect.width;
                    rt.localScale = new Vector3(k, k, 1f);
                }
            }

            joinPrompts[i] = root;
        }
    }

    private static void AddPromptText(RectTransform parent, string text, TMP_Text style)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = style.font;
        tmp.fontSharedMaterial = style.fontSharedMaterial;
        tmp.fontSize = style.enableAutoSizing ? style.fontSizeMax : style.fontSize;
        tmp.fontStyle = style.fontStyle;
        tmp.color = style.color;
        tmp.text = text;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.alignment = TextAlignmentOptions.Midline;
        tmp.raycastTarget = false;
    }

    private void AddPromptIcon(RectTransform parent, Sprite sprite, string name, float size)
    {
        if (sprite == null)
        {
            Debug.LogWarning($"[RoomManager] Sprite {name} untuk prompt join belum diisi, ikon dilewati.");
            return;
        }
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.preferredHeight = size;
        le.minWidth = le.minHeight = size;
    }

    private static void RotateIcons(GameObject[] icons, float zAngle)
    {
        if (icons == null) return;
        foreach (GameObject icon in icons)
        {
            if (icon != null)
                icon.transform.localRotation = Quaternion.Euler(0f, 0f, zAngle);
        }
    }

    // Pasang sprite ke semua icon kalau diisi. Icon tanpa sprite disembunyikan
    // supaya tidak tampil sebagai kotak putih.
    private void SetupIcons(GameObject[] icons, Sprite sprite, string label)
    {
        if (icons == null) return;

        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] == null) continue;

            Image img = icons[i].GetComponent<Image>();
            if (img == null) continue;

            if (sprite != null)
                img.sprite = sprite;

            if (img.sprite == null)
            {
                Debug.LogWarning($"[RoomManager] {label} posisi {i + 1} belum punya sprite, icon disembunyikan.");
                icons[i] = null;
                img.gameObject.SetActive(false);
            }
        }
    }

    // Hapus semua player yang sudah join, matikan joining, dan kembalikan UI room ke kondisi awal.
    // Panggil dari tombol kembali.
    public void ResetRoomState()
    {
        // Hapus data device yang sudah tercatat
        RoomBridge.ResetRoom();
        for (int i = 0; i < slots.Length; i++)
            slots[i] = null;

        RefreshUI();

        // Tutup joining sampai panel room dibuka lagi
        roomActive = false;
        blockAutoActivate = true;
        if (playerInputManager != null)
            playerInputManager.DisableJoining();
    }

    // Bisa juga dipanggil manual dari tombol/logic yang menampilkan panel room.
    public void ActivateRoom()
    {
        if (roomActive || gameStarting) return;

        roomActive = true;

        if (playerInputManager != null)
            playerInputManager.EnableJoining();
    }

    private void Update()
    {
        if (gameStarting) return;

        // Panel room sudah tertutup -> boleh dibuka otomatis lagi saat panel muncul berikutnya
        if (roomPanel != null && !roomPanel.activeInHierarchy)
            blockAutoActivate = false;

        // Otomatis buka joining begitu panel room aktif
        if (!roomActive && !blockAutoActivate && roomPanel != null && roomPanel.activeInHierarchy)
            ActivateRoom();

        if (!roomActive) return;

        SyncGamepads();

        // NOTE: ini hanya untuk kebutuhan testing. Hapus sebelum rilis.
        if (TestingKeyboardBJoin()) return;

        // B / Esc dari device yang BELUM join = kembali ke menu.
        // Dicek sebelum input player, supaya player yang baru keluar dari slot
        // dengan tombol yang sama tidak ikut melempar ke menu.
        if (BackPressedByUnjoinedDevice())
        {
            BackToMenu();
            return;
        }

        bool startPressed = false;
        bool changed = false;

        for (int i = 0; i < slots.Length; i++)
        {
            LobbySlot s = slots[i];
            if (s == null || s.joinFrame == Time.frameCount) continue;

            if (StartPressed(s)) startPressed = true;
            if (HandleSlotInput(i, s)) changed = true;
            if (backToMenuRequested) break;
        }

        // Mundur dari tahap memilih warna = kembali ke menu utama
        if (backToMenuRequested)
        {
            backToMenuRequested = false;
            BackToMenu();
            return;
        }

        if (changed) RefreshUI();

        // A / Enter dari player manapun = Start (kalau syarat terpenuhi)
        if (startPressed && CanStart())
            StartGame();
    }

    // ---------- Input per player ----------

    // Return true kalau ada yang berubah (perlu refresh UI)
    private bool HandleSlotInput(int index, LobbySlot s)
    {
        // Connected + B = kembali ke menu, ditangani di Update (BackPressedByUnjoinedDevice)
        if (s.state != SlotState.Connected && CancelPressed(s))
        {
            if (s.state == SlotState.Confirmed)
            {
                // Buka kunci warna, kembali memilih
                s.state = SlotState.Choosing;
                Debug.Log($"Player {index + 1} membuka kunci warna {ColorName(s.colorIndex)}.");
            }
            else
            {
                // Mundur paling jauh sampai pemilihan warna. Mundur lagi = kembali ke menu utama.
                backToMenuRequested = true;
                Debug.Log($"Player {index + 1} mundur dari pemilihan warna, kembali ke menu utama.");
            }
            return true;
        }

        if (s.state == SlotState.Connected)
        {
            if (ConfirmPressed(s))
            {
                s.state = SlotState.Choosing;
                s.colorIndex = FindFreeColor(s.colorIndex, 1, index);
                Debug.Log($"Player {index + 1} mulai memilih warna.");
                return true;
            }
            return false;
        }

        if (s.state != SlotState.Choosing) return false;

        if (ConfirmPressed(s))
        {
            ConfirmColor(index, s);
            return true;
        }

        int dir = NavigateDirection(s);
        if (dir != 0)
        {
            int next = FindFreeColor(s.colorIndex + dir, dir, index);
            if (next >= 0 && next != s.colorIndex)
            {
                s.colorIndex = next;
                return true;
            }
        }

        return false;
    }

    private void ConfirmColor(int index, LobbySlot s)
    {
        if (IsColorLocked(s.colorIndex, index)) return;

        s.state = SlotState.Confirmed;
        Debug.Log($"Player {index + 1} mengunci warna {ColorName(s.colorIndex)}.");

        // Player lain yang sedang melihat warna yang sama dipindah ke warna kosong berikutnya
        for (int i = 0; i < slots.Length; i++)
        {
            LobbySlot other = slots[i];
            if (i == index || other == null || other.state != SlotState.Choosing) continue;
            if (other.colorIndex == s.colorIndex)
            {
                other.colorIndex = FindFreeColor(other.colorIndex + 1, 1, i);
                BlinkNote(i);
                Debug.Log($"Warna Player {i + 1} diambil Player {index + 1}, digeser ke {ColorName(other.colorIndex)}.");
            }
        }
    }

    // Notepad berkedip supaya player sadar warnanya berubah karena diambil player lain
    private void BlinkNote(int i)
    {
        if (noteImages == null || i >= noteImages.Length || noteImages[i] == null) return;
        if (blinkRoutines == null || blinkRoutines.Length != slots.Length)
            blinkRoutines = new Coroutine[slots.Length];
        if (blinkRoutines[i] != null) StopCoroutine(blinkRoutines[i]);
        blinkRoutines[i] = StartCoroutine(BlinkRoutine(i, noteImages[i]));
    }

    private System.Collections.IEnumerator BlinkRoutine(int i, Image note)
    {
        float duration = Mathf.Max(0.05f, bumpBlinkDuration);
        int count = Mathf.Max(1, bumpBlinkCount);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            // Gelombang cosinus: mulai terang, turun ke bumpBlinkMinAlpha, naik lagi, sebanyak 'count' kali
            float wave = 0.5f + 0.5f * Mathf.Cos(t / duration * count * 2f * Mathf.PI);
            Color c = note.color;
            c.a = Mathf.Lerp(bumpBlinkMinAlpha, 1f, wave);
            note.color = c;
            yield return null;
        }

        Color end = note.color;
        end.a = 1f;
        note.color = end;
        blinkRoutines[i] = null;
        RefreshUI();
    }

    private void BackToMenu()
    {
        if (menuTransition != null)
            menuTransition.OnBackToMenuButtonPressed();
        else
            ResetRoomState();
    }

    private bool ConfirmPressed(LobbySlot s)
    {
        foreach (InputDevice d in s.devices)
        {
            if (d is Gamepad g && g.buttonWest.wasPressedThisFrame) return true;
            if (d is Keyboard k && (s.keyboardB ? k.backslashKey : k.eKey).wasPressedThisFrame) return true;
        }
        return false;
    }

    private bool CancelPressed(LobbySlot s)
    {
        foreach (InputDevice d in s.devices)
        {
            if (d is Gamepad g && g.buttonEast.wasPressedThisFrame) return true;
            if (d is Keyboard k && (s.keyboardB ? k.backspaceKey : k.escapeKey).wasPressedThisFrame) return true;
        }
        return false;
    }

    private bool StartPressed(LobbySlot s)
    {
        foreach (InputDevice d in s.devices)
        {
            if (d is Gamepad g && g.buttonSouth.wasPressedThisFrame) return true;
            if (d is Keyboard k && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) return true;
        }
        return false;
    }

    // -1 = kiri, 1 = kanan, 0 = tidak ada
    private int NavigateDirection(LobbySlot s)
    {
        foreach (InputDevice d in s.devices)
        {
            if (d is Gamepad g)
            {
                if (g.dpad.left.wasPressedThisFrame) return -1;
                if (g.dpad.right.wasPressedThisFrame) return 1;

                float x = g.leftStick.ReadValue().x;
                if (Mathf.Abs(x) < stickThreshold * 0.5f)
                {
                    s.stickHeld = false;
                }
                else if (!s.stickHeld && Mathf.Abs(x) >= stickThreshold)
                {
                    s.stickHeld = true;
                    return x > 0f ? 1 : -1;
                }
            }
            else if (d is Keyboard k)
            {
                // NOTE testing: kalau ada player keyboard ke-2, panah jadi miliknya; player keyboard 1 hanya A/D
                bool useArrows = s.keyboardB || FindKeyboardBSlot() < 0;
                bool useAD = !s.keyboardB;
                if ((useAD && k.aKey.wasPressedThisFrame) || (useArrows && k.leftArrowKey.wasPressedThisFrame)) return -1;
                if ((useAD && k.dKey.wasPressedThisFrame) || (useArrows && k.rightArrowKey.wasPressedThisFrame)) return 1;
            }
        }
        return 0;
    }

    private bool BackPressedByUnjoinedDevice()
    {
        // Slot yang baru "Player N" (belum memilih warna) dihitung sama dengan belum join
        foreach (Gamepad g in Gamepad.all)
        {
            if (g.buttonEast.wasPressedThisFrame && !IsInActiveSlot(g))
                return true;
        }

        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame && !IsInActiveSlot(k))
            return true;

        return false;
    }

    // NOTE: ini hanya untuk kebutuhan testing. Hapus sebelum rilis.
    // Player keyboard ke-2 di keyboard yang sama, supaya bisa tes 2 player dengan satu keyboard:
    //   \ = join / mulai memilih / konfirmasi, panah kiri/kanan = ganti warna,
    //   Backspace = mundur (buka kunci / berhenti memilih), Enter = Start (sama dengan player lain).
    // Di dalam minigame kedua player keyboard tetap memakai tombol yang sama.
    private bool TestingKeyboardBJoin()
    {
        Keyboard k = Keyboard.current;
        if (k == null || !k.backslashKey.wasPressedThisFrame) return false;
        if (FindKeyboardBSlot() >= 0) return false;

        int index = System.Array.IndexOf(slots, null);
        if (index < 0)
        {
            Debug.Log($"[TESTING] Maksimal {slots.Length} Player, join keyboard 2 ditolak.");
            return false;
        }

        slots[index] = new LobbySlot
        {
            controlScheme = "Keyboard&Mouse",
            devices = new InputDevice[] { k },
            state = SlotState.Choosing,
            colorIndex = FindFreeColor(index, 1, index),
            keyboardB = true,
            joinFrame = Time.frameCount
        };
        RefreshUI();
        Debug.Log($"[TESTING] Player keyboard 2 join lewat \\, posisi ke-{index + 1}.");
        return true;
    }

    // NOTE: ini hanya untuk kebutuhan testing. Posisi player keyboard ke-2, -1 kalau belum join.
    private int FindKeyboardBSlot()
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null && slots[i].keyboardB) return i;
        return -1;
    }

    private bool IsInActiveSlot(InputDevice device)
    {
        int i = FindSlotByDevice(device);
        return i >= 0 && slots[i].state != SlotState.Connected;
    }

    // Gamepad yang tersambung otomatis menempati slot kosong pertama ("Player N").
    // Gamepad yang dicabut mengosongkan slot-nya.
    private static bool IsGamepadConnected(Gamepad pad)
    {
        foreach (Gamepad g in Gamepad.all)
            if (g == pad) return true;
        return false;
    }

    private void SyncGamepads()
    {
        bool changed = false;

        for (int i = 0; i < slots.Length; i++)
        {
            LobbySlot s = slots[i];
            if (s == null) continue;
            foreach (InputDevice d in s.devices)
            {
                if (d is Gamepad && !IsGamepadConnected((Gamepad)d))
                {
                    slots[i] = null;
                    changed = true;
                    Debug.Log($"Gamepad Player {i + 1} dicabut, slot dikosongkan.");
                    break;
                }
            }
        }

        foreach (Gamepad g in Gamepad.all)
        {
            if (FindSlotByDevice(g) >= 0) continue;
            int index = System.Array.IndexOf(slots, null);
            if (index < 0) break;

            slots[index] = new LobbySlot
            {
                controlScheme = "Gamepad",
                devices = new InputDevice[] { g },
                state = SlotState.Connected,
                colorIndex = FindFreeColor(index, 1, index),
                joinFrame = Time.frameCount
            };
            changed = true;
            Debug.Log($"Gamepad tersambung, jadi Player {index + 1}.");
        }

        if (changed) RefreshUI();
    }

    // ---------- Warna ----------

    // Warna ini sedang dipakai player selain ignoreSlot? Warna yang SEDANG DIPILIH
    // (belum confirm) juga dihitung, jadi dua player tidak bisa berada di warna yang sama.
    // Konsekuensi: kalau 4 player memilih bersamaan, semua warna terpakai dan tidak ada
    // yang bisa pindah warna sampai ada yang mundur.
    private bool IsColorLocked(int color, int ignoreSlot)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (i == ignoreSlot || slots[i] == null) continue;
            if (slots[i].state != SlotState.Connected && slots[i].colorIndex == color)
                return true;
        }
        return false;
    }

    // Cari warna yang belum dikunci, mulai dari 'start' lalu melangkah ke arah 'dir' (memutar).
    private int FindFreeColor(int start, int dir, int forSlot)
    {
        int n = ColorCount;
        for (int k = 0; k < n; k++)
        {
            int c = ((start + dir * k) % n + n) % n;
            if (!IsColorLocked(c, forSlot)) return c;
        }
        return -1;
    }

    private string ColorName(int color)
    {
        string[] names = { "Merah", "Biru", "Hijau", "Kuning" };
        return color >= 0 && color < names.Length ? names[color] : "Warna " + (color + 1);
    }

    // ---------- UI ----------

    private void RefreshUI()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            LobbySlot s = slots[i];
            Image note = (noteImages != null && i < noteImages.Length) ? noteImages[i] : null;

            if (note != null)
            {
                if (s == null)
                {
                    if (emptyNoteSprite != null)
                    {
                        note.sprite = emptyNoteSprite;
                        note.color = Color.white;
                    }
                    else
                    {
                        note.sprite = GetColorSprite(i);
                        note.color = emptyNoteTint;
                    }
                }
                else
                {
                    note.sprite = GetColorSprite(s.colorIndex);
                    note.color = Color.white;
                }
            }

            bool choosing = s != null && s.state == SlotState.Choosing;
            // Ikon "press X" tampil di "Player N" (sebelum mulai memilih warna).
            // Slot kosong sudah punya ikon X/E di prompt join.
            SetActiveSafe(pressIcons, i, s != null && s.state == SlotState.Connected);
            UpdatePressIconSprite(i, s);
            UpdateLabel(i, s);
            SetActiveSafe(leftArrows, i, choosing);
            SetActiveSafe(rightArrows, i, choosing);
            SetActiveSafe(checkIcons, i, s != null && s.state == SlotState.Confirmed);
        }

        bool canStart = CanStart();
        if (startButton != null)
            startButton.interactable = canStart;
        if (startCanvasGroup != null)
            startCanvasGroup.alpha = canStart ? 1f : disabledStartAlpha;
    }

    // Controller PlayStation: ganti ikon X jadi ikon Kotak (kalau sprite-nya diisi)
    private void UpdatePressIconSprite(int i, LobbySlot s)
    {
        if (pressIcons == null || i >= pressIcons.Length || pressIcons[i] == null) return;
        Image img = pressIcons[i].GetComponent<Image>();
        if (img == null) return;

        bool ps = s != null && IsPlayStation(s);
        Sprite want = (ps && pressIconSpritePlayStation != null) ? pressIconSpritePlayStation : defaultPressSprite;
        if (want != null && img.sprite != want) img.sprite = want;
    }

    private static bool IsPlayStation(LobbySlot s)
    {
        foreach (InputDevice d in s.devices)
            if (d is DualShockGamepad) return true;
        return false;
    }

    private void UpdateLabel(int i, LobbySlot s)
    {
        // Slot kosong = prompt "Press [X] [E] to join", sudah tersambung = "Player N". Hanya satu yang tampil.
        bool empty = s == null;
        if (joinPrompts != null && i < joinPrompts.Length && joinPrompts[i] != null)
            joinPrompts[i].SetActive(empty);
        if (labels == null || i >= labels.Length || labels[i] == null) return;
        labels[i].gameObject.SetActive(!empty);
        labels[i].text = "Player " + (i + 1);
    }

    private Sprite GetColorSprite(int color)
    {
        if (colorNoteSprites == null || color < 0 || color >= colorNoteSprites.Length) return null;
        return colorNoteSprites[color];
    }

    private static void SetActiveSafe(GameObject[] arr, int i, bool active)
    {
        if (arr != null && i < arr.Length && arr[i] != null)
            arr[i].SetActive(active);
    }

    // Start bisa ditekan kalau minimal minPlayersToStart player sudah confirm
    // dan TIDAK ada player yang masih memilih warna.
    private bool CanStart()
    {
        int confirmed = 0;
        foreach (LobbySlot s in slots)
        {
            // "Player N" yang belum memilih warna tidak ikut dihitung dan tidak menahan Start
            if (s == null || s.state == SlotState.Connected) continue;
            if (s.state != SlotState.Confirmed) return false;
            confirmed++;
        }
        return confirmed >= minPlayersToStart;
    }

    // ---------- Join ----------

    // Dipanggil OTOMATIS oleh PlayerInputManager tiap ada device baru yang join.
    // "playerInput" di sini cuma placeholder kosong -> catat info device-nya saja.
    public void OnPlayerJoined(PlayerInput playerInput)
    {
        if (gameStarting)
        {
            Destroy(playerInput.gameObject);
            return;
        }

        // Join yang lolos sebelum panel room aktif (atau setelah reset) ditolak
        if (!roomActive)
        {
            Debug.Log("Panel room belum aktif, join diabaikan.");
            Destroy(playerInput.gameObject);
            return;
        }

        // Tolak kalau device ini sudah join (tombol X dari player yang sudah join = confirm, bukan join)
        foreach (InputDevice d in playerInput.devices)
        {
            if (FindSlotByDevice(d) >= 0)
            {
                Destroy(playerInput.gameObject);
                return;
            }
        }

        int index = System.Array.IndexOf(slots, null);
        if (index < 0)
        {
            Debug.Log($"Maksimal {slots.Length} Player, join ditolak.");
            Destroy(playerInput.gameObject);
            return;
        }

        // Simpan HANYA data control scheme & device fisiknya, bukan gameobject-nya
        slots[index] = new LobbySlot
        {
            controlScheme = playerInput.currentControlScheme,
            devices = playerInput.devices.ToArray(),
            // Keyboard: tombol E = join sekaligus mulai memilih warna. Gamepad lolos sini cuma
            // kalau belum ter-sync, jadi masuk sebagai "Player N" dulu.
            state = IsKeyboardJoin(playerInput) ? SlotState.Choosing : SlotState.Connected,
            // Default: posisi 1 Merah, 2 Biru, dst. Kalau sudah dikunci, ambil warna kosong berikutnya.
            colorIndex = FindFreeColor(index, 1, index),
            joinFrame = Time.frameCount
        };

        string scheme = playerInput.currentControlScheme;

        // Placeholder sudah selesai tugasnya
        Destroy(playerInput.gameObject);

        RefreshUI();

        Debug.Log($"Device join ke room, posisi ke-{index + 1}, warna awal {ColorName(slots[index].colorIndex)}, control scheme: {scheme}");
    }

    private static bool IsKeyboardJoin(PlayerInput pi)
    {
        foreach (InputDevice d in pi.devices)
            if (d is Keyboard) return true;
        return false;
    }

    // Posisi player yang memakai device ini. -1 kalau belum join.
    private int FindSlotByDevice(InputDevice device)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            // NOTE testing: player keyboard ke-2 tidak dihitung, supaya E / Esc tetap milik player keyboard 1
            if (slots[i] == null || slots[i].keyboardB) continue;
            foreach (InputDevice d in slots[i].devices)
            {
                if (d != null && d.deviceId == device.deviceId)
                    return i;
            }
        }
        return -1;
    }

    // ---------- Start ----------

    // Dipanggil dari tombol START (di-wire lewat AddListener di Awake) atau A / Enter
    private void StartGame()
    {
        if (gameStarting || !roomActive) return;
        if (!CanStart()) return;

        gameStarting = true;

        // Stop nerima player baru begitu game mau mulai
        if (playerInputManager != null)
            playerInputManager.DisableJoining();

        BuildRoomBridge();

        SceneManager.LoadScene(gameSceneName);
    }

    // Susun RoomBridge.JoinedPlayers dengan index = warna. Warna yang tidak dipilih
    // diisi slot kosong yang ditandai eliminated, supaya spawn point, tekstur,
    // Drop Zone, Podium, dan Fired Scene tetap memakai index sebagai warna.
    private void BuildRoomBridge()
    {
        RoomBridge.ResetRoom();

        var byColor = new List<JoinedPlayerData>();
        for (int c = 0; c < ColorCount; c++)
        {
            byColor.Add(new JoinedPlayerData
            {
                controlScheme = null,
                devices = new InputDevice[0],
                colorIndex = c,
                eliminated = true // slot kosong: tidak ada pemain dengan warna ini
            });
        }

        foreach (LobbySlot s in slots)
        {
            if (s == null || s.state != SlotState.Confirmed) continue;

            byColor[s.colorIndex] = new JoinedPlayerData
            {
                controlScheme = s.controlScheme,
                devices = s.devices,
                colorIndex = s.colorIndex,
                eliminated = false
            };
        }

        RoomBridge.JoinedPlayers.AddRange(byColor);
    }
}
