using UnityEngine;
using System;
using System.Collections;

// =====================================================================
// FoodFlyEffect - food sprite that flies in an arc from the player's
// hand to the table when serving.
// No scene setup needed: just call FoodFlyEffect.Play(...).
// Uses unscaled time so it still plays if the game is paused.
//
// Size: goes from fromScale (size in hand) to toScale. If neither is
// given, Vector3.one * sizeMultiplier is used.
// =====================================================================
public class FoodFlyEffect : MonoBehaviour
{
    public static void Play(Sprite sprite, Vector3 from, Vector3 to,
                            Vector3? fromScale = null, Vector3? toScale = null,
                            float duration = 0.8f, float arcHeight = 0.6f,
                            float sizeMultiplier = 1f,
                            SpriteRenderer sortLike = null,
                            int sortingOrder = 30000, Action onArrive = null)
    {
        if (sprite == null)
        {
            if (onArrive != null) onArrive();
            return;
        }

        var go = new GameObject("FoodFlyEffect");
        go.transform.position = from;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder; // draw on top of table and characters

        // Must be on the same Sorting Layer as the YSortGroup objects ("Objects").
        // Otherwise a high order still loses, because layer always wins over order.
        if (sortLike != null)
        {
            sr.sortingLayerID = sortLike.sortingLayerID;
        }
        else
        {
            int id = SortingLayer.NameToID("Objects");
            if (SortingLayer.IsValid(id)) sr.sortingLayerID = id;
        }

        Vector3 s0 = (fromScale ?? Vector3.one) * sizeMultiplier;
        Vector3 s1 = (toScale ?? fromScale ?? Vector3.one) * sizeMultiplier;

        go.AddComponent<FoodFlyEffect>().Run(from, to, s0, s1, duration, arcHeight, onArrive);
    }

    void Run(Vector3 from, Vector3 to, Vector3 s0, Vector3 s1,
             float duration, float arcHeight, Action onArrive)
    {
        StartCoroutine(Fly(from, to, s0, s1, duration, arcHeight, onArrive));
    }

    IEnumerator Fly(Vector3 from, Vector3 to, Vector3 s0, Vector3 s1,
                    float duration, float arcHeight, Action onArrive)
    {
        transform.localScale = s0;
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / duration);
            float eased = p * p * (3f - 2f * p); // smoothstep: soft start, soft landing

            Vector3 pos = Vector3.Lerp(from, to, eased);
            pos.y += Mathf.Sin(p * Mathf.PI) * arcHeight; // parabolic arc
            transform.position = pos;

            transform.localScale = Vector3.Lerp(s0, s1, eased);
            yield return null;
        }

        transform.position = to;
        transform.localScale = s1;
        if (onArrive != null) onArrive();
        Destroy(gameObject);
    }
}