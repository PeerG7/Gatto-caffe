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

    private SpriteRenderer[] _renderers;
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

    /// <summary>เรียกใหม่ถ้ามี SpriteRenderer ถูกเพิ่ม/ลบใต้ Object นี้ระหว่างเล่น</summary>
    public void CacheRenderers()
    {
        _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        _relative = new int[_renderers.Length];

        if (_renderers.Length == 0) return;

        int min = int.MaxValue;
        foreach (SpriteRenderer r in _renderers)
            if (r != null && r.sortingOrder < min) min = r.sortingOrder;

        // เก็บลำดับสัมพัทธ์ภายในกลุ่มไว้ (เช่น อาหารที่ Player ถือต้องอยู่หน้าตัว Player)
        for (int i = 0; i < _renderers.Length; i++)
            _relative[i] = _renderers[i] != null ? _renderers[i].sortingOrder - min : 0;

        _lastY = float.NaN;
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

        int order = baseOrder - Mathf.RoundToInt(y * resolution);   // Y ต่ำ (ลงล่างจอ) = เลขมาก = วาดทีหลัง = อยู่ด้านหน้า

        for (int i = 0; i < _renderers.Length; i++)
        {
            SpriteRenderer r = _renderers[i];
            if (r == null) continue;
            r.sortingOrder = Mathf.Clamp(order + _relative[i], short.MinValue, short.MaxValue);
        }
    }

    // เลือก Object แล้วจะเห็นกากบาทเขียว = จุดเรียงลำดับ (ควรอยู่ที่เท้า/ฐาน)
    void OnDrawGizmosSelected()
    {
        Vector3 p = sortPoint != null ? sortPoint.position : transform.TransformPoint(sortPointOffset);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(p + Vector3.left * 0.3f, p + Vector3.right * 0.3f);
        Gizmos.DrawLine(p + Vector3.down * 0.15f, p + Vector3.up * 0.15f);
    }
}