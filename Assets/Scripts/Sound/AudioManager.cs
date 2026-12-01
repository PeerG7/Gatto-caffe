using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;

    [Header("Audio Source")]
    public AudioSource audioSource;

    [Header("SFX Source (แยกจาก BGM)")]
    public AudioSource sfxSource;   // ✅ ใช้เล่น SFX ทั่วไป (สร้างอัตโนมัติถ้าไม่ใส่)

    [Header("Music")]
    public AudioClip menuMusic;
    public AudioClip gameMusic;                 // เพลงเกมปัจจุบัน (อัปเดตอัตโนมัติตอนสุ่ม / ใช้เป็นตัวสำรอง)

    [Header("Game Music Playlist (สุ่ม)")]
    [Tooltip("ลากเพลงเกม 3 เพลงใส่ที่นี่ — จะสุ่มทุกครั้งที่เข้า GameScene")]
    public AudioClip[] gameMusicList;
    private int lastGameMusicIndex = -1;        // กันสุ่มซ้ำเพลงเดิมติดกัน

    [Header("SFX Clips")]
    public AudioClip sfxMeow;           // 1. แมวร้องตอนเรียกเข้าร้าน
    public AudioClip sfxAngry;          // 2. แมวโกรธออกร้านโดยไม่ได้รับอาหาร
    public AudioClip sfxSitDown;        // 3. แมวมาถึงเก้าอี้แล้วนั่งลง
    public AudioClip sfxComplete;       // 4. หลอดอาหาร / เครื่องดื่มเต็ม
    public AudioClip sfxCoin;           // 5. ได้รับเงินจากแมว
    public AudioClip sfxEndOfDay;       // 6. ประกาศจบวัน
    public AudioClip sfxCathappy;
    public AudioClip sfxCatsad;
    public AudioClip sfxWantsFood;        // 7. แมวต้องการอาหาร (default — แมวทั่วไป)
    public AudioClip sfxPlaceFurniture;   // 8. วางเฟอร์นิเจอร์ (put_table.mp3)
    public AudioClip sfxCollectFurniture; // 9. เก็บเฟอร์นิเจอร์ (collect_table.mp3)
    public AudioClip sfxComputerOpen;     // 10. เปิดคอม (กด E ที่คอม)
    public AudioClip sfxPaperFold;        // 11. เสียงพับกระดาษ (สมุด)
    public AudioClip sfxBookClose;        // 12. เสียงปิดสมุด (กด Exit / Esc)

    [Header("Random SFX Lists (ใส่หลายเสียงได้ — จะสุ่ม 1 เสียงทุกครั้ง ไม่ซ้ำเสียงเดิมติดกัน)")]
    [Tooltip("ถ้า List ว่าง จะใช้เสียงเดี่ยวด้านบนแทน (sfxMeow / sfxAngry / sfxCathappy / sfxCatsad / sfxWantsFood)")]
    public AudioClip[] sfxMeowList;         // แมวร้องตอนถูกเรียกเข้าร้าน
    public AudioClip[] sfxAngryList;        // แมวโกรธ
    public AudioClip[] sfxCathappyList;     // แมวดีใจ
    public AudioClip[] sfxCatsadList;       // แมวเศร้า
    public AudioClip[] sfxWantsFoodList;    // แมวต้องการอาหาร
    private int lastMeowIndex = -1;
    private int lastAngryIndex = -1;
    private int lastCathappyIndex = -1;
    private int lastCatsadIndex = -1;
    private int lastWantsFoodIndex = -1;

    [Header("Carry Cat SFX")]
    [Tooltip("เสียงอุ้มแมว — ลากใส่ 3 เสียง จะสุ่มเล่น 1 เสียงทุกครั้งที่อุ้ม (ไม่ซ้ำเสียงเดิมติดกัน)")]
    public AudioClip[] sfxPickUpCatList;
    private int lastPickUpCatIndex = -1;
    [Tooltip("เสียงวางแมว (เสียงเดียว)")]
    public AudioClip sfxPutDownCat;

    [Header("Serve Food SFX")]
    [Tooltip("เสียงหลังให้อาหารแมวสำเร็จ (give_food.mp3)")]
    public AudioClip sfxServeFood;

    [Header("Fade Settings")]
    [Range(0.1f, 3f)] public float fadeDuration = 1f;
    [Range(0f, 1f)] public float maxVolume = 1f;

    [Header("End-of-Day Fade Settings")]
    [Tooltip("ความนานของ BGM fade-out ตอนใกล้จบวัน (วินาที)")]
    [Range(1f, 15f)] public float endOfDayFadeDuration = 5f;

    [Header("Scene Names (ต้องตรงกับใน Build Settings)")]
    public string mainMenuSceneName = "MainMenu";
    public string gameSceneName = "GameScene";

    // ── Singleton ────────────────────────────────────────
    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;

            // ✅ สร้าง sfxSource อัตโนมัติถ้าไม่ได้ลากใส่ใน Inspector
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
                sfxSource.playOnAwake = false;
            }
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ── Auto-play เพลงตาม Scene ──────────────────────────
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;

        if (scene.name == mainMenuSceneName)
        {
            if (audioSource.clip != menuMusic)
                CrossfadeTo(menuMusic);
            else if (!audioSource.isPlaying)
                PlayMusicWithFadeIn(menuMusic);
        }
        else if (scene.name == gameSceneName)
        {
            // ✅ ถ้าสุ่มและเล่นมาตั้งแต่หน้าเมนูแล้ว ไม่ต้องสุ่มซ้ำ
            if (gameMusicPreselected)
            {
                gameMusicPreselected = false;
                return;
            }

            // กรณีเข้า GameScene ทางอื่น (เช่น เปิดเล่นจาก Editor) ให้สุ่มตามเดิม
            AudioClip pick = PickRandomGameMusic();
            CrossfadeTo(pick);
        }
    }

    // ── Random Game Music ────────────────────────────────

    /// <summary>สุ่มเพลงเกมจาก gameMusicList (ไม่ซ้ำเพลงเดิมติดกัน)</summary>
    AudioClip PickRandomGameMusic()
    {
        // ถ้าไม่ได้ใส่ list ให้ใช้ gameMusic เดิม
        if (gameMusicList == null || gameMusicList.Length == 0)
            return gameMusic;

        if (gameMusicList.Length == 1)
        {
            lastGameMusicIndex = 0;
            gameMusic = gameMusicList[0];
            return gameMusic;
        }

        int index;
        do
        {
            index = Random.Range(0, gameMusicList.Length);
        } while (index == lastGameMusicIndex);

        lastGameMusicIndex = index;
        gameMusic = gameMusicList[index];   // อัปเดตเพลงปัจจุบัน
        return gameMusic;
    }

    private bool gameMusicPreselected = false;   // เลือกเพลงเกมไว้แล้วจากหน้าเมนู

    /// <summary>สุ่มเพลงเกม แล้ว Crossfade ไปเลย (ใช้ตอนกด New Game / Play จากเมนู)</summary>
    public void CrossfadeToRandomGameMusic(System.Action onComplete = null)
    {
        AudioClip pick = PickRandomGameMusic();
        gameMusicPreselected = true;
        CrossfadeTo(pick, onComplete);
    }

    // ── Public BGM API ───────────────────────────────────

    public void PlayMusic(AudioClip clip)
    {
        if (audioSource.clip == clip) return;
        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.volume = maxVolume;
        audioSource.Play();
    }

    public void PlayMusicWithFadeIn(AudioClip clip)
    {
        if (audioSource.clip == clip && audioSource.isPlaying) return;
        StopAllCoroutines();
        StartCoroutine(FadeInRoutine(clip));
    }

    public void CrossfadeTo(AudioClip clip, System.Action onComplete = null)
    {
        StopAllCoroutines();
        StartCoroutine(CrossfadeRoutine(clip, onComplete));
    }

    public void StopWithFadeOut(System.Action onComplete = null)
    {
        StopAllCoroutines();
        StartCoroutine(FadeOutRoutine(onComplete));
    }

    /// <summary>
    /// เรียกเมื่อใกล้จบวัน — BGM ค่อยๆ fade out ตาม endOfDayFadeDuration
    /// จากนั้นเล่น sfxEndOfDay อัตโนมัติ
    /// </summary>
    public void PlayEndOfDaySequence()
    {
        StopAllCoroutines();
        StartCoroutine(EndOfDayRoutine());
    }

    /// <summary>เรียกเมื่อกด Next Day — สุ่มเพลงเกมใหม่แล้ว fade in</summary>
    public void ResumeGameMusic()
    {
        StopAllCoroutines();
        StartCoroutine(FadeInRoutine(PickRandomGameMusic()));
        // ถ้าอยากให้ Next Day เล่นเพลงเดิมต่อ ไม่สุ่มใหม่ ให้เปลี่ยนเป็น:
        // StartCoroutine(FadeInRoutine(gameMusic));
    }

    // ── Public SFX API ───────────────────────────────────

    /// <summary>แมวร้องตอนถูกเรียกเข้าร้าน</summary>
    public void PlayMeow() => PlayRandomSFX(sfxMeowList, sfxMeow, ref lastMeowIndex);

    /// <summary>แมวโกรธออกร้านโดยไม่ได้รับอาหาร</summary>
    public void PlayAngry() => PlayRandomSFX(sfxAngryList, sfxAngry, ref lastAngryIndex);

    /// <summary>แมวมาถึงเก้าอี้แล้วนั่งลง</summary>
    public void PlaySitDown() => PlaySFX(sfxSitDown);

    /// <summary>หลอดอาหาร / เครื่องดื่มเต็ม</summary>
    public void PlayComplete() => PlaySFX(sfxComplete);

    /// <summary>ได้รับเงินจากแมว</summary>
    public void PlayCoin() => PlaySFX(sfxCoin);

    /// <summary>เสียงประกาศจบวัน</summary>
    public void PlayEndOfDay() => PlaySFX(sfxEndOfDay);

    /// <summary>หลังแมวได้อาหาร</summary>
    public void Cathappy() => PlayRandomSFX(sfxCathappyList, sfxCathappy, ref lastCathappyIndex);

    /// <summary>หลังแมวไม่ได้อาหาร</summary>
    public void Catsad() => PlayRandomSFX(sfxCatsadList, sfxCatsad, ref lastCatsadIndex);

    /// <summary>แมว (ทั่วไป) ต้องการอาหาร — ใช้เป็นค่า default เวลา NPC ตัวใดไม่ได้ตั้งเสียงเฉพาะตัวไว้</summary>
    public void PlayWantsFood() => PlayRandomSFX(sfxWantsFoodList, sfxWantsFood, ref lastWantsFoodIndex);

    /// <summary>วางเฟอร์นิเจอร์สำเร็จ</summary>
    public void PlayPlaceFurniture() => PlaySFX(sfxPlaceFurniture);

    /// <summary>เก็บเฟอร์นิเจอร์</summary>
    public void PlayCollectFurniture() => PlaySFX(sfxCollectFurniture);

    /// <summary>เปิดคอมร้านค้า</summary>
    public void PlayComputerOpen() => PlaySFX(sfxComputerOpen);

    /// <summary>เล่นเสียงที่ส่งเข้ามาโดยตรง (ใช้กับเสียงเฉพาะตัว เช่น วัตถุดิบแต่ละชนิด)</summary>
    public void PlaySFXClip(AudioClip clip) => PlaySFX(clip);

    /// <summary>เสียงพับกระดาษ (สมุด)</summary>
    public void PlayPaperFold() => PlaySFX(sfxPaperFold);

    /// <summary>เสียงปิดสมุด</summary>
    public void PlayBookClose() => PlaySFX(sfxBookClose);

    /// <summary>อุ้มแมวขึ้นตัว — สุ่ม 1 เสียงจาก sfxPickUpCatList (ไม่ซ้ำเสียงเดิมติดกัน)</summary>
    public void PlayPickUpCat()
    {
        if (sfxPickUpCatList == null || sfxPickUpCatList.Length == 0) return;

        int index = Random.Range(0, sfxPickUpCatList.Length);
        if (sfxPickUpCatList.Length > 1 && index == lastPickUpCatIndex)
            index = (index + 1) % sfxPickUpCatList.Length;

        lastPickUpCatIndex = index;
        PlaySFX(sfxPickUpCatList[index]);
    }

    /// <summary>วางแมวลง</summary>
    public void PlayPutDownCat() => PlaySFX(sfxPutDownCat);

    /// <summary>ให้อาหารแมวสำเร็จ</summary>
    public void PlayServeFood() => PlaySFX(sfxServeFood);

    void PlaySFX(AudioClip clip)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip);
    }

    /// <summary>
    /// สุ่มเล่น 1 เสียงจาก list (ไม่ซ้ำเสียงเดิมติดกัน)
    /// ถ้า list ว่าง หรือช่องที่สุ่มได้ไม่มีเสียง → ใช้เสียงเดี่ยว (fallback) แทน
    /// </summary>
    void PlayRandomSFX(AudioClip[] list, AudioClip fallback, ref int lastIndex)
    {
        if (list == null || list.Length == 0)
        {
            PlaySFX(fallback);
            return;
        }

        int index = Random.Range(0, list.Length);
        if (list.Length > 1 && index == lastIndex)
            index = (index + 1) % list.Length;

        lastIndex = index;
        AudioClip clip = list[index];
        PlaySFX(clip != null ? clip : fallback);
    }

    // ── Coroutines ───────────────────────────────────────

    IEnumerator FadeInRoutine(AudioClip clip)
    {
        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.volume = 0f;
        audioSource.Play();

        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(0f, maxVolume, t / fadeDuration);
            yield return null;
        }
        audioSource.volume = maxVolume;
    }

    IEnumerator FadeOutRoutine(System.Action onComplete)
    {
        float startVolume = audioSource.volume;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, 0f, t / fadeDuration);
            yield return null;
        }

        audioSource.volume = 0f;
        audioSource.Stop();
        onComplete?.Invoke();
    }

    IEnumerator CrossfadeRoutine(AudioClip newClip, System.Action onComplete)
    {
        float startVolume = audioSource.volume;
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, 0f, t / fadeDuration);
            yield return null;
        }
        audioSource.Stop();

        audioSource.clip = newClip;
        audioSource.loop = true;
        audioSource.volume = 0f;
        audioSource.Play();

        t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(0f, maxVolume, t / fadeDuration);
            yield return null;
        }
        audioSource.volume = maxVolume;
        onComplete?.Invoke();
    }

    // ✅ Fade BGM ออกช้าๆ ด้วย endOfDayFadeDuration แล้วเล่น sfxEndOfDay
    IEnumerator EndOfDayRoutine()
    {
        float startVolume = audioSource.volume;
        float t = 0f;
        while (t < endOfDayFadeDuration)
        {
            t += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, 0f, t / endOfDayFadeDuration);
            yield return null;
        }
        audioSource.volume = 0f;
        audioSource.Stop();

        // เล่นเสียงจบวัน
        PlayEndOfDay();
    }
}