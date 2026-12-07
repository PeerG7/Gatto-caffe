using UnityEngine;
using UnityEngine.EventSystems;
using Unity.AI.Navigation;

public class FurnitureManager : MonoBehaviour
{
    public static FurnitureManager Instance;

    public bool isEditMode = false;

    [Header("Grid Snap Settings")]
    public float gridSize = 0.5f;
    public Vector3 gridOffset = Vector3.zero;

    [Header("Layer & Placement Settings")]
    public LayerMask furnitureLayer;
    [Tooltip("Layer ที่ห้ามวางทับ (เช่น Wall, Furniture, Obstacle)")]
    public LayerMask unplaceableLayer;

    [Header("Spacing (กันเฟอร์นิเจอร์ชิดกันจนแมวเดิน/นั่งไม่ได้)")]
    [Tooltip("ระยะห่างขั้นต่ำระหว่างเฟอร์นิเจอร์ด้วยกัน (หน่วย Unity) ควรมากกว่าความกว้างตัวแมวเล็กน้อย — 0 = ไม่เช็ก")]
    public float minFurnitureGap = 0.6f;

    [Header("NavMesh")]
    [Tooltip("สั่ง Bake NavMesh ใหม่ทุกครั้งที่วางหรือเก็บเฟอร์นิเจอร์")]
    public bool rebakeNavMeshOnChange = true;

    [Header("Preview Colors")]
    public Color validColor = new Color(0f, 1f, 0f, 0.6f);   // สีเขียวโปร่งแสง (วางได้)
    public Color invalidColor = new Color(1f, 0f, 0f, 0.6f); // สีแดงโปร่งแสง (วางไม่ได้)

    private GameObject currentPlacingObject;

