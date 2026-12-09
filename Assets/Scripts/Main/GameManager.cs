using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    [Header("Timer")]
    [SerializeField] private float defaultTimerSeconds = 300f;
    [SerializeField] private float chapterOneTimerSeconds = 300f;

    private float GetInitialStageSeconds(int chapter) => Mathf.Max(0f, chapter == 1 ? chapterOneTimerSeconds : defaultTimerSeconds);
    // Giới hạn thời gian tối đa được cấp cho MỖI giai đoạn điều tra.
    // Mỗi lần suy luận sai, giảm 50% giới hạn hiện tại; giữ mốc mới trong cả chương.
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
    private bool cipherWrongTransition;
    private bool wrongCipherNoticePending;
    public bool IsCipherWrongTransition => cipherWrongTransition;
    private bool cipherProtectionFailedTransition;
    public bool IsCipherProtectionFailedTransition => cipherProtectionFailedTransition;
    public bool IsMandatoryDeduction => finalChancePending && !gameLost && !gameWon;
    private float mandatorySaveAccumulator;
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
    public string EndingEvidenceName { get; private set; }

    // Kết quả trao huy hiệu của lần thắng hiện tại, chỉ dùng cho thông báo kết thúc.
    private bool badgeNoticePending;
    private int badgeNoticeChapter;
    private string badgeNoticeBranch;
    private bool badgeNoticeNew;

    public bool TryConsumeBadgeNotice(out int chapterId, out string branchId, out bool firstAward)
    {
        chapterId = badgeNoticeChapter;
        branchId = badgeNoticeBranch;
        firstAward = badgeNoticeNew;
        if (!badgeNoticePending) return false;
        badgeNoticePending = false;
        return true;
    }
    public event Action<float> OnTimerUpdated;
    public event Action OnTimeUp;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        maxTimerPerStageSeconds = GetInitialStageSeconds(selectedChapter);
        remainingTime = maxTimerPerStageSeconds;
    }

    private void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void Update()
    {
        if (!timerRunning || SceneTransitionManager.IsBusy) return;
        remainingTime -= IsMandatoryDeduction ? Time.unscaledDeltaTime : Time.deltaTime;
        if (IsMandatoryDeduction && remainingTime > 0f)
        {
            mandatorySaveAccumulator += Time.unscaledDeltaTime;
            if (mandatorySaveAccumulator >= 1f)
            {
                mandatorySaveAccumulator = 0f;
                SaveGame("Deduction");
            }
        }
        if (remainingTime <= 0f)
        {
            remainingTime = 0f; timerRunning = false; SaveGame(); OnTimerUpdated?.Invoke(remainingTime);
            if (!timeUpHandled)
            {
                timeUpHandled = true; OnTimeUp?.Invoke();
                string activeScene = SceneManager.GetActiveScene().name;
                if (IsMandatoryDeduction)
                    LoseChapterOneFinal();
                else if (CaseSessionData.CurrentCaseNumber >= CaseSessionData.InvestigationCaseCount)
                    BeginMandatoryDeduction();
                else if (activeScene != "MainStory")
                {
                    ResetStoryDialogueIndex();
                    SaveGame("MainStory");
                    SceneTransitionManager.Load("MainStory");
                }
            }
            return;
        }
        OnTimerUpdated?.Invoke(remainingTime);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Block accidental navigation during the mandatory minute, including Inspector callbacks.
        if (IsMandatoryDeduction && scene.name != "Deduction")
        {
            SceneTransitionManager.Load("Deduction");
            return;
        }
        if (scene.name == "Investigation" || scene.name == "Story" ||
            scene.name == "MainStory" || scene.name == "Deduction")
            lastGameplayScene = scene.name;
        if (CaseSessionData.IsSessionStarted) SaveGame();
    }

    public void SelectChapter(int chapter) { if (!IsMandatoryDeduction) selectedChapter = chapter; }

    // Được gọi ngay khi người chơi nhấn nút Chơi mới ở MainMenu.
    // Chỉ tạm dừng khi mở ChapterSelect. Reset giới hạn khi BeginNewGame thực sự chạy.
    // Không ghi đè Save cũ nếu người chơi quay lại và chọn Continue.
    public void PrepareForNewGameSelection()
    {
        if (IsMandatoryDeduction) return;
        newGameSelectionPending = true;
        timerRunning = false;
        OnTimerUpdated?.Invoke(remainingTime);

        Debug.Log("[NEW GAME] Chờ xác nhận chương mới; chưa reset giới hạn thời gian.");
    }

    public void StartNewTimer()
    {
        if (IsMandatoryDeduction) return;
        cipherWrongTransition = false;
        cipherProtectionFailedTransition = false;
        // Mỗi giai đoạn bắt đầu bằng mức tối đa hiện tại.
        // Chuyển vụ không khôi phục mức 5 phút nếu chương đã bị phạt.
        remainingTime = Mathf.Max(0f, maxTimerPerStageSeconds);
        timerRunning = true;
        timeUpHandled = false;
        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame();
    }

    public float LoadSavedTime() => remainingTime;

    public void ResumeTimer()
    {
        if (remainingTime <= 0f || timeUpHandled || gameLost || gameWon) return;
        timerRunning = true; OnTimerUpdated?.Invoke(remainingTime);
    }

    public void PauseAndSaveTimer()
    {
        if (IsMandatoryDeduction) { SaveGame("Deduction"); return; }
        timerRunning = false; SaveGame(); OnTimerUpdated?.Invoke(remainingTime);
    }

    public void SaveGame(string sceneOverride = null)
    {
        // Người chơi đã chọn Chơi mới nhưng chưa xác nhận Chapter.
        // Không ghi trạng thái timer vừa reset đè lên Save của lượt chơi cũ.
        if (newGameSelectionPending || wrongCipherNoticePending) return;
        if (IsMandatoryDeduction) sceneOverride = "Deduction";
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
            finalChancePending = finalChancePending,
            cipherWrongTransition = cipherWrongTransition,
            cipherProtectionFailedTransition = cipherProtectionFailedTransition
        };
        GameSessionData.WriteToSave(data);
        GameSaveManager.QueueSave(data);
    }

    public bool ContinueGame() => ContinueGame(null);

    public bool ContinueGame(Action onFailure)
    {
        if (gameLost || gameWon || SceneTransitionManager.IsBusy) return false;
        GameSaveData data = GameSaveManager.Load();
        if (data == null || (data.chapterId != 1 && data.chapterId != 2)) return false;
        SceneTransitionManager.Continue(data.chapterId, () => RestoreContinue(data), onFailure);
        return true;
    }

    private bool RestoreContinue(GameSaveData data)
    {
        if (gameLost || gameWon) return false;
        if (data == null) return false;
        if (data.chapterId == 1 && data.saveVersion < 9)
        { Debug.LogWarning("[CONTINUE] ID vật chứng đã thay đổi. Hãy chọn New Game."); return false; }
        ChapterDataLoader loader = GetComponent<ChapterDataLoader>();
        if (loader == null) { Debug.LogError("[CONTINUE] GameManager thiếu ChapterDataLoader."); return false; }
        ChapterData chapter = loader.LoadCase(data.chapterId, data.currentCaseNumber, data.selectedBranchId);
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
        wrongCipherNoticePending = false;

        int viewingCase = data.viewingCaseNumber;
        if (viewingCase < 1 || viewingCase > data.currentCaseNumber)
            viewingCase = data.currentCaseNumber;

        ChapterData viewingChapter = viewingCase == data.currentCaseNumber
            ? chapter
            : loader.LoadCase(data.chapterId, viewingCase, data.selectedBranchId);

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

        // Save mới giữ chính xác giới hạn sau mọi lần suy luận sai.
        // Save cũ: giữ mức đã phạt hợp lệ; mốc 200 giây cũ của C2 vẫn về 300.
        float initialLimit = GetInitialStageSeconds(data.chapterId);
        float halfLimit = initialLimit * 0.5f;
        if (data.saveVersion >= 11)
        {
            maxTimerPerStageSeconds = Mathf.Clamp(data.maxTimerPerStageSeconds, 0f, initialLimit);
        }
        else
        {
            maxTimerPerStageSeconds = data.maxTimerPerStageSeconds > 0f &&
                data.maxTimerPerStageSeconds <= halfLimit
                ? data.maxTimerPerStageSeconds : initialLimit;
        }
        remainingTime = Mathf.Clamp(data.remainingTime, 0f, maxTimerPerStageSeconds);
        // Continue trong Intro vẫn giữ remainingTime/maxTimer nhưng không chạy Timer.
        timerRunning = remainingTime > 0f && !string.Equals(lastGameplayScene, "CaseIntro", StringComparison.OrdinalIgnoreCase);
        timeUpHandled = remainingTime <= 0f;
        storyDialogueIndex = Mathf.Max(0, data.storyDialogueIndex);
        finalChancePending = data.finalChancePending;
        cipherWrongTransition = data.cipherWrongTransition;
        cipherProtectionFailedTransition = data.cipherProtectionFailedTransition;
        if (IsMandatoryDeduction)
        {
            lastGameplayScene = "Deduction";
            remainingTime = Mathf.Clamp(data.remainingTime, 0f, 60f);
            if (remainingTime <= 0f) { LoseChapterOneFinal(); return true; }
            timerRunning = true;
            timeUpHandled = false;
            mandatorySaveAccumulator = 0f;
            SceneTransitionManager.Load("Deduction");
            return true;
        }
        if (remainingTime <= 0f &&
            lastGameplayScene != "CaseIntro" && lastGameplayScene != "MainStory")
        {
            if (CaseSessionData.CurrentCaseNumber >= CaseSessionData.InvestigationCaseCount)
                BeginMandatoryDeduction();
            else
            {
                ResetStoryDialogueIndex();
                SaveGame("MainStory");
                SceneTransitionManager.Load("MainStory");
            }
            return true;
        }
        SceneTransitionManager.Load(lastGameplayScene);
        return true;
    }

    // Cả hai chương: giải sai làm kết thúc ngay lượt hiện tại, không giảm giới hạn timer.
    public void AdvanceAfterWrongCipher()
    {
        if (PrepareWrongCipherNotice())
            CompleteWrongCipherNotice();
    }

    // Commit kết quả trước khi hiển thị thông báo, tránh trừ phạt hai lần.
    public bool PrepareWrongCipherNotice()
    {
        if (gameLost || gameWon || endingPending ||
            timeUpHandled || wrongCipherNoticePending || !CaseSessionData.IsSessionStarted)
            return false;

        remainingTime = 0f;
        timerRunning = false;
        timeUpHandled = true;
        cipherWrongTransition = true;
        cipherProtectionFailedTransition = false;
        GameSessionData.RecordCipherOutcome(CaseSessionData.CurrentCaseNumber, "Wrong");
        ResetStoryDialogueIndex();
        OnTimerUpdated?.Invoke(remainingTime);
        if (CaseSessionData.CurrentCaseNumber >= CaseSessionData.InvestigationCaseCount)
            GameSaveManager.DeleteSave();
        else
            SaveGame("MainStory");

        wrongCipherNoticePending = true;
        return true;
    }

    public void CompleteWrongCipherNotice()
    {
        if (!wrongCipherNoticePending) return;
        wrongCipherNoticePending = false;
        if (gameLost || gameWon) return;
        if (CaseSessionData.CurrentCaseNumber >= CaseSessionData.InvestigationCaseCount)
        {
            LoseChapterOneFinal();
            return;
        }
        SceneTransitionManager.Load("MainStory");
    }

    // Vụ 4 chính là cơ hội cuối; chỉ thêm 60 giây trong Deduction, không thêm lượt điều tra.
    public void BeginMandatoryDeduction()
    {
        if (gameLost || gameWon || endingPending ||
            !CaseSessionData.IsSessionStarted ||
            CaseSessionData.CurrentCaseNumber != CaseSessionData.InvestigationCaseCount ||
            IsMandatoryDeduction) return;
        finalChancePending = true;
        remainingTime = 60f;
        timerRunning = true;
        timeUpHandled = false;
        mandatorySaveAccumulator = 0f;
        ResetStoryDialogueIndex();
        SaveGame("Deduction");
        OnTimerUpdated?.Invoke(remainingTime);
        SceneTransitionManager.Load("Deduction");
    }

    public void ContinueAfterCipherProtectionFailure()
    {
        if (gameLost || gameWon || endingPending || timeUpHandled ||
            !CaseSessionData.IsSessionStarted) return;
        if (CaseSessionData.CurrentCaseNumber > 2) return;
        remainingTime = 0f;
        timerRunning = false;
        timeUpHandled = true;
        cipherWrongTransition = false;
        cipherProtectionFailedTransition = true;
        GameSessionData.RecordCipherOutcome(CaseSessionData.CurrentCaseNumber, "ProtectionFailed");
        ResetStoryDialogueIndex();
        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame("MainStory");
        SceneTransitionManager.Load("MainStory");
    }

    public void LoseChapterOneFinal()
    {
        if (gameLost || gameWon) return;
        gameLost = true;
        string finalTarget = CaseSessionData.GetDeadCharacterAfterCase(CaseSessionData.InvestigationCaseCount);
        if (!string.IsNullOrWhiteSpace(finalTarget))
            GameSessionData.MarkCharacterDead(selectedChapter, finalTarget);
        gameWon = false;
        cipherVictoryPending = false;
        cipherDefeatPending = false;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        remainingTime = 0f;
        ResetStoryDialogueIndex();
        GameSaveManager.DeleteSave();
        OnTimerUpdated?.Invoke(remainingTime);
        BeginEnding("FinalLose");
    }

    // Mỗi lần suy luận sai chia đôi giới hạn hiện tại: 300 -> 150 -> 75 -> 37.5...
    // Không cấp thêm giây nếu thời gian còn lại thấp hơn giới hạn mới.
    private void ApplyChapterHalfTimeLimit()
    {
        maxTimerPerStageSeconds *= 0.5f;
        remainingTime = Mathf.Clamp(remainingTime, 0f, maxTimerPerStageSeconds);
    }

    public void ApplyCipherWrongAnswerPenaltyAndPause()
    {
        AdvanceAfterWrongCipher();
    }

    // Gọi khi người chơi đóng Panel báo sai.
    // Chỉ tiếp tục đồng hồ nếu trước lúc báo sai đồng hồ đang chạy.
    public void ResumeTimerAfterCipherWrongAnswer()
    {
        // Wrong cipher now advances the case in both chapters.
    }

    // Giải đúng Cipher và bắt được hung thủ sẽ trao huy hiệu rồi chuyển MainStory chạy Ending Cipher.
    public void WinImmediatelyFromCipher()
    {
        if (gameLost || gameWon)
            return;

        GameSessionData.RecordCipherOutcome(CaseSessionData.CurrentCaseNumber, "Caught");
        gameWon = true;
        cipherVictoryPending = true;
        cipherDefeatPending = false;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        storyDialogueIndex = 0;

        OnTimerUpdated?.Invoke(remainingTime);
        GameSaveManager.DeleteSave();

        AwardBranchBadgeIfFirstWin();
        BeginEnding("CipherWin");
    }

    // Suy luận sai ở lượt thông thường: giảm mốc thời gian của cả chương.
    // Mỗi lần sai tiếp tục chia đôi mốc hiện tại; các lượt sau dùng mốc mới.
    public void ApplyWrongDeductionPenalty()
    {
        if (gameLost || gameWon || IsMandatoryDeduction) return;

        float previousLimit = maxTimerPerStageSeconds;
        ApplyChapterHalfTimeLimit();
        OnTimerUpdated?.Invoke(remainingTime);
        SaveGame("Deduction");

        Debug.Log("[DEDUCTION] Suy luận sai. Mốc thời gian: " +
            previousLimit.ToString("F1") + "s -> " + maxTimerPerStageSeconds.ToString("F1") +
            "s. Thời gian còn lại: " + remainingTime.ToString("F1") + "s.");
    }

    // Giải đúng nhưng không bắt được hung thủ: tiếp tục sang vụ án kế tiếp.
    public void LoseFromCipher(string targetCharacterId)
    {
        ContinueAfterCipherProtectionFailure();
    }

    // Người chơi chọn đúng hung thủ + vật chứng + động cơ ở màn Deduction cuối.
    // Trao huy hiệu ngay và chuyển MainStory chạy Ending Deduction.
    public void WinImmediatelyFromFinalDeduction() => WinImmediatelyFromFinalDeduction(null);

    public void WinImmediatelyFromFinalDeduction(string evidenceName)
    {
        if (gameLost || gameWon) return;
        EndingEvidenceName = evidenceName;
        gameWon = true;
        cipherVictoryPending = false;
        cipherDefeatPending = false;
        timerRunning = false;
        timeUpHandled = true;
        finalChancePending = false;
        storyDialogueIndex = 0;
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
        GameSaveManager.DeleteSave();
        OnTimerUpdated?.Invoke(remainingTime);
        Debug.Log("[GAME OVER] Người chơi đã thua do suy luận sai. Save đã bị xóa.");
        BeginEnding("DeductionLose");
    }

    private void AwardBranchBadgeIfFirstWin()
    {
        badgeNoticePending = false;
        string branch = CaseSessionData.SelectedBranchId;
        if (!CaseSessionData.IsSessionStarted || CollectionProgress.GetBadgeIndex(selectedChapter, branch) < 0)
        {
            Debug.LogWarning("[COLLECTION] Không thể xác định Branch để trao huy hiệu.");
            return;
        }

        bool firstAward = CollectionProgress.AwardBadge(selectedChapter, branch);
        if (!CollectionProgress.HasBadge(selectedChapter, branch)) return;
        badgeNoticeChapter = selectedChapter;
        badgeNoticeBranch = branch;
        badgeNoticeNew = firstAward;
        badgeNoticePending = true;
    }

    private void BeginEnding(string resultType)
    {
        endingType = resultType;
        endingPending = true;
        timerRunning = false;
        finalChancePending = false;
        storyDialogueIndex = 0;
        Debug.Log("[ENDING] Bắt đầu luồng kết thúc: " + endingType + ". Chuyển sang MainStory.");
        SceneTransitionManager.Load("MainStory");
    }

    public void ReturnToInvestigationAfterEnding()
    {
        if (!endingPending)
        {
            SceneTransitionManager.Load("Investigation");
            return;
        }

        // Chỉ đóng giao diện kết thúc để người chơi xem lại dữ liệu điều tra.
        // gameWon/gameLost vẫn giữ true nên không thể tiếp tục chơi hoặc tạo Save mới.
        endingPending = false;
        endingType = string.Empty;
        timerRunning = false;
        SceneTransitionManager.Load("Investigation");
    }

    // Được gọi khi người chơi bấm nút ở EndPanel sau Vụ án 4.
    // Giữ nguyên dữ liệu Case 4, chỉ mở thêm một lượt điều tra cuối cùng.
    public void BeginFinalChanceInvestigation()
    {
        BeginMandatoryDeduction();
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
        if (IsMandatoryDeduction) return;
        newGameSelectionPending = false;
        gameLost = false;
        gameWon = false;
        cipherVictoryPending = false;
        cipherDefeatPending = false;
        endingPending = false;
        endingType = string.Empty;
        selectedChapter = chapter;
        wrongCipherNoticePending = false;
        cipherWrongTransition = false;
        cipherProtectionFailedTransition = false;
        mandatorySaveAccumulator = 0f;
        GameSaveManager.DeleteSave();
        GameSessionData.ClearAllSessionData();
        CaseSessionData.ClearSession();
        // New Game / chơi lại / chuyển sang Chapter mới: khôi phục giới hạn ban đầu.
        EndingEvidenceName = null;
        badgeNoticePending = false;
        badgeNoticeChapter = 0;
        badgeNoticeBranch = null;
        badgeNoticeNew = false;
        maxTimerPerStageSeconds = GetInitialStageSeconds(chapter);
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
        if (IsMandatoryDeduction) return;
        SceneTransitionManager.NewChapter(chapter, () =>
        {
            BeginNewGame(chapter);
            return true;
        });
    }

    // Mở thẳng Chapter được chỉ định, không quay về màn ChapterSelect.
    public void StartChapterDirect(int chapter)
    {
        if (ChapterDefinition.Load(chapter, true) == null)
        {
            Debug.LogError("[CHAPTER] Chapter " + chapter + " chưa có cấu hình hợp lệ.");
            return;
        }

        if (IsMandatoryDeduction) return;
        SceneTransitionManager.NewChapter(chapter, () =>
        {
            BeginNewGame(chapter);
            return true;
        });
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        if (!SceneTransitionManager.IsBusy) SaveGame();
        GameSaveManager.FlushPending();
    }

    private void OnApplicationQuit()
    {
        if (!SceneTransitionManager.IsBusy) SaveGame();
        GameSaveManager.FlushPending();
    }
}
