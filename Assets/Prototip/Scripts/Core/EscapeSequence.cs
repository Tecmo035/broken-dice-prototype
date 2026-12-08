using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// Sahte Peygamber (1-9) kaçış fazını yöneten oyun içi sahne akışı.
/// Sinematik değildir: oyuncu hareket ve kaçınma kontrolünü korur, yalnızca zar atışı
/// kapatılır. Zar Ustası arenada belirip yolu açar ve çıkış kapısına yürür; oyuncu
/// Sığınak'a döndüğünde veya öldüğünde zar atışı geri açılır ve geçici nesneler temizlenir.
/// </summary>
public class EscapeSequence : MonoBehaviour
{
    [Header("Referanslar")]
    [SerializeField, Tooltip("Aktif zindan ve oda yöneticisi.")]
    private DungeonManager dungeon;

    [SerializeField, Tooltip("Oyuncu kontrolcüsü.")]
    private PlayerController player;

    [SerializeField, Tooltip("Kaçış süresince zar atışını kapatmak için zar yöneticisi.")]
    private DiceManager diceManager;

    [Header("Zar Ustası Görseli")]
    [SerializeField, Tooltip("Zar Ustası greybox gövde rengi (kemik beyazı).")]
    private Color masterColor = new Color(0.88f, 0.85f, 0.78f, 1f);

    [SerializeField, Tooltip("Konuşma balonu koyu yarı saydam arka plan rengi.")]
    private Color bubbleBgColor = new Color(0.055f, 0.059f, 0.078f, 0.88f);

    [Header("Konum ve Hareket")]
    [SerializeField, Tooltip("Oyuncu ile 0. kapı arasındaki doğrultuda doğma oranı.")]
    [Range(0.1f, 0.8f)]
    private float spawnTowardDoorRatio = 0.35f;

    [SerializeField, Tooltip("Zar Ustası'nın oyuncudan en az doğma mesafesi (birim).")]
    private float minSpawnDistance = 2.5f;

    [SerializeField, Tooltip("Zar Ustası'nın oyuncudan en çok doğma mesafesi (birim).")]
    private float maxSpawnDistance = 5.5f;

    [SerializeField, Tooltip("NavMesh üzerinde geçerli nokta arama yarıçapı (birim).")]
    private float navMeshSampleRadius = 4f;

    [SerializeField, Tooltip("Zar Ustası'nın çıkış kapısına yürüme hızı (birim/saniye).")]
    private float masterWalkSpeed = 4.2f;

    [SerializeField, Tooltip("Zar Ustası'nın yön dönüş hızı (derece/saniye).")]
    private float masterTurnSpeed = 360f;

    [SerializeField, Tooltip("Kapıya varma eşiği (birim).")]
    private float doorArriveDistance = 0.7f;

    [SerializeField, Tooltip("Yürüme adımının azami güvenlik süresi (saniye).")]
    private float maxWalkDuration = 12f;

    [Header("Konuşma Balonu")]
    [SerializeField, Tooltip("Balonun Zar Ustası kökünden yüksekliği (birim).")]
    private float bubbleHeight = 2.5f;

    [SerializeField, Tooltip("Dünya-uzayı balon yazı boyutu.")]
    private float bubbleFontSize = 3.1f;

    [SerializeField, Tooltip("Balonun azami satır genişliği (birim).")]
    private float bubbleMaxWidth = 4.6f;

    [SerializeField, Tooltip("Balonun en az genişliği (birim).")]
    private float bubbleMinWidth = 1.6f;

    [SerializeField, Tooltip("Balonun en az yüksekliği (birim).")]
    private float bubbleMinHeight = 0.65f;

    [SerializeField, Tooltip("Balon arka planı yatay iç boşluğu (birim).")]
    private float bubblePaddingX = 0.45f;

    [SerializeField, Tooltip("Balon arka planı dikey iç boşluğu (birim).")]
    private float bubblePaddingY = 0.30f;

    [SerializeField, Tooltip("Yazının arka plan quad'ının önünde durma mesafesi (birim).")]
    private float bubbleTextOffsetZ = -0.02f;

