using UnityEngine;

// =====================================================================
// YSortGroup — เรียงลำดับการวาดตามแกน Y (ใครอยู่ "ต่ำกว่า" บนจอ = อยู่ด้านหน้า)
//
//  ใช้กับเกมมุมมองจากด้านบนเฉียง (Top-down 2D) เช่น Player / แมว / โต๊ะ / เก้าอี้
//    • Player เดินอยู่ "ด้านล่าง" โต๊ะ  → Player ทับโต๊ะ
//    • Player เดินอยู่ "ด้านบน" โต๊ะ   → โต๊ะทับขา Player
//
//  วิธีใช้
//    1) ทุก Object ที่ต้องเรียงกัน ต้องอยู่ใน Sorting Layer เดียวกัน (เช่น "Objects")
//       พื้น (Floor) แยกไปอยู่ Sorting Layer ที่ต่ำกว่า
//    2) แปะสคริปต์นี้บน Object หลัก (Player, โต๊ะ, เก้าอี้, แมว) — ครอบคลุม SpriteRenderer ลูกทุกตัวให้เอง
//    3) ตั้ง "จุดเรียง" (Sort Point Offset) ให้อยู่ที่ "เท้า / ฐาน" ของ Object (เลือก Object แล้วดูกากบาทเขียวในหน้า Scene)
//
//  Static  = คำนวณครั้งเดียวตอนเริ่ม (เฟอร์นิเจอร์ที่ไม่ขยับ)
//  Dynamic = คำนวณทุกเฟรม (Player, แมว)
//
//  หมายเหตุ: สคริปต์นี้เป็นคน "ตั้ง Order in Layer" ของ SpriteRenderer ทุกตัวใต้ Object นี้
//            ถ้ามีสคริปต์อื่นตั้งค่า sortingOrder ของตัวเดียวกัน ให้เอาออก ไม่งั้นจะตีกัน
// =====================================================================
[DisallowMultipleComponent]
public class YSortGroup : MonoBehaviour
{
    public enum UpdateMode { Static, Dynamic }

    [Header("Sorting")]
    [Tooltip("Static = คำนวณครั้งเดียว (โต๊ะ เก้าอี้ ฯลฯ) | Dynamic = คำนวณทุกเฟรม (Player, แมว)")]
    public UpdateMode updateMode = UpdateMode.Dynamic;

    [Tooltip("(ไม่บังคับ) ลาก Transform ที่วางไว้ตรงจุดเท้า/ฐานของ Object มาใส่ — ถ้าใส่ จะใช้ตำแหน่งนี้แทน Offset ด้านล่าง")]
    public Transform sortPoint;

    [Tooltip("จุดเรียงลำดับ วัดจากตำแหน่ง Object (หน่วย World, คิดตาม Scale/การกลับด้าน) ปกติให้ติดลบ = เลื่อนลงมาที่เท้า/ฐาน")]
    public Vector2 sortPointOffset = new Vector2(0f, -0.4f);

    [Tooltip("ความละเอียดการเรียง: Order ที่เปลี่ยนต่อ 1 หน่วยแกน Y (100 = แยกความต่างได้ละเอียด 0.01)")]
    public int resolution = 100;

    [Tooltip("ค่าบวกเพิ่มกับทุกอย่างในกลุ่มนี้ (ปกติ 0) — ใช้ดันกลุ่มนี้ขึ้นหน้า/หลังกลุ่มอื่นแบบคงที่")]
    public int baseOrder = 0;

    [Header("Debug")]
    [Tooltip("แสดงกากบาทเขียว (จุดเรียง) + ตัวเลข Order ของ Object นี้ในหน้า Scene ตลอดเวลา ไม่ต้องเลือก Object — ปิดเมื่อปรับเสร็จ")]
    public bool alwaysShowGizmo = false;

    [Header("Sorting Layer")]
    [Tooltip("ชื่อ Sorting Layer ที่จะตั้งให้ SpriteRenderer ทุกตัวในกลุ่มนี้อัตโนมัติ (ต้องสร้างไว้ใน Project Settings > Tags and Layers > Sorting Layers\n" +
             "และต้องอยู่ 'ต่ำกว่า' ชั้นของพื้น/ผนังในรายการ = วาดทีหลัง) | เว้นว่าง = ไม่แตะ (ต้องตั้งเองที่ SpriteRenderer ทุกตัว)")]
    public string forceSortingLayer = "Objects";

