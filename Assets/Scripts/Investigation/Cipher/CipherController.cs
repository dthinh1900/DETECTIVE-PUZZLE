using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CipherController : MonoBehaviour
{
    [Header("Danh sách mật mã")]
    [SerializeField] private Transform cipherListContent;
    [SerializeField] private GameObject cipherButtonPrefab;

    [Header("Chi tiết mật mã")]
    [SerializeField] private Image cipherPreviewImage;
    [SerializeField] private TMP_Text targetStatusText;

    [Header("Nhập đáp án - chỉ hiện cho mật mã hiện tại")]
    [SerializeField] private GameObject answerArea;
    [SerializeField] private TMP_InputField answerInput;
    [SerializeField] private Button checkAnswerButton;

    [Header("Thông báo khi nhập sai")]
    [SerializeField] private GameObject wrongAnswerPanel;
    [SerializeField] private Button continueAfterWrongButton;
    [SerializeField] private TMP_Text wrongAnswerDescription;

    [Header("Tuỳ chỉnh danh sách")]
    [SerializeField] private float entrySpacing = 8f;

    private List<CipherEntryData> branchCiphers = new List<CipherEntryData>();
    private CipherEntryData selectedCipher;
    private bool checkListenerAdded;
    private bool continueListenerAdded;
    private bool wrongNoticeOpen;
    private bool advanceAfterNotice;

    private void Awake()
    {
        if (checkAnswerButton != null && !checkListenerAdded)
        {
            checkAnswerButton.onClick.AddListener(CheckAnswer);
            checkListenerAdded = true;
        }

        if (continueAfterWrongButton != null && !continueListenerAdded)
        {
            continueAfterWrongButton.onClick.AddListener(OnContinueAfterWrongAnswer);
            continueListenerAdded = true;
        }

        if (wrongAnswerPanel != null)
            wrongAnswerPanel.SetActive(false);
    }

    private void OnEnable()
    {
        RefreshPanel();
    }

    private void OnDestroy()
    {
        if (checkAnswerButton != null && checkListenerAdded)
            checkAnswerButton.onClick.RemoveListener(CheckAnswer);

        if (continueAfterWrongButton != null && continueListenerAdded)
            continueAfterWrongButton.onClick.RemoveListener(OnContinueAfterWrongAnswer);
    }

    public void RefreshPanel()
    {
        if (wrongNoticeOpen) return;
        if (GameManager.Instance == null || ChapterDefinition.Load(GameManager.Instance.SelectedChapter, true) == null)
        {
            ShowEmptyState("Chapter hiện tại chưa có cấu hình mật mã hợp lệ.");
            return;
        }

        if (!CaseSessionData.IsSessionStarted || string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId))
        {
            ShowEmptyState("Chưa có phiên điều tra hoặc chưa xác định Branch.");
            return;
        }

        int chapterId = GameManager.Instance.SelectedChapter;
        branchCiphers = CipherDataLoader.GetCiphersForBranch(chapterId, CaseSessionData.SelectedBranchId);
        List<CipherEntryData> collected = new List<CipherEntryData>();

        foreach (CipherEntryData cipher in branchCiphers)
        {
            if (cipher != null && GameSessionData.IsCipherCollected(cipher.cipherId))
                collected.Add(cipher);
        }

        BuildCipherList(collected);

        if (collected.Count == 0)
        {
            selectedCipher = null;
            ShowEmptyState("Bạn chưa thu thập được mật mã nào.");
            return;
        }

        string preferredId = GameSessionData.ActiveCipherId;
        CipherEntryData preferred = collected.Find(c => c.cipherId == preferredId);
        SelectCipher(preferred != null ? preferred.cipherId : collected[collected.Count - 1].cipherId);
    }

    private void BuildCipherList(List<CipherEntryData> collected)
    {
        if (cipherListContent == null)
        {
            Debug.LogError("[CIPHER UI] Chưa gán Cipher List Content trong Inspector.");
            return;
        }

        for (int i = cipherListContent.childCount - 1; i >= 0; i--)
        {
            GameObject oldEntry = cipherListContent.GetChild(i).gameObject;
            oldEntry.SetActive(false);
            Destroy(oldEntry);
        }

        VerticalLayoutGroup layout = cipherListContent.GetComponent<VerticalLayoutGroup>();
        if (layout == null)
            layout = cipherListContent.gameObject.AddComponent<VerticalLayoutGroup>();

        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = entrySpacing;
        layout.padding = new RectOffset(8, 12, 8, 8);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = cipherListContent.GetComponent<ContentSizeFitter>();
        if (fitter == null)
            fitter = cipherListContent.gameObject.AddComponent<ContentSizeFitter>();

        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform contentRect = cipherListContent as RectTransform;
        if (contentRect != null)
        {
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, contentRect.sizeDelta.y);
        }

        ScrollRect scroll = cipherListContent.GetComponentInParent<ScrollRect>();
        if (scroll != null)
        {
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
        }

        if (cipherButtonPrefab == null)
        {
            Debug.LogError("[CIPHER UI] Chưa gán Cipher Button Prefab trong Inspector.");
            return;
        }

        foreach (CipherEntryData cipher in collected)
            CreateCipherEntryButton(cipher);
    }

    private void CreateCipherEntryButton(CipherEntryData cipher)
    {
        // Giao diện, sprite, font và kích thước do Prefab quyết định.
        GameObject entry = Instantiate(cipherButtonPrefab, cipherListContent, false);
        entry.name = "CipherEntry_" + cipher.cipherId;
        Button button = entry.GetComponent<Button>();
        TMP_Text title = FindEntryText(entry.transform, "Text_CipherTitle");
        TMP_Text status = FindEntryText(entry.transform, "Text_CipherStatus");
        if (button == null || title == null || status == null)
        {
            Debug.LogError("[CIPHER UI] CipherButton cần Button, Text_CipherTitle và Text_CipherStatus.");
            entry.SetActive(false);
            Destroy(entry);
            return;
        }

        title.text = BuildEntryTitle(cipher);
        status.text = BuildEntryStatus(cipher);
        button.onClick.AddListener(() => SelectCipher(cipher.cipherId));
        entry.SetActive(true);
    }

    private static TMP_Text FindEntryText(Transform entry, string childName)
    {
        Transform child = entry.Find(childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private static string BuildEntryTitle(CipherEntryData cipher)
    {
        return "MẬT MÃ " + (cipher.caseNumber + 1).ToString("00", CultureInfo.InvariantCulture);
    }

    private string BuildEntryStatus(CipherEntryData cipher)
    {
        if (GameSessionData.IsCharacterDead(GameManager.Instance.SelectedChapter, cipher.targetCharacterId))
            return "Mục tiêu: " + CipherDataLoader.GetCharacterDisplayName(GameManager.Instance.SelectedChapter, cipher.targetCharacterId) + "\nĐã bị sát hại";
        if (GameSessionData.IsCipherSolved(cipher.cipherId))
            return "Đã giải mã";
        if (string.Equals(cipher.cipherId, GameSessionData.ActiveCipherId, StringComparison.OrdinalIgnoreCase))
            return "Mật mã hiện tại";
        return "Đã lưu trong hồ sơ";
    }

    public void SelectCipher(string cipherId)
    {
        if (wrongNoticeOpen) return;
        selectedCipher = branchCiphers.Find(c => c != null && c.cipherId == cipherId);
        if (selectedCipher == null || !GameSessionData.IsCipherCollected(cipherId))
        {
            ShowEmptyState("Không tìm thấy mật mã đã thu thập.");
            return;
        }

        Sprite sprite = CipherDataLoader.LoadCipherImage(GameManager.Instance.SelectedChapter, selectedCipher);
        if (cipherPreviewImage != null)
        {
            cipherPreviewImage.sprite = sprite;
            cipherPreviewImage.preserveAspect = true;
            cipherPreviewImage.gameObject.SetActive(sprite != null);
        }

        bool targetDead = GameSessionData.IsCharacterDead(GameManager.Instance.SelectedChapter, selectedCipher.targetCharacterId);
        bool solved = GameSessionData.IsCipherSolved(selectedCipher.cipherId);
        bool active = string.Equals(selectedCipher.cipherId, GameSessionData.ActiveCipherId,
            StringComparison.OrdinalIgnoreCase);

        if (targetStatusText != null)
        {
            string targetName = CipherDataLoader.GetCharacterDisplayName(selectedCipher.targetCharacterId);
            if (targetDead)
                targetStatusText.text = targetName + "\nĐÃ BỊ SÁT HẠI";
            else if (solved)
                targetStatusText.text = "Mục tiêu đã được xác định: " + targetName;
            else if (!string.IsNullOrWhiteSpace(selectedCipher.description))
                targetStatusText.text = selectedCipher.description;
            else if (active)
                targetStatusText.text = "Mật mã hiện tại - hãy giải mã để xác định mục tiêu.";
            else
                targetStatusText.text = "Mật mã đã lưu trong hồ sơ.";

            // Giữ RectTransform hiện tại; cho mô tả dài tự co chữ trong khung.
            {
                targetStatusText.enableAutoSizing = true;
                targetStatusText.fontSizeMin = 18f;
                targetStatusText.fontSizeMax = 30f;
            }
        }

        bool canAnswer = active && !solved && !targetDead;
        if (answerArea != null)
            answerArea.SetActive(canAnswer);
        if (answerInput != null)
            answerInput.text = string.Empty;

        RefreshEntryLabels();
    }

    private void RefreshEntryLabels()
    {
        if (cipherListContent == null) return;

        foreach (Transform child in cipherListContent)
        {
            if (!child.gameObject.activeSelf) continue;
            CipherEntryData cipher = branchCiphers.Find(c =>
                c != null && child.name == "CipherEntry_" + c.cipherId);
            if (cipher == null) continue;

            TMP_Text title = FindEntryText(child, "Text_CipherTitle");
            TMP_Text status = FindEntryText(child, "Text_CipherStatus");
            if (title != null) title.text = BuildEntryTitle(cipher);
            if (status != null) status.text = BuildEntryStatus(cipher);

            bool selected = selectedCipher != null &&
                string.Equals(selectedCipher.cipherId, cipher.cipherId, StringComparison.OrdinalIgnoreCase);
            Image background = child.GetComponent<Image>();
            Image template = cipherButtonPrefab != null ? cipherButtonPrefab.GetComponent<Image>() : null;
            if (background != null && template != null)
            {
                // Giữ màu gốc của Prefab, chỉ làm dịu nút không được chọn.
                Color baseColor = template.color;
                float brightness = selected ? 1f : 0.76f;
                background.color = new Color(baseColor.r * brightness, baseColor.g * brightness,
                    baseColor.b * brightness, baseColor.a);
            }
        }
    }

    public void CheckAnswer()
    {
        if (wrongNoticeOpen || SceneTransitionManager.IsBusy) return;
        if (selectedCipher == null ||
            !GameSessionData.IsCipherCollected(selectedCipher.cipherId))
        {
            Debug.LogWarning("[CIPHER] Hãy chọn một mật mã đã thu thập.");
            return;
        }

        if (!string.Equals(selectedCipher.cipherId, GameSessionData.ActiveCipherId,
                StringComparison.OrdinalIgnoreCase) ||
            GameSessionData.IsCipherSolved(selectedCipher.cipherId) ||
            GameSessionData.IsCharacterDead(GameManager.Instance.SelectedChapter, selectedCipher.targetCharacterId))
        {
            Debug.LogWarning("[CIPHER] Mật mã này không còn là mật mã hiện tại.");
            RefreshPanel();
            return;
        }

        if (answerInput == null || string.IsNullOrWhiteSpace(answerInput.text))
        {
            Debug.LogWarning("[CIPHER] Bạn chưa nhập đáp án.");
            answerInput?.ActivateInputField();
            return;
        }

        List<string> possibleAnswers = new List<string>();
        if (!string.IsNullOrWhiteSpace(selectedCipher.answer))
            possibleAnswers.Add(selectedCipher.answer);

        if (selectedCipher.acceptedAnswers != null)
        {
            foreach (string answer in selectedCipher.acceptedAnswers)
            {
                if (!string.IsNullOrWhiteSpace(answer))
                    possibleAnswers.Add(answer);
            }
        }

        if (possibleAnswers.Count == 0)
        {
            Debug.LogError("[CIPHER] Chưa cấu hình answer/acceptedAnswers cho " +
                selectedCipher.cipherId + " trong Cipher JSON của Chapter hiện tại.");
            return;
        }

        string submitted = NormalizeAnswer(answerInput.text);
        bool correct = false;

        foreach (string answer in possibleAnswers)
        {
            if (submitted == NormalizeAnswer(answer))
            {
                correct = true;
                break;
            }
        }

        if (!correct)
        {
            HandleWrongAnswer();
            return;
        }

        if (!GameSessionData.MarkCipherSolved(selectedCipher.cipherId))
        {
            Debug.LogError("[CIPHER] Không thể lưu trạng thái giải mã đúng.");
            return;
        }

        AudioManager.PlayEffect("SFX_Correct");
        Debug.Log("[CIPHER] Đáp án chính xác: " + selectedCipher.cipherId);

        if (GameManager.Instance == null)
        {
            Debug.LogError("[CIPHER] Không tìm thấy GameManager để xử lý kết quả mật mã.");
            SceneTransitionManager.Load("Deduction");
            return;
        }

        // caseNumber trong Cipher JSON bắt đầu từ 0: 0 và 1 là hai lượt đầu.
        // Hai lượt đầu: 20% bắt được hung thủ, 80% hung thủ sát hại mục tiêu.
        // Từ lượt thứ ba (caseNumber >= 2): chắc chắn bắt được hung thủ.
        bool isEarlyTurn = selectedCipher.caseNumber <= 1;
        bool caughtKiller = !isEarlyTurn || UnityEngine.Random.value < 0.2f;

        if (caughtKiller)
        {
            GameManager.Instance.WinImmediatelyFromCipher();
        }
        else
        {
            GameManager.Instance.ContinueAfterCipherProtectionFailure();
        }
    }

    private void HandleWrongAnswer()
    {
        if (wrongNoticeOpen) return;
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            Debug.LogError("[CIPHER] Không tìm thấy GameManager.");
            return;
        }

        AudioManager.PlayEffect("SFX_Wrong");
        advanceAfterNotice = true;
        string message;
        if (advanceAfterNotice)
        {
            bool isLast = CaseSessionData.CurrentCaseNumber >= CaseSessionData.InvestigationCaseCount;
            if (!gm.PrepareWrongCipherNotice()) return;
            message = isLast
                ? "Đáp án chưa chính xác. Bạn đã bỏ lỡ cơ hội bảo vệ mục tiêu cuối cùng.\nNhấn Tiếp tục để xem kết quả."
                : "Đáp án chưa chính xác. Bạn đã bỏ lỡ cơ hội bảo vệ mục tiêu tiếp theo.\nNhấn Tiếp tục để theo dõi diễn biến vụ án.";
        }
        else
        {
            float beforeLimit = gm.MaxTimerPerStageSeconds;
            gm.ApplyCipherWrongAnswerPenaltyAndPause();
            float afterLimit = gm.MaxTimerPerStageSeconds;
            message = "Đáp án chưa chính xác.\n"
                + (beforeLimit > afterLimit
                    ? "Mốc thời gian: " + FormatTime(beforeLimit) + " xuống " + FormatTime(afterLimit)
                    : "Mốc thời gian vẫn là " + FormatTime(afterLimit))
                + "\nÁp dụng đến hết chương. Còn lại: " + FormatTime(gm.RemainingTime);
        }
        wrongNoticeOpen = true;
        if (checkAnswerButton != null) checkAnswerButton.interactable = false;
        if (answerArea != null) answerArea.SetActive(false);
        if (wrongAnswerDescription != null) wrongAnswerDescription.text = message;
        if (wrongAnswerPanel != null && continueAfterWrongButton != null)
        {
            wrongAnswerPanel.transform.SetAsLastSibling();
            wrongAnswerPanel.SetActive(true);
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(continueAfterWrongButton.gameObject);
        }
        else
        {
            Debug.LogError("[CIPHER] Thiếu tham chiếu Panel_CipherWrong hoặc nút Tiếp tục.");
            OnContinueAfterWrongAnswer();
        }
    }

    private static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    public void OnContinueAfterWrongAnswer()
    {
        if (!wrongNoticeOpen) return;
        wrongNoticeOpen = false;
        if (wrongAnswerPanel != null) wrongAnswerPanel.SetActive(false);
        if (advanceAfterNotice)
        {
            advanceAfterNotice = false;
            if (GameManager.Instance != null) GameManager.Instance.CompleteWrongCipherNotice();
            return;
        }

        if (checkAnswerButton != null) checkAnswerButton.interactable = true;
        RefreshPanel();
        if (GameManager.Instance != null)
            GameManager.Instance.ResumeTimerAfterCipherWrongAnswer();
    }

    private void ShowEmptyState(string message)
    {
        selectedCipher = null;

        if (cipherPreviewImage != null)
        {
            cipherPreviewImage.sprite = null;
            cipherPreviewImage.gameObject.SetActive(false);
        }

        if (targetStatusText != null)
            targetStatusText.text = message;

        if (answerArea != null)
            answerArea.SetActive(false);

        if (answerInput != null)
            answerInput.text = string.Empty;
    }

    private static string NormalizeAnswer(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        StringBuilder builder = new StringBuilder(decomposed.Length);

        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(c))
                builder.Append(char.ToUpperInvariant(c));
        }

        return builder.ToString();
    }
}