    [Header("Zamanlama ve Metinler")]
    [SerializeField, Tooltip("Sersemleme HUD mesajının görünme süresi (saniye).")]
    private float stunnedMessageDuration = 2.2f;

    [SerializeField, Tooltip("Zar Ustası'nın iki repliği arasındaki bekleme (saniye).")]
    private float lineInterval = 2.2f;

    [SerializeField, Tooltip("Faz geçişinde HUD'da gösterilen uyarı mesajı.")]
    private string stunnedHudMessage = "Sahte Peygamber sersemledi!";

    [SerializeField, Tooltip("Zar Ustası'nın ilk repliği.")]
    private string firstLine = "Elçi! Buraya, çabuk!";

    [SerializeField, Tooltip("Zar Ustası'nın ikinci repliği.")]
    private string secondLine = "Peygamber beni de kapı dışarı etti... Bu yol Sığınak'a çıkar!";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private readonly List<Material> ownedMaterials = new List<Material>();

    private PlayerHealth playerHealth;
    private PlayerHealth subscribedHealth;
    private Transform cameraTransform;

    private Coroutine sequenceRoutine;
    private DungeonRoom escapeRoom;
    private GameObject spawnedMaster;
    private Transform masterBubbleRoot;
    private Transform masterBubbleBg;
    private TextMeshPro masterBubbleText;

    private bool sequenceActive;
    private bool diceDisabledBySequence;

    private void Awake()
    {
        ResolveReferences();
        CacheCamera();
    }

    private void OnEnable()
    {
        BossEnemy.OnEscapePhaseStarted += HandleEscapePhaseStarted;
        SubscribePlayerDeath();
    }

    private void Start()
    {
        // Diğer yöneticiler Awake'te bizden sonra hazır olmuş olabilir.
        ResolveReferences();
        CacheCamera();
        SubscribePlayerDeath();
    }

    private void OnDisable()
    {
        BossEnemy.OnEscapePhaseStarted -= HandleEscapePhaseStarted;
        UnsubscribePlayerDeath();
    }

    private void OnDestroy()
    {
        BossEnemy.OnEscapePhaseStarted -= HandleEscapePhaseStarted;
        UnsubscribePlayerDeath();
        CleanupSequence(false);
    }

    private void Update()
    {
        if (!sequenceActive) return;

        // Lobiye dönüldüğünde (veya başka bir odaya atlandığında) kısıtlamayı kaldır ve temizle.
        bool leftDungeon = dungeon != null && !dungeon.InDungeon;
        bool leftRoom = dungeon != null && escapeRoom != null && dungeon.CurrentRoom != escapeRoom;

        if (leftDungeon || leftRoom)
        {
            CleanupSequence(true);
        }
    }

    private void LateUpdate()
    {
        if (masterBubbleRoot == null || cameraTransform == null) return;
        masterBubbleRoot.rotation = cameraTransform.rotation;
    }

    private void HandleEscapePhaseStarted(BossEnemy boss)
    {
        if (sequenceActive) return;

        ResolveReferences();
        CacheCamera();
        SubscribePlayerDeath();

        sequenceActive = true;
        escapeRoom = dungeon != null ? dungeon.CurrentRoom : null;
        sequenceRoutine = StartCoroutine(EscapeRoutine());
    }

    private void HandlePlayerDeath()
    {
        if (!sequenceActive) return;
        CleanupSequence(true);
    }