    // ค่าบวกคงที่ ทำให้ Order ของทุกอย่างที่ผ่าน YSortGroup เป็นบวกเสมอ (ตราบที่ |Y| < 100 หน่วย)
    // ไม่งั้นตอนอยู่ด้านบนของฉาก (Y มาก) Order จะติดลบ แล้วถูกพื้น/ผนังที่ Order = 0 ใน Layer เดียวกันทับจนหาย
    private const int OrderBias = 10000;

    private Renderer[] _renderers;   // SpriteRenderer + TilemapRenderer
    private int[] _relative;      // ลำดับสัมพัทธ์ของแต่ละ Renderer ในกลุ่ม (เช่น ตัว = 0, ของที่ถือ = 1)
    private float _lastY = float.NaN;

    void Awake()
    {
        CacheRenderers();
    }

    void OnEnable()
    {
        Apply(true);
    }

    void Start()
    {
        // เฟอร์นิเจอร์ที่ถูกสร้างตอนเล่น (วางเฟอร์นิเจอร์) จะได้ค่าที่ถูกต้องตั้งแต่เฟรมแรก
        Apply(true);
    }

    void LateUpdate()
    {
        if (updateMode == UpdateMode.Dynamic) Apply(false);
    }

    /// <summary>เรียกใหม่ถ้ามี SpriteRenderer / TilemapRenderer ถูกเพิ่ม/ลบใต้ Object นี้ระหว่างเล่น</summary>
    public void CacheRenderers()
    {
        // รวม SpriteRenderer และ TilemapRenderer (กำแพงที่ทำจาก Tilemap ทั้งก้อนก็เรียงตามแกน Y ได้)
        System.Collections.Generic.List<Renderer> list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is SpriteRenderer || r.GetType().Name == "TilemapRenderer") list.Add(r);
        }
        _renderers = list.ToArray();
        _relative = new int[_renderers.Length];

        if (_renderers.Length == 0) return;

        int min = int.MaxValue;
        foreach (Renderer r in _renderers)
            if (r != null && r.sortingOrder < min) min = r.sortingOrder;

        // เก็บลำดับสัมพัทธ์ภายในกลุ่มไว้ (เช่น อาหารที่ Player ถือต้องอยู่หน้าตัว Player)
        for (int i = 0; i < _renderers.Length; i++)
            _relative[i] = _renderers[i] != null ? _renderers[i].sortingOrder - min : 0;

        // ย้ายทุก Renderer ในกลุ่มไปอยู่ Sorting Layer เดียวกัน
        // (ถ้าปล่อยไว้ใน Layer เดียวกับพื้น/ผนัง ค่า Order ที่ติดลบตอนอยู่ด้านบนของจอ จะทำให้ Player ถูกพื้นทับจนหายไป)
        if (!string.IsNullOrEmpty(forceSortingLayer))
        {
            int id = SortingLayer.NameToID(forceSortingLayer);
            if (!SortingLayer.IsValid(id))
            {
                Debug.LogWarning($"[YSortGroup] ไม่พบ Sorting Layer ชื่อ '{forceSortingLayer}' ({name}) — สร้างที่ Project Settings > Tags and Layers > Sorting Layers", this);
            }
            else
            {
                foreach (Renderer r in _renderers)
                    if (r != null) r.sortingLayerID = id;
            }
        }

        _lastY = float.NaN;
    }

    int ComputeOrder(float y)
    {
        return baseOrder + OrderBias - Mathf.RoundToInt(y * resolution);
    }

    /// <summary>ตำแหน่งแกน Y ของจุดเรียง (World)</summary>
    public float SortY
    {
        get
        {
            if (sortPoint != null) return sortPoint.position.y;
            return transform.TransformPoint(sortPointOffset).y;
        }
    }

    public void Apply(bool force)
    {
        if (_renderers == null) CacheRenderers();
        if (_renderers == null || _renderers.Length == 0) return;

        float y = SortY;
        if (!force && Mathf.Approximately(y, _lastY)) return;
        _lastY = y;

        int order = ComputeOrder(y);   // Y ต่ำ (ลงล่างจอ) = เลขมาก = วาดทีหลัง = อยู่ด้านหน้า

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null) continue;
            r.sortingOrder = Mathf.Clamp(order + _relative[i], short.MinValue, short.MaxValue);
        }
    }

    // ─────────────────────────────────────────────────────────────
    // เครื่องมือหา "ตัวที่บังฉันอยู่"
    // ตอนเล่นเกมแล้ว Player หาย → คลิกขวาที่หัว Component YSortGroup บน Player → "Debug: ใครบังฉันอยู่"
    // จะแสดงใน Console ว่า Renderer ตัวไหน (ชื่อ / Sorting Layer / Order) ที่ซ้อนทับและถูกวาดอยู่ด้านหน้า
    // ─────────────────────────────────────────────────────────────
    [ContextMenu("Debug: ใครบังฉันอยู่")]
    void DebugWhoCoversMe()
    {
        if (_renderers == null || _renderers.Length == 0) CacheRenderers();
        if (_renderers == null || _renderers.Length == 0) { Debug.Log("[YSortGroup] ไม่มี SpriteRenderer / TilemapRenderer ในกลุ่มนี้"); return; }

        // ใช้ Renderer ตัวหลัก (ลำดับสัมพัทธ์ต่ำสุด) เป็นตัวแทนของกลุ่ม
        Renderer me = null;
        for (int i = 0; i < _renderers.Length; i++)
            if (_renderers[i] != null && _relative[i] == 0) { me = _renderers[i]; break; }
        if (me == null) me = _renderers[0];

        int myLayer = SortingLayer.GetLayerValueFromID(me.sortingLayerID);
        int found = 0;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"[YSortGroup] '{name}' ถูกวาดที่ Layer '{SortingLayer.IDToName(me.sortingLayerID)}' Order {me.sortingOrder} — Renderer ที่ซ้อนทับและอยู่ด้านหน้า:");

        foreach (Renderer other in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (other == null || !other.enabled || !other.gameObject.activeInHierarchy) continue;
            if (other.transform == transform || other.transform.IsChildOf(transform)) continue;
            if (!other.bounds.Intersects(me.bounds)) continue;

            int otherLayer = SortingLayer.GetLayerValueFromID(other.sortingLayerID);
            bool inFront = otherLayer > myLayer || (otherLayer == myLayer && other.sortingOrder > me.sortingOrder);
            if (!inFront) continue;

            found++;
            sb.AppendLine($"   • {other.name}  (Layer '{SortingLayer.IDToName(other.sortingLayerID)}', Order {other.sortingOrder})  [{other.GetType().Name}]");
            if (found >= 25) { sb.AppendLine("   ... (แสดงสูงสุด 25 รายการ)"); break; }
        }

        if (found == 0) sb.AppendLine("   (ไม่พบ — ถ้ายังมองไม่เห็นตัว ลองเช็กว่า SpriteRenderer ถูกปิด/โปร่งใส หรือกล้องไม่ได้เห็น Layer นั้น)");
        Debug.Log(sb.ToString(), this);
    }

    // แก้ค่าใน Inspector ตอนกำลังเล่น → อัปเดตทันที (Static ก็ไม่ต้องรอเริ่มใหม่)
    void OnValidate()
    {
        if (Application.isPlaying && isActiveAndEnabled)
        {
            _lastY = float.NaN;
            Apply(true);
        }
    }

    // เลือก Object แล้วจะเห็นกากบาทเขียว = จุดเรียงลำดับ (ควรอยู่ที่เท้า/ฐาน) พร้อมค่า Order ปัจจุบัน
    void OnDrawGizmosSelected() { DrawSortGizmo(); }

    void OnDrawGizmos()
    {
        if (alwaysShowGizmo) DrawSortGizmo();
    }

    void DrawSortGizmo()
    {
        Vector3 p = sortPoint != null ? sortPoint.position : transform.TransformPoint(sortPointOffset);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(p + Vector3.left * 0.3f, p + Vector3.right * 0.3f);
        Gizmos.DrawLine(p + Vector3.down * 0.15f, p + Vector3.up * 0.15f);

#if UNITY_EDITOR
        UnityEditor.Handles.Label(p + Vector3.up * 0.25f, $"{name}  order {ComputeOrder(p.y)}");
#endif
    }
}