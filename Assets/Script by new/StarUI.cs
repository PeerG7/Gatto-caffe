using UnityEngine;

// Attach to the star UI group. No changes needed in DayUIAnimator.
// The position placed in the Scene is used as the visible position.
public class StarUI : MonoBehaviour
{
    [Header("Day UI (drag the Day UI panel here)")]
    [SerializeField] private RectTransform dayPanel;

    [Header("Day UI Positions (must match DayUIAnimator)")]
    [SerializeField] private Vector2 dayHiddenPosition = new Vector2(-700f, 650f);
    [SerializeField] private Vector2 dayVisiblePosition = new Vector2(-700f, 370f);

    [Header("Star UI")]
    [SerializeField] private RectTransform starPanel;
    [Tooltip("How far the stars slide up when hidden (Day UI = 650 - 370 = 280)")]
    [SerializeField] private Vector2 slideOffset = new Vector2(0f, 280f);

    [Header("Trailing (0 = move exactly together)")]
    [SerializeField] private float smoothTime = 0f;

    private Vector2 visiblePosition;
    private Vector2 hiddenPosition;
    private float smoothed;
    private float velocity;

    void Awake()
    {
        if (starPanel == null) starPanel = GetComponent<RectTransform>();

        // Use the Scene position as the visible position
        visiblePosition = starPanel.anchoredPosition;
        hiddenPosition = visiblePosition + slideOffset;
        starPanel.anchoredPosition = hiddenPosition;
    }

    // LateUpdate runs after the Day UI has moved this frame
    void LateUpdate()
    {
        if (dayPanel == null) return;

        float target = GetProgress();
        smoothed = smoothTime > 0f
            ? Mathf.SmoothDamp(smoothed, target, ref velocity, smoothTime)
            : target;

        // Unclamped so the bounce overshoot matches the Day UI
        starPanel.anchoredPosition = Vector2.LerpUnclamped(hiddenPosition, visiblePosition, smoothed);
    }

    // 0 = Day UI hidden, 1 = fully visible (can exceed 1 during the bounce)
    private float GetProgress()
    {
        Vector2 dir = dayVisiblePosition - dayHiddenPosition;
        float len = dir.sqrMagnitude;
        if (len < 0.0001f) return 0f;

        return Vector2.Dot(dayPanel.anchoredPosition - dayHiddenPosition, dir) / len;
    }
}