    private IEnumerator EscapeRoutine()
    {
        // 1) Havadaki zarları ele döndür ve zar atışını kapat; hareket ve kaçınma açık kalır.
        if (diceManager != null)
        {
            diceManager.ResetAll();
            diceManager.enabled = false;
            diceDisabledBySequence = true;
        }

        // 2) HUD mesajı.
        if (PrototipHud.Instance != null && !string.IsNullOrEmpty(stunnedHudMessage))
        {
            PrototipHud.Instance.ShowMessage(stunnedHudMessage, stunnedMessageDuration);
        }

        // 3) Oyuncu ile 0. kapı arasında NavMesh üzerinde Zar Ustası'nı doğur.
        RoomDoor exitDoor = escapeRoom != null ? escapeRoom.Door : null;
        Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
        Vector3 doorPos = ResolveDoorPosition(exitDoor, escapeRoom, playerPos);
        Vector3 spawnPos = ResolveMasterSpawnPosition(playerPos, doorPos);

        SpawnMaster(spawnPos, playerPos);

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatUstaBelirme(spawnPos + Vector3.up * 1.0f, masterColor);
        }
        else if (Fx.Instance != null)
        {
            Fx.Instance.DeathBurst(spawnPos + Vector3.up * 1.0f, masterColor);
        }

        // İlk replik
        SetBubbleText(firstLine);
        yield return new WaitForSeconds(Mathf.Max(0.1f, lineInterval));

        if (!sequenceActive) yield break;

        // İkinci replik
        SetBubbleText(secondLine);

        // 4) Zindanı tamamla ve 0. kapıyı Sığınak işaretiyle aç.
        if (dungeon != null)
        {
            dungeon.CompleteCurrentDungeon();
        }

        // 5) Zar Ustası 0. kapıya doğru yürür ve varınca kaybolur.
        yield return WalkMasterToDoorRoutine(doorPos);

        if (spawnedMaster != null)
        {
            if (VfxHavuzu.Instance != null)
            {
                VfxHavuzu.Instance.OynatUstaBelirme(spawnedMaster.transform.position + Vector3.up * 1.0f, masterColor);
            }
            else if (Fx.Instance != null)
            {
                Fx.Instance.DeathBurst(spawnedMaster.transform.position + Vector3.up * 1.0f, masterColor);
            }

            DestroySpawnedMaster();
        }

        sequenceRoutine = null;
    }

    private IEnumerator WalkMasterToDoorRoutine(Vector3 doorPos)
    {
        if (spawnedMaster == null) yield break;

        float elapsed = 0f;
        float arriveSqr = doorArriveDistance * doorArriveDistance;

        while (sequenceActive && spawnedMaster != null && elapsed < maxWalkDuration)
        {
            if (GamePause.Paused)
            {
                yield return null;
                continue;
            }

            float dt = Time.deltaTime;
            elapsed += dt;

            Transform masterTransform = spawnedMaster.transform;
            Vector3 current = masterTransform.position;
            Vector3 target = new Vector3(doorPos.x, current.y, doorPos.z);
            Vector3 delta = target - current;

            if (delta.sqrMagnitude <= arriveSqr)
            {
                break;
            }

            if (delta.sqrMagnitude > 0.0001f)
            {
                Quaternion wantRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                masterTransform.rotation = Quaternion.RotateTowards(masterTransform.rotation, wantRot, masterTurnSpeed * dt);
            }

            masterTransform.position = Vector3.MoveTowards(current, target, masterWalkSpeed * dt);
            yield return null;
        }
    }

    private Vector3 ResolveDoorPosition(RoomDoor door, DungeonRoom room, Vector3 fallbackOrigin)
    {
        if (door != null) return door.transform.position;
        if (room != null) return room.transform.position;
        return fallbackOrigin + Vector3.forward * maxSpawnDistance;
    }

    private Vector3 ResolveMasterSpawnPosition(Vector3 playerPos, Vector3 doorPos)
    {
        Vector3 toDoor = doorPos - playerPos;
        toDoor.y = 0f;
        float distToDoor = toDoor.magnitude;

        Vector3 desired;
        if (distToDoor > 0.05f)
        {
            float dist;
            if (distToDoor <= minSpawnDistance + 0.5f)
            {
                dist = distToDoor * 0.5f;
            }
            else
            {
                float maxAllowed = Mathf.Min(maxSpawnDistance, distToDoor - 1f);
                float clampedMin = Mathf.Min(minSpawnDistance, maxAllowed);
                dist = Mathf.Clamp(distToDoor * spawnTowardDoorRatio, clampedMin, maxAllowed);
            }

            desired = playerPos + toDoor.normalized * dist;
        }
        else
        {
            desired = playerPos + Vector3.forward * minSpawnDistance;
        }

        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
        {
            return hit.position;
        }

        if (NavMesh.SamplePosition(playerPos, out NavMeshHit fallbackHit, navMeshSampleRadius, NavMesh.AllAreas))
        {
            return fallbackHit.position;
        }

        return new Vector3(desired.x, 0f, desired.z);
    }

    private void SpawnMaster(Vector3 spawnPos, Vector3 lookTarget)
    {
        DestroySpawnedMaster();

        spawnedMaster = new GameObject("ZarUstasi_Kacis");
        spawnedMaster.transform.position = spawnPos;

        Vector3 face = lookTarget - spawnPos;
        face.y = 0f;
        if (face.sqrMagnitude > 0.0001f)
        {
            spawnedMaster.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
        }

        // Görsel kök: "Model" çocuğu (kambur kemik beyazı kapsül + küçük küre kafa)
        GameObject model = new GameObject("Model");
        model.transform.SetParent(spawnedMaster.transform, false);

        Material bodyMat = CreateBodyMaterial(masterColor);

        GameObject body = CreateVisualPrimitive(
            PrimitiveType.Capsule,
            "Govde",
            model.transform,
            new Vector3(0f, 0.86f, 0.08f),
            new Vector3(0.86f, 0.86f, 0.86f),
            Quaternion.Euler(18f, 0f, 0f),
            bodyMat);

        if (body != null)
        {
            CreateVisualPrimitive(
                PrimitiveType.Sphere,
                "Kafa",
                model.transform,
                new Vector3(0f, 1.78f, 0.28f),
                Vector3.one * 0.44f,
                Quaternion.identity,
                bodyMat);
        }

        BuildBubble(spawnedMaster.transform);
    }

    private GameObject CreateVisualPrimitive(
        PrimitiveType primitiveType,
        string objectName,
        Transform parent,
        Vector3 localPosition,
        Vector3 localScale,
        Quaternion localRotation,
        Material material)
    {
        GameObject go = GameObject.CreatePrimitive(primitiveType);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.transform.localRotation = localRotation;

        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        return go;
    }

    private void BuildBubble(Transform masterRoot)
    {
        GameObject bubbleGo = new GameObject("KonusmaBalonu");
        masterBubbleRoot = bubbleGo.transform;
        masterBubbleRoot.SetParent(masterRoot, false);
        masterBubbleRoot.localPosition = Vector3.up * bubbleHeight;

        if (cameraTransform != null)
        {
            masterBubbleRoot.rotation = cameraTransform.rotation;
        }

        // Koyu yarı saydam arka plan quad'ı
        GameObject quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quadGo.name = "ArkaPlan";
        quadGo.transform.SetParent(masterBubbleRoot, false);
        quadGo.transform.localPosition = Vector3.zero;
        quadGo.transform.localRotation = Quaternion.identity;

        Collider col = quadGo.GetComponent<Collider>();
        if (col != null) Destroy(col);

        masterBubbleBg = quadGo.transform;
        Renderer bgRenderer = quadGo.GetComponent<Renderer>();
        if (bgRenderer != null)
        {
            Material bgMat = CreateBubbleMaterial(bubbleBgColor);
            if (bgMat != null) bgRenderer.sharedMaterial = bgMat;
            bgRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bgRenderer.receiveShadows = false;
        }

        // Dünya-uzayı 3B TextMeshPro yazısı
        GameObject textGo = new GameObject("Metin");
        textGo.transform.SetParent(masterBubbleRoot, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, bubbleTextOffsetZ);
        textGo.transform.localRotation = Quaternion.identity;

        masterBubbleText = textGo.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            masterBubbleText.font = TMP_Settings.defaultFontAsset;
        }

        masterBubbleText.fontSize = bubbleFontSize;
        masterBubbleText.color = UiKit.Text;
        masterBubbleText.alignment = TextAlignmentOptions.Center;
        masterBubbleText.textWrappingMode = TextWrappingModes.Normal;
        masterBubbleText.rectTransform.sizeDelta = new Vector2(bubbleMaxWidth, bubbleMinHeight);
    }

    private void SetBubbleText(string line)
    {
        if (masterBubbleRoot == null || masterBubbleText == null) return;

        if (string.IsNullOrEmpty(line))
        {
            masterBubbleRoot.gameObject.SetActive(false);
            return;
        }

        masterBubbleRoot.gameObject.SetActive(true);
        masterBubbleText.text = line;
        masterBubbleText.ForceMeshUpdate();

        float maxW = Mathf.Max(0.5f, bubbleMaxWidth);
        Vector2 preferred = masterBubbleText.GetPreferredValues(line, maxW, 100f);
        float textW = Mathf.Clamp(preferred.x, 0.2f, maxW);
        float textH = Mathf.Max(0.25f, preferred.y);

        masterBubbleText.rectTransform.sizeDelta = new Vector2(maxW, textH + bubblePaddingY);

        if (masterBubbleBg != null)
        {
            float quadW = Mathf.Max(bubbleMinWidth, textW + bubblePaddingX);
            float quadH = Mathf.Max(bubbleMinHeight, textH + bubblePaddingY);
            masterBubbleBg.localScale = new Vector3(quadW, quadH, 1f);
        }

        if (cameraTransform != null)
        {
            masterBubbleRoot.rotation = cameraTransform.rotation;
        }

        Vector3? konum = spawnedMaster != null ? spawnedMaster.transform.position : (Vector3?)null;
        AudioManager.NpcMiriltiCal(NpcRole.ZarUstasi, konum);
    }

    private Material CreateBodyMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;

        Material mat = new Material(shader) { name = "ZarUstasiKacisGovde" };
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, color);
        if (mat.HasProperty(EmissionColorId))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorId, color * 0.08f);
        }

        ownedMaterials.Add(mat);
        return mat;
    }

    private Material CreateBubbleMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) return null;

        Material mat = new Material(shader) { name = "ZarUstasiKacisBalon" };
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, color);

        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        ownedMaterials.Add(mat);
        return mat;
    }

    private void CleanupSequence(bool restoreDice)
    {
        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        DestroySpawnedMaster();
        DestroyOwnedMaterials();

        if (restoreDice && diceDisabledBySequence && diceManager != null)
        {
            diceManager.enabled = true;
        }

        diceDisabledBySequence = false;
        sequenceActive = false;
        escapeRoom = null;
    }

    private void DestroySpawnedMaster()
    {
        if (spawnedMaster != null)
        {
            Destroy(spawnedMaster);
            spawnedMaster = null;
        }

        masterBubbleRoot = null;
        masterBubbleBg = null;
        masterBubbleText = null;
    }

    private void DestroyOwnedMaterials()
    {
        for (int i = 0; i < ownedMaterials.Count; i++)
        {
            if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
        }
        ownedMaterials.Clear();
    }

    private void ResolveReferences()
    {
        if (dungeon == null) dungeon = FindFirstObjectByType<DungeonManager>();
        if (player == null) player = FindFirstObjectByType<PlayerController>();

        if (diceManager == null)
        {
            diceManager = DiceManager.Instance != null
                ? DiceManager.Instance
                : FindFirstObjectByType<DiceManager>();
        }

        if (playerHealth == null)
        {
            playerHealth = player != null
                ? player.GetComponent<PlayerHealth>()
                : FindFirstObjectByType<PlayerHealth>();
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        }
    }

    private void CacheCamera()
    {
        if (cameraTransform != null) return;
        Camera mainCam = Camera.main;
        if (mainCam != null) cameraTransform = mainCam.transform;
    }

    private void SubscribePlayerDeath()
    {
        if (playerHealth == null || subscribedHealth == playerHealth) return;

        UnsubscribePlayerDeath();
        playerHealth.OnDeath += HandlePlayerDeath;
        subscribedHealth = playerHealth;
    }

    private void UnsubscribePlayerDeath()
    {
        if (subscribedHealth == null) return;

        subscribedHealth.OnDeath -= HandlePlayerDeath;
        subscribedHealth = null;
    }
}
