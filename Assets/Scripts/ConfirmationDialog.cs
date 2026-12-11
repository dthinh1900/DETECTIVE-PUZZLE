using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Hộp xác nhận dùng chung. Không thay đổi timer hoặc dữ liệu lượt chơi.
public static class ConfirmationDialog
{
    private const string ResourcePath = "Confirmation/Panel_ConfirmAction";
    private static GameObject activePanel;

    public static bool IsOpen => activePanel != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { activePanel = null; }

    public static void Show(Transform context, string title, string message, Action onConfirm)
    {
        if (IsOpen || SceneTransitionManager.IsBusy) return;

        Canvas canvas = context != null ? context.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null || !canvas.rootCanvas.isActiveAndEnabled)
        {
            canvas = null;
            foreach (var candidate in UnityEngine.Object.FindObjectsByType<Canvas>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (candidate.isRootCanvas && candidate.isActiveAndEnabled &&
                    candidate.gameObject.scene == SceneManager.GetActiveScene() &&
                    (canvas == null || candidate.sortingOrder > canvas.sortingOrder))
                    canvas = candidate;
            }
        }

        var prefab = Resources.Load<GameObject>(ResourcePath);
        if (canvas == null || prefab == null)
        {
            Debug.LogError("[CONFIRM] Thiếu Canvas hoặc prefab Resources/" + ResourcePath);
            return; // Không thực hiện hành động nếu chưa thể hỏi xác nhận.
        }

        var panel = UnityEngine.Object.Instantiate(prefab, canvas.rootCanvas.transform, false);
        panel.transform.SetAsLastSibling();
        var board = panel.transform.Find("Notice_Board");
        var titleText = board != null ? board.Find("Text_NoticeTitle")?.GetComponent<TMP_Text>() : null;
        var description = board != null ? board.Find("Text_NoticeDescription")?.GetComponent<TMP_Text>() : null;
        var confirm = board != null ? board.Find("Btn_Confirm")?.GetComponent<Button>() : null;
        var cancel = board != null ? board.Find("Btn_Cancel")?.GetComponent<Button>() : null;

        if (titleText == null || description == null || confirm == null || cancel == null)
        {
            Debug.LogError("[CONFIRM] Cấu trúc prefab xác nhận không hợp lệ.");
            UnityEngine.Object.Destroy(panel);
            return;
        }

        titleText.text = title;
        description.text = message;
        activePanel = panel;
        confirm.onClick.AddListener(() => Close(panel, onConfirm));
        cancel.onClick.AddListener(() => Close(panel, null));
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        panel.SetActive(true);
    }

    private static void Close(GameObject panel, Action action)
    {
        if (panel == null || activePanel != panel) return;
        panel.SetActive(false);
        activePanel = null;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        UnityEngine.Object.Destroy(panel);
        action?.Invoke();
    }
}