    /// <summary>true = ผู้เล่นกำลังถือเฟอร์นิเจอร์เพื่อวางอยู่ (ใช้โดย Tutorial Hint)</summary>
    public bool IsPlacingFurniture => currentPlacingObject != null;
    private FurnitureInstanceData currentPlacingInstance;
    private SpriteRenderer[] currentRenderers;
    private BoxCollider2D previewCollider;
    private bool isValidPosition = true;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.B) || GameInput.PadEditModeDown)   // 🎮 Select
        {
            if (ComputerStation.IsShopOpen) return;
            ToggleEditMode(!isEditMode);
        }

        if (currentPlacingObject != null)
        {
            // 1. Snap เข้า Grid
            Vector3 mousePos = Camera.main.ScreenToWorldPoint(GameInput.PointerPosition);
            Vector3 snapPos = new Vector3(
                Mathf.Round((mousePos.x - gridOffset.x) / gridSize) * gridSize + gridOffset.x,
                Mathf.Round((mousePos.y - gridOffset.y) / gridSize) * gridSize + gridOffset.y,
                0f
            );
            currentPlacingObject.transform.position = snapPos;

            // 2. หมุนวัตถุ (ปุ่ม R)
            if (Input.GetKeyDown(KeyCode.R) || GameInput.PadNextDown)   // 🎮 RB
            {
                currentPlacingObject.transform.Rotate(0f, 0f, -90f);
            }

            // 3. ตรวจสอบพื้นที่วาง (เช็คการซ้อนทับ)
            CheckPlacementValidity();

            // 4. คลิกซ้ายวางวัตถุ
            if (GameInput.PointerDown)   // 🎮 คลิกซ้าย / RT
            {
                // 🛡️ คลิกที่ Dock คลังเฟอร์นิเจอร์ใช้ไปแล้ว (เปิดค้าง/ปิดกรอบ/คลิกบนกรอบ) ห้ามนับเป็นการวางของ
                bool clickUsedByDock = FurnitureEditUI.Instance != null && FurnitureEditUI.Instance.ClickConsumedThisFrame;

                if (!clickUsedByDock && isValidPosition)
                {
                    ConfirmPlacement();
                }
            }

            // ยกเลิกด้วย ESC หรือ คลิกขวา
            if (Input.GetKeyDown(KeyCode.Escape) || GameInput.PointerRightDown || GameInput.PadBackDown)   // 🎮 B / LT
            {
                GameInput.MarkBackHandled();   // ใช้ Esc ยกเลิกแล้ว → Pause ไม่เปิดซ้ำ
                CancelPlacement();
            }
        }
        else if (isEditMode)
        {
            // 🎮 B ตอนไม่ได้ถือของวางอยู่ = ออกจาก Edit Mode
            if (GameInput.PadBackDown) { ToggleEditMode(false); return; }
            HandleFurniturePickup();
        }
    }

    public void StartPlacingFurnitureInstance(FurnitureInstanceData instance)
    {
        if (instance == null || instance.itemData == null || instance.itemData.prefab == null) return;

        currentPlacingInstance = instance;
        Vector3 spawnPos = Camera.main.ScreenToWorldPoint(GameInput.PointerPosition);
        spawnPos.z = 0f;

        currentPlacingObject = Instantiate(instance.itemData.prefab, spawnPos, Quaternion.identity);

        // ซ่อน LockedVisual ชั่วคราวขณะเป็น Preview และเปิด Visual ปกติขึ้นมา
        FurnitureObject furnObj = currentPlacingObject.GetComponent<FurnitureObject>();
        if (furnObj != null)
        {
            if (furnObj.lockedVisual != null) furnObj.lockedVisual.SetActive(false);
            if (furnObj.woodVisual != null) furnObj.woodVisual.SetActive(true);
            if (furnObj.woodChairVisual != null) furnObj.woodChairVisual.SetActive(true);
        }

        // เก็บ SpriteRenderer ทั้งหมดในตัวลูกเพื่อย้อมสีทั้งชุด
        currentRenderers = currentPlacingObject.GetComponentsInChildren<SpriteRenderer>(true);
        previewCollider = currentPlacingObject.GetComponent<BoxCollider2D>();

        SetObjectCollidersTrigger(currentPlacingObject, true);
    }

    private void CheckPlacementValidity()
    {
        if (previewCollider == null)
        {
            isValidPosition = true;
            SetPreviewColor(validColor);
            return;
        }

        // 1. คำนวณจุดศูนย์กลางและขนาด (ย่อขนาดลงเหลือ 85% ป้องกันขอบ Collider ไปแตะขอบกำแพงเกินจริง)
        Vector2 center = (Vector2)currentPlacingObject.transform.position + previewCollider.offset;
        Vector2 size = previewCollider.size * currentPlacingObject.transform.lossyScale * 0.85f;

        // 2. ยิง OverlapBoxAll เพื่อดึง Collider ทั้งหมดในบริเวณนั้นมาเช็ก
        Collider2D[] overlaps = Physics2D.OverlapBoxAll(
            center,
            size,
            currentPlacingObject.transform.eulerAngles.z,
            unplaceableLayer
        );

        // 3. กรอง Collider ของตัวมันเอง และ Child ออกจากการเช็ก
        bool isBlocked = false;
        foreach (var col in overlaps)
        {
            if (col != null && !col.transform.IsChildOf(currentPlacingObject.transform))
            {
                isBlocked = true;
                break;
            }
        }

        // 3.5 เช็กระยะห่างจากเฟอร์นิเจอร์ชิ้นอื่น (ใช้ BoxCollider2D ตัวหลักของแต่ละชิ้นเป็นขอบเขต)
        if (!isBlocked && minFurnitureGap > 0f)
        {
            foreach (var other in FindObjectsByType<PlacedFurniture>(FindObjectsSortMode.None))
            {
                if (other == null || other.gameObject == currentPlacingObject) continue;

                BoxCollider2D otherBox = other.GetComponent<BoxCollider2D>();
                if (otherBox == null || !otherBox.enabled) continue;

                ColliderDistance2D d = previewCollider.Distance(otherBox);
                if (d.isValid && d.distance < minFurnitureGap) { isBlocked = true; break; }
            }
        }

        isValidPosition = !isBlocked;

        // เปลี่ยนสีพรีวิว
        SetPreviewColor(isValidPosition ? validColor : invalidColor);
    }

    private void SetPreviewColor(Color color)
    {
        if (currentRenderers == null) return;
        foreach (var rend in currentRenderers)
        {
            if (rend != null)
            {
                rend.color = color;
            }
        }
    }

    private void ConfirmPlacement()
    {
        if (FurnitureInventory.Instance != null && FurnitureInventory.Instance.RemoveInstance(currentPlacingInstance))
        {
            // คืนค่าสี Sprite เป็นสีปกติ
            SetPreviewColor(Color.white);

            SetObjectCollidersTrigger(currentPlacingObject, false);
            RequestNavMeshRebake(); // 🟢 อัปเดต NavMesh ให้ตรงกับตำแหน่งโต๊ะใหม่

            PlacedFurniture placedScript = currentPlacingObject.GetComponent<PlacedFurniture>();
            if (placedScript == null)
            {
                placedScript = currentPlacingObject.AddComponent<PlacedFurniture>();
            }

            placedScript.Setup(currentPlacingInstance);

            // เล่นเสียงวางเฟอร์นิเจอร์ (วางจากคลังสำเร็จ)
            AudioManager.instance?.PlayPlaceFurniture();

            // 🌟 [เพิ่มตรงนี้] แสดง UI Notification ตอนวางโต๊ะสำเร็จ
            if (UINotificationManager.Instance != null)
            {
                string tableName = currentPlacingInstance.itemData != null ? currentPlacingInstance.itemData.name : "โต๊ะ";
                UINotificationManager.Instance.ShowNotification($"NOTI_FURNITURE_PLACED");
            }

            // 🌟 [JUICE] เล่นอนิเมชันเด้งดึ๋งนุ่มนวลตอนวางเฟอร์นิเจอร์
            StartCoroutine(AnimatePlacementBounce(currentPlacingObject.transform));

            currentPlacingObject = null;
            currentPlacingInstance = null;
            currentRenderers = null;
            previewCollider = null;

            // ยกตำแหน่ง UI กลับมาที่ Pos Y = -406 และอัปเดตรายการในคลัง
            if (FurnitureEditUI.Instance != null)
            {
                FurnitureEditUI.Instance.RestorePanelPosition();
                FurnitureEditUI.Instance.RefreshUI();
            }

            if (MainQuestManager.Instance != null && MainQuestManager.Instance.currentQuest == MainQuestManager.QuestStep.PlaceFurniture)
            {
                MainQuestManager.Instance.AdvanceQuest();
            }
        }
        else
        {
            CancelPlacement();
        }
    }

    private void CancelPlacement()
    {
        if (currentPlacingObject != null)
        {
            Destroy(currentPlacingObject);
            currentPlacingObject = null;
            currentPlacingInstance = null;
            currentRenderers = null;
            previewCollider = null;
        }

        // ยกตำแหน่ง UI กลับมาที่ Pos Y = -406 เมื่อกดยกเลิก
        if (FurnitureEditUI.Instance != null)
        {
            FurnitureEditUI.Instance.RestorePanelPosition();
        }
    }

    private void HandleFurniturePickup()
    {
        if (Input.GetKeyDown(KeyCode.V) || GameInput.PadRemoveDown)   // 🎮 X (เก็บชิ้นที่เคอร์เซอร์ชี้อยู่)
        {
            Vector2 mousePos = Camera.main.ScreenToWorldPoint(GameInput.PointerPosition);

            RaycastHit2D hit = (furnitureLayer.value != 0)
                ? Physics2D.Raycast(mousePos, Vector2.zero, Mathf.Infinity, furnitureLayer)
                : Physics2D.Raycast(mousePos, Vector2.zero);

            if (hit.collider != null)
            {
                PlacedFurniture furniture = hit.collider.GetComponentInParent<PlacedFurniture>();
                if (furniture != null)
                {
                    // 🗑️ ถ้ามีแมวนั่ง/กำลังเดินมานั่งที่เฟอร์นิเจอร์ชิ้นนี้ → ลบแมวทิ้งไปพร้อมกัน
                    RemoveCatsFromFurniture(furniture);

                    // เล่นเสียงเก็บตอนเริ่มอนิเมชัน (ไม่รอให้ของหายก่อน)
                    AudioManager.instance?.PlayCollectFurniture();

                    // 🌟 [JUICE] เล่นอนิเมชันพองแล้วยุบหายไป ก่อนเก็บเข้ากระเป๋า
                    StartCoroutine(AnimatePickupShrink(furniture));
                }
            }
        }
    }

    /// <summary>
    /// ลบแมวทุกตัวที่ใช้โต๊ะ (CustomerTable) ในเฟอร์นิเจอร์ชิ้นนี้ — คืนค่าจำนวนแมวที่ถูกลบ
    /// </summary>
    private int RemoveCatsFromFurniture(PlacedFurniture furniture)
    {
        if (furniture == null) return 0;

        // ลบทันทีที่กดเก็บ (ไม่รอให้อนิเมชันจบ) — PlacedFurniture.PickupFurniture() ก็เรียกซ้ำเป็นตัวกันพลาดอีกชั้น
        return furniture.EvictCats();
    }

    // 🔧 จำค่า isTrigger เดิมของแต่ละ Collider ก่อนสลับเป็น Trigger ตอนพรีวิว แล้วคืนค่าเดิมตอนวางจริง
    //    (เดิมตั้ง isTrigger = false ให้ "ทุก" Collider ของเฟอร์นิเจอร์ → Trigger ที่ตั้งใจให้เป็น Trigger
    //     เช่น โซนที่นั่งแมว / โซน Interact / โซนตรวจจับ กลายเป็น Collider ตัน แล้วถูกอบลง NavMesh เป็นช่องว่างใหญ่ → NavMesh ฉีกขาด)
    private readonly System.Collections.Generic.Dictionary<Collider2D, bool> _originalTrigger =
        new System.Collections.Generic.Dictionary<Collider2D, bool>();

    private void SetObjectCollidersTrigger(GameObject obj, bool isTrigger)
    {
        Collider2D[] colliders = obj.GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            if (col == null) continue;

            if (isTrigger)
            {
                if (!_originalTrigger.ContainsKey(col)) _originalTrigger[col] = col.isTrigger;
                col.isTrigger = true;
            }
            else
            {
                // คืนค่าเดิมของตัวนั้น — ตัวที่ไม่เคยถูกสลับ (ไม่มีบันทึก) ปล่อยไว้ตามเดิม
                if (_originalTrigger.TryGetValue(col, out bool original))
                {
                    col.isTrigger = original;
                    _originalTrigger.Remove(col);
                }
            }
        }
    }

    public void ToggleEditMode(bool active)
    {
        isEditMode = active;
        // (ไม่ล็อกผู้เล่นที่นี่แล้ว — FurnitureEditUI เป็นคนล็อก/ปลดตามสถานะกรอบ Dock)

        // (โหมดกล้อง Pan ก็ให้ FurnitureEditUI ควบคุมตามสถานะกรอบ Dock เช่นกัน)

        // (หยุด/เดินเวลาก็ให้ FurnitureEditUI ควบคุมตามสถานะกรอบ Dock — หยุดเฉพาะตอนกรอบเปิดค้าง)

        if (!isEditMode && currentPlacingObject != null) CancelPlacement();

        if (FurnitureEditUI.Instance != null)
            FurnitureEditUI.Instance.ToggleEditUI(active);
    }

    // =========================================================================
    // 🌟 JUICE EFFECT 1: อนิเมชันเด้งดึ๋งนุ่มนวลตอนวางเฟอร์นิเจอร์ลงบนฉาก
    // =========================================================================
    // นับจำนวนอนิเมชันเด้งที่กำลังเล่น — ตอน Bake ต้องรอให้จบก่อน ไม่งั้น Collider ที่กำลังยืด/แบนจะถูกอบเป็นช่องว่างที่ใหญ่เกินจริง
    private int _animatingCount = 0;

    private System.Collections.IEnumerator AnimatePlacementBounce(Transform targetTransform)
    {
        _animatingCount++;
        yield return StartCoroutine(AnimatePlacementBounceInner(targetTransform));
        _animatingCount = Mathf.Max(0, _animatingCount - 1);
    }

    private System.Collections.IEnumerator AnimatePlacementBounceInner(Transform targetTransform)
    {
        if (targetTransform == null) yield break;

        Vector3 originalScale = targetTransform.localScale;
        // พองออกทางข้าง ยุบตัวลงแนวดิ่ง (Squash)
        Vector3 squashScale = new Vector3(originalScale.x * 1.18f, originalScale.y * 0.82f, originalScale.z);
        // ยืดขึ้นแนวดิ่ง ย่อเข้าทางข้าง (Stretch)
        Vector3 stretchScale = new Vector3(originalScale.x * 0.92f, originalScale.y * 1.08f, originalScale.z);

        float duration = 0.07f;
        float elapsed = 0f;

        // จังหวะที่ 1: แบนลง
        while (elapsed < duration)
        {
            if (targetTransform == null) yield break;
            elapsed += Time.deltaTime;
            targetTransform.localScale = Vector3.Lerp(originalScale, squashScale, elapsed / duration);
            yield return null;
        }

        // จังหวะที่ 2: เด้งยืดขึ้น
        elapsed = 0f;
        while (elapsed < duration)
        {
            if (targetTransform == null) yield break;
            elapsed += Time.deltaTime;
            targetTransform.localScale = Vector3.Lerp(squashScale, stretchScale, elapsed / duration);
            yield return null;
        }

        // จังหวะที่ 3: คืนค่าขนาดเดิม
        elapsed = 0f;
        while (elapsed < duration)
        {
            if (targetTransform == null) yield break;
            elapsed += Time.deltaTime;
            targetTransform.localScale = Vector3.Lerp(stretchScale, originalScale, elapsed / duration);
            yield return null;
        }

        if (targetTransform != null)
            targetTransform.localScale = originalScale;
    }

    // =========================================================================
    // 🌟 JUICE EFFECT 2: อนิเมชันพองแล้วยุบหาย (Pop & Shrink) ตอนกดเก็บเฟอร์นิเจอร์ (ปุ่ม V)
    // =========================================================================
    private System.Collections.IEnumerator AnimatePickupShrink(PlacedFurniture furniture)
    {
        if (furniture == null) yield break;

        Transform targetTransform = furniture.transform;
        Vector3 originalScale = targetTransform.localScale;

        // เด้งพองขยายขึ้นเล็กน้อยก่อนยุบ
        Vector3 popScale = originalScale * 1.2f;

        float duration = 0.08f;
        float elapsed = 0f;

        // 1. พองตัวขึ้นนิดนึง
        while (elapsed < duration)
        {
            if (targetTransform == null) yield break;
            elapsed += Time.deltaTime;
            targetTransform.localScale = Vector3.Lerp(originalScale, popScale, elapsed / duration);
            yield return null;
        }

        // 2. ยุบตัวเล็กลงจนเหลือ 0 (ดูดเก็บลงกระเป๋า)
        elapsed = 0f;
        duration = 0.1f;
        while (elapsed < duration)
        {
            if (targetTransform == null) yield break;
            elapsed += Time.deltaTime;
            targetTransform.localScale = Vector3.Lerp(popScale, Vector3.zero, elapsed / duration);
            yield return null;
        }

        // 3. เรียกฟังก์ชันเก็บเข้ากระเป๋าจริง และ Destroy วัตถุ
        if (furniture != null)
        {
            furniture.PickupFurniture();
        }
    }

    // =========================================================================
    // 🟢 NavMesh: Bake ใหม่หลังวาง/เก็บเฟอร์นิเจอร์
    // (เดิมมีเฉพาะ FurniturePlacementManager.Place() ที่ Bake — ระบบวางจากคลังไม่ได้ Bake เลย
    //  NavMesh จึงไม่ตรงกับตำแหน่งโต๊ะจริง แมวหาที่นั่ง/เส้นทางผิดเพี้ยน)
    // =========================================================================
    private Coroutine _rebakeRoutine;

    public void RequestNavMeshRebake()
    {
        if (!rebakeNavMeshOnChange) return;
        if (_rebakeRoutine != null) StopCoroutine(_rebakeRoutine); // วางหลายชิ้นติดกัน Bake ครั้งเดียวพอ
        _rebakeRoutine = StartCoroutine(RebakeNavMeshNextFrame());
    }

    private System.Collections.IEnumerator RebakeNavMeshNextFrame()
    {
        // รอให้ Destroy / เปลี่ยน Collider เสร็จก่อนค่อย Bake
        yield return null;
        yield return null;

        // 🔧 รออนิเมชันเด้งตอนวางให้จบก่อน (Collider ถูกยืด/แบนตาม Scale ระหว่างเด้ง → ช่องว่างจะใหญ่เกินตัวโต๊ะ)
        float timeout = Time.realtimeSinceStartup + 1.5f;
        while (_animatingCount > 0 && Time.realtimeSinceStartup < timeout) yield return null;

        NavMeshSurface surface = FindFirstObjectByType<NavMeshSurface>();
        if (surface != null)
        {
            // 🔧 ซ่อนพรีวิว (เฟอร์นิเจอร์ที่ถือค้างอยู่) ชั่วคราว — ไม่งั้นมันถูกอบเป็นช่องว่างตรงตำแหน่งเมาส์ตอนนั้น
            GameObject preview = currentPlacingObject;
            bool hidePreview = preview != null && preview.activeSelf;
            if (hidePreview) preview.SetActive(false);

            // 🔧 ผี (Ghost) ของระบบวางเฟอร์นิเจอร์จากร้านคอม (FurniturePlacementManager) ก็ต้องซ่อนระหว่าง Bake เหมือนกัน
            GameObject ghost = FurniturePlacementManager.Instance != null ? FurniturePlacementManager.Instance.CurrentGhost : null;
            bool hideGhost = ghost != null && ghost.activeSelf;
            if (hideGhost) ghost.SetActive(false);

            // 🔧 บังคับให้ Collider2D อัปเดตตำแหน่ง/Scale ล่าสุดก่อนอบ (ไม่งั้นอาจได้ค่าเก่าจากเฟรมที่แล้ว)
            Physics2D.SyncTransforms();

            surface.BuildNavMesh();

            if (hidePreview && preview != null) preview.SetActive(true);
            if (hideGhost && ghost != null) ghost.SetActive(true);
        }
        _rebakeRoutine = null;
    }
}