using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    [Header("Timer")]
    [SerializeField] private float defaultTimerSeconds = 600f;
    // Giới hạn thời gian tối đa được cấp cho MỖI giai đoạn điều tra.
    // Giá trị này giảm một nửa sau mỗi đáp án mật mã sai và được giữ xuyên các giai đoạn.
    private float maxTimerPerStageSeconds;
    private float remainingTime;
    private bool timerRunning;
    private bool timeUpHandled;
    private int selectedChapter = 1;
    private int storyDialogueIndex;
    private bool finalChancePending;
    private bool gameLost;
    private bool gameWon;
    private bool cipherVictoryPending;
    private bool cipherDefeatPending;
    private bool endingPending;
    private string endingType = string.Empty;
    private bool resumeTimerAfterCipherWrongAnswer;
    // Đang ở màn chọn Chapter sau khi người chơi bấm Chơi mới.
    // Tạm ngăn autosave ghi đè Save cũ trước khi Chapter mới thực sự bắt đầu.
    private bool newGameSelectionPending;
    private string lastGameplayScene = "Investigation";

    public float RemainingTime => remainingTime;
    public float MaxTimerPerStageSeconds => maxTimerPerStageSeconds;
    public bool IsTimerRunning => timerRunning;
    public int SelectedChapter => selectedChapter;
    public int StoryDialogueIndex => storyDialogueIndex;
    public bool IsFinalChancePending => finalChancePending;
    public bool IsCipherVictoryPending => cipherVictoryPending;
    public bool IsCipherDefeatPending => cipherDefeatPending;
    public bool IsEndingPending => endingPending;
    public bool IsEndingWin => endingPending && (endingType == "DeductionWin" || endingType == "CipherWin");
    public string EndingType => endingType;
    public event Action<float> OnTimerUpdated;
    public event Action OnTimeUp;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        maxTimerPerStageSeconds = Mathf.Max(0f, defaultTimerSeconds);
        remainingTime = maxTimerPerStageSeconds;
    }

    private void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void Update()
    {
        if (!timerRunning) return;
        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f; timerRunning = false; SaveGame(); OnTimerUpdated?.Invoke(remainingTime);
            if (!timeUpHandled)
            {
                timeUpHandled = true; OnTimeUp?.Invoke();
                string activeScene = SceneManager.GetActiveScene().name;
                if (activeScene != "MainStory" && activeScene != "Deduction")
                    SceneManager.LoadScene("MainStory");
            }
            return;
        }
        OnTimerUpdated?.Invoke(remainingTime);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Investigation" || scene.name == "Story" ||
            scene.name == "MainStory" || scene.name == "Deduction")
            lastGameplayScene = scene.name;
        if (CaseSessionData.IsSessionStarted) SaveGame();
    }

    public void SelectChapter(int chapter) { selectedChapter = chapter; }

    // Được gọi ngay khi người chơi nhấn nút Chơi mới ở MainMenu.
    // Reset giới hạn suy luận về mặc định ngay lập tức, trước khi vào ChapterSelect.
    // Không xóa Save cũ tại đây; nếu người chơi quay lại và chọn Continue,
    // ContinueGame sẽ khôi phục lại đúng giới hạn đã lưu của lượt chơi cũ.
    public void PrepareForNewGameSelection()
    {
        newGameSelectionPending = true;
        maxTimerPerStageSeconds = Mathf.Max(0f, defaultTimerSeconds);
        remainingTime = maxTimerPerStageSeconds;
        timerRunning = false;
        timeUpHandled = false;
        resumeTimerAfterCipherWrongAnswer = false;
        OnTimerUpdated?.Invoke(remainingTime);

        Debug.Log("[NEW GAME] Đã reset giới hạn thời gian suy luận về " +
            maxTimerPerStageSeconds.ToString("F1") + " giây khi nhấn Chơi mới.");
    }

    public void StartNewTimer()
    {
        // Mỗi giai đoạn bắt đầu bằng mức tối đa hiện tại.
        // Không quay lại 10 phút nếu người chơi đã từng trả lời sai trong cùng lượt chơi.
        remainingTime = Mathf.Max(0f, maxTimerPerStageSeconds);
        timerRunning = true;
        timeUpHandled = false;
        resumeTimerAfterCipherWrongAnswer = false;
        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame();
    }

    public float LoadSavedTime() => remainingTime;

    public void ResumeTimer()
    {
        if (remainingTime <= 0f || timeUpHandled) return;
        timerRunning = true; OnTimerUpdated?.Invoke(remainingTime);
    }

    public void PauseAndSaveTimer()
    {
        timerRunning = false; SaveGame(); OnTimerUpdated?.Invoke(remainingTime);
    }

    public void SaveGame(string sceneOverride = null)
    {
        // Người chơi đã chọn Chơi mới nhưng chưa xác nhận Chapter.
        // Không ghi trạng thái timer vừa reset đè lên Save của lượt chơi cũ.
        if (newGameSelectionPending) return;
        if (gameLost || gameWon || !CaseSessionData.IsSessionStarted || CaseSessionData.CurrentCaseNumber < 1) return;
        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == "CaseIntro" || activeScene == "Investigation" || activeScene == "Story" ||
            activeScene == "MainStory" || activeScene == "Deduction")
            lastGameplayScene = activeScene;
        string targetScene = sceneOverride;
        if (string.IsNullOrEmpty(targetScene))
            targetScene = (activeScene == "MainMenu" || activeScene == "ChapterSelect" || activeScene == "CaseIntro") ? lastGameplayScene : activeScene;
        if (targetScene != "CaseIntro" && targetScene != "Investigation" && targetScene != "Story" &&
            targetScene != "MainStory" && targetScene != "Deduction")
            targetScene = "Investigation";

        GameSaveData data = new GameSaveData
        {
            chapterId = selectedChapter,
            selectedBranchId = CaseSessionData.SelectedBranchId,
            selectedKillerCharacterId = CaseSessionData.SelectedKillerCharacterId,
            currentCaseNumber = CaseSessionData.CurrentCaseNumber,
            viewingCaseNumber = CaseSessionData.ViewingCaseNumber > 0
                ? CaseSessionData.ViewingCaseNumber
                : CaseSessionData.CurrentCaseNumber,
            currentSceneName = targetScene,
            remainingTime = remainingTime,
            maxTimerPerStageSeconds = maxTimerPerStageSeconds,
            storyDialogueIndex = storyDialogueIndex,
            finalChancePending = finalChancePending
        };
        GameSessionData.WriteToSave(data);
        GameSaveManager.Save(data);
    }

    public bool ContinueGame()
    {
        if (gameLost || gameWon) return false;

        GameSaveData data = GameSaveManager.Load();
        if (data == null) return false;
        ChapterDataLoader loader = GetComponent<ChapterDataLoader>();
        if (loader == null) { Debug.LogError("[CONTINUE] GameManager thiếu ChapterDataLoader."); return false; }
        ChapterData chapter = loader.LoadCase(data.chapterId, data.currentCaseNumber);
        if (chapter == null) return false;

        selectedChapter = data.chapterId;
        if (!CaseSessionData.RestoreSession(
                chapter,
                data.selectedBranchId,
                data.currentCaseNumber,
                data.selectedKillerCharacterId))
            return false;

        GameSessionData.RestoreFromSave(data);
        newGameSelectionPending = false;

        int viewingCase = data.viewingCaseNumber;
        if (viewingCase < 1 || viewingCase > data.currentCaseNumber)
            viewingCase = data.currentCaseNumber;

        ChapterData viewingChapter = viewingCase == data.currentCaseNumber
            ? chapter
            : loader.LoadCase(data.chapterId, viewingCase);

        if (viewingChapter == null || !CaseSessionData.SetViewingCase(viewingChapter, viewingCase))
        {
            Debug.LogWarning("[CONTINUE] Không khôi phục được Case đang xem; quay về Case tiến trình hiện tại.");
            if (!CaseSessionData.SetViewingCase(chapter, data.currentCaseNumber))
                return false;
        }

        // Xác định Scene khôi phục TRƯỚC khi quyết định có chạy Timer hay không.
        // Intro là phần thiết lập cốt truyện, chưa tính thời gian suy luận.
        lastGameplayScene = string.IsNullOrEmpty(data.currentSceneName) ? "Investigation" : data.currentSceneName;
        if (lastGameplayScene != "CaseIntro" && lastGameplayScene != "Investigation" && lastGameplayScene != "Story" &&
            lastGameplayScene != "MainStory" && lastGameplayScene != "Deduction")
            lastGameplayScene = "Investigation";

        // Save cũ (Version 3/4) chưa có mức thời gian tối đa; dùng lại cấu hình mặc định.
        maxTimerPerStageSeconds = data.maxTimerPerStageSeconds > 0f
            ? data.maxTimerPerStageSeconds
            : Mathf.Max(0f, defaultTimerSeconds);
        remainingTime = Mathf.Clamp(data.remainingTime, 0f, maxTimerPerStageSeconds);
        // Continue trong Intro vẫn giữ remainingTime/maxTimer nhưng không chạy Timer.
        timerRunning = remainingTime > 0f && !string.Equals(lastGameplayScene, "CaseIntro", StringComparison.OrdinalIgnoreCase);
        timeUpHandled = remainingTime <= 0f;
        storyDialogueIndex = Mathf.Max(0, data.storyDialogueIndex);
        finalChancePending = data.finalChancePending;
        SceneManager.LoadScene(lastGameplayScene);
        return true;
    }

    // Đáp án mật mã sai: giảm một nửa GIỚI HẠN TỐI ĐA cho mỗi giai đoạn.
    // Đồng hồ hiện tại không bị chia đôi theo số giây còn lại; nó chỉ bị giới hạn
    // nếu số giây đang còn lớn hơn mức tối đa mới. Các giai đoạn sau sẽ nhận đủ mức mới.
    public void ApplyCipherWrongAnswerPenaltyAndPause()
    {
        if (gameLost || gameWon)
            return;

        resumeTimerAfterCipherWrongAnswer = timerRunning;
        timerRunning = false;

        float previousLimit = maxTimerPerStageSeconds;
        maxTimerPerStageSeconds = Mathf.Max(0f, maxTimerPerStageSeconds * 0.5f);
        remainingTime = Mathf.Min(Mathf.Max(0f, remainingTime), maxTimerPerStageSeconds);

        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame("Investigation");

        Debug.Log(
            "[CIPHER] Đáp án sai. Giới hạn mỗi giai đoạn giảm từ " +
            previousLimit.ToString("F1") + "s xuống " +
            maxTimerPerStageSeconds.ToString("F1") + "s. Thời gian giai đoạn hiện tại: " +
            remainingTime.ToString("F1") + "s. Đồng hồ tạm dừng chờ người chơi xác nhận."
        );
    }

    // Gọi khi người chơi đóng Panel báo sai.
    // Chỉ tiếp tục đồng hồ nếu trước lúc báo sai đồng hồ đang chạy.
    public void ResumeTimerAfterCipherWrongAnswer()
    {
        bool shouldResume = resumeTimerAfterCipherWrongAnswer;
        resumeTimerAfterCipherWrongAnswer = false;

        if (shouldResume && remainingTime > 0f && !timeUpHandled && !gameLost && !gameWon)
            timerRunning = true;

        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame("Investigation");
    }

    // Giải đúng Cipher và bắt được hung thủ sẽ trao huy hiệu rồi chuyển MainStory chạy Ending Cipher.
    public void WinImmediatelyFromCipher()
    {
        if (gameLost || gameWon)
            return;

        gameWon = true;
        cipherVictoryPending = true;
        cipherDefeatPending = false;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        storyDialogueIndex = 0;
        resumeTimerAfterCipherWrongAnswer = false;

        OnTimerUpdated?.Invoke(remainingTime);
        GameSaveManager.DeleteSave();

        AwardBranchBadgeIfFirstWin();
        BeginEnding("CipherWin");
    }

    // Suy luận sai ở các lượt thông thường: chỉ giảm một nửa thời gian còn lại.
    // Không kết thúc ván và không tự bật Lose Panel.
    public void ApplyWrongDeductionPenalty()
    {
        if (gameLost || gameWon) return;

        float previousTime = remainingTime;
        remainingTime = Mathf.Max(0f, remainingTime * 0.5f);
        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame("Deduction");

        Debug.Log("[DEDUCTION] Suy luận sai. Thời gian còn lại giảm từ " +
            previousTime.ToString("F1") + "s xuống " + remainingTime.ToString("F1") + "s.");
    }

    // Gọi khi giải đúng mật mã nhưng xác suất không bắt được hung thủ.
    // Mục tiêu của mật mã được ghi nhận là nạn nhân trước khi hiện Lose Panel.
    public void LoseFromCipher(string targetCharacterId)
    {
        if (gameLost || gameWon) return;

        if (!string.IsNullOrWhiteSpace(targetCharacterId))
            GameSessionData.MarkCharacterDead(selectedChapter, targetCharacterId);

        gameLost = true;
        gameWon = false;
        cipherVictoryPending = false;
        cipherDefeatPending = true;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        storyDialogueIndex = 0;
        resumeTimerAfterCipherWrongAnswer = false;
        GameSaveManager.DeleteSave();
        OnTimerUpdated?.Invoke(remainingTime);

        Debug.Log("[GAME OVER] Hung thủ đã sát hại mục tiêu thành công: " + targetCharacterId);
        BeginEnding("CipherLose");
    }

    // Người chơi chọn đúng hung thủ + vật chứng + động cơ ở màn Deduction cuối.
    // Trao huy hiệu ngay và chuyển MainStory chạy Ending Deduction.
    public void WinImmediatelyFromFinalDeduction()
    {
        if (gameLost || gameWon) return;
        gameWon = true;
        cipherVictoryPending = false;
        cipherDefeatPending = false;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        storyDialogueIndex = 0;
        resumeTimerAfterCipherWrongAnswer = false;
        GameSaveManager.DeleteSave();
        OnTimerUpdated?.Invoke(remainingTime);
        AwardBranchBadgeIfFirstWin();
        BeginEnding("DeductionWin");
    }

    // Kết thúc ván ngay khi người chơi đưa ra suy luận sai.
    // MainStory chạy hội thoại Lose rồi mới hiển thị Panel_Lose.
    public void LoseImmediately()
    {
        if (gameLost) return;

        gameLost = true;
        gameWon = false;
        cipherVictoryPending = false;
        cipherDefeatPending = false;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        storyDialogueIndex = 0;
        resumeTimerAfterCipherWrongAnswer = false;
        GameSaveManager.DeleteSave();
        OnTimerUpdated?.Invoke(remainingTime);
        Debug.Log("[GAME OVER] Người chơi đã thua do suy luận sai. Save đã bị xóa.");
        BeginEnding("DeductionLose");
    }

    private void AwardBranchBadgeIfFirstWin()
    {
        if (CaseSessionData.IsSessionStarted)
            CollectionProgress.AwardBadge(selectedChapter, CaseSessionData.SelectedBranchId);
        else
            Debug.LogWarning("[COLLECTION] Không thể xác định Branch để trao huy hiệu.");
    }

    private void BeginEnding(string resultType)
    {
        endingType = resultType;
        endingPending = true;
        timerRunning = false;
        finalChancePending = false;
        storyDialogueIndex = 0;
        resumeTimerAfterCipherWrongAnswer = false;
        Debug.Log("[ENDING] Bắt đầu luồng kết thúc: " + endingType + ". Chuyển sang MainStory.");
        SceneManager.LoadScene("MainStory");
    }

    public void ReturnToInvestigationAfterEnding()
    {
        if (!endingPending)
        {
            SceneManager.LoadScene("Investigation");
            return;
        }

        // Chỉ đóng giao diện kết thúc để người chơi xem lại dữ liệu điều tra.
        // gameWon/gameLost vẫn giữ true nên không thể tiếp tục chơi hoặc tạo Save mới.
        endingPending = false;
        endingType = string.Empty;
        timerRunning = false;
        SceneManager.LoadScene("Investigation");
    }

    // Được gọi khi người chơi bấm nút ở EndPanel sau Vụ án 4.
    // Giữ nguyên dữ liệu Case 4, chỉ mở thêm một lượt điều tra cuối cùng.
    public void BeginFinalChanceInvestigation()
    {
        ChapterDefinition config = ChapterDefinition.Load(selectedChapter, true);
        if (config == null || !CaseSessionData.IsSessionStarted || CaseSessionData.CurrentCaseNumber != config.investigationCaseCount)
        {
            Debug.LogError("[FINAL CHANCE] Chỉ có thể bắt đầu sau khi hoàn thành toàn bộ " +
                (config != null ? config.investigationCaseCount : 0) + " vụ án của Chapter.");
            return;
        }

        finalChancePending = true;
        ResetStoryDialogueIndex();
        StartNewTimer();
        SaveGame("Investigation");
        Debug.Log("[FINAL CHANCE] Đã mở lượt điều tra cuối cùng.");
    }

    // Được gọi sau khi hội thoại số 5 kết thúc, ngay trước khi vào Deduction.
    public void CompleteFinalChance()
    {
        // Giữ cờ true để DeductionController nhận biết đây là lượt suy luận cuối.
        timerRunning = false;
        SaveGame("Deduction");
        OnTimerUpdated?.Invoke(remainingTime);
        Debug.Log("[FINAL CHANCE] Hoàn tất hội thoại cuối; chuyển sang Deduction.");
    }

    public void SetStoryDialogueIndex(int index)
    {
        storyDialogueIndex = Mathf.Max(0, index);
        SaveGame("MainStory");
    }

    public int ConsumeStoryDialogueIndex()
    {
        int value = storyDialogueIndex;
        return value;
    }

    public void ResetStoryDialogueIndex() { storyDialogueIndex = 0; }

    public void BeginNewGame(int chapter)
    {
        newGameSelectionPending = false;
        gameLost = false;
        gameWon = false;
        cipherVictoryPending = false;
        cipherDefeatPending = false;
        endingPending = false;
        endingType = string.Empty;
        resumeTimerAfterCipherWrongAnswer = false;
        selectedChapter = chapter;
        GameSaveManager.DeleteSave();
        GameSessionData.ClearAllSessionData();
        CaseSessionData.ClearSession();
        // New Game / chơi lại / chuyển sang Chapter mới: khôi phục giới hạn ban đầu.
        maxTimerPerStageSeconds = Mathf.Max(0f, defaultTimerSeconds);
        remainingTime = maxTimerPerStageSeconds;
        timerRunning = false;
        timeUpHandled = false;
        storyDialogueIndex = 0;
        finalChancePending = false;
        lastGameplayScene = "Investigation";
    }

    // Chơi lại Chapter hiện tại từ đầu; CaseIntro sẽ random Branch mới.
    public void RestartCurrentChapter()
    {
        int chapter = selectedChapter;
        BeginNewGame(chapter);
        SceneManager.LoadScene("CaseIntro");
    }

    // Mở thẳng Chapter được chỉ định, không quay về màn ChapterSelect.
    public void StartChapterDirect(int chapter)
    {
        if (ChapterDefinition.Load(chapter, true) == null)
        {
            Debug.LogError("[CHAPTER] Chapter " + chapter + " chưa có cấu hình hợp lệ.");
            return;
        }

        BeginNewGame(chapter);
        SceneManager.LoadScene("CaseIntro");
    }

    private void OnApplicationPause(bool paused) { if (paused) SaveGame(); }
    private void OnApplicationQuit() { SaveGame(); }
}
