using UnityEngine;
using UnityEngine.SceneManagement;

public class ChapterSelectController : MonoBehaviour
{
    public void OnBack() { SceneTransitionManager.Load("MainMenu"); }

    // Gắn nút chọn Chapter trong Inspector và truyền chapterId từ dữ liệu/config.
    // Hai hàm cũ được giữ để không làm mất OnClick hiện có ở Scene.
    public void OnSelectChapter(int chapter) { StartChapter(chapter); }
    public void OnSelectChapter1() { StartChapter(1); }
    public void OnSelectChapter2() { StartChapter(2); }

    private void StartChapter(int chapter)
    {
        if (SceneTransitionManager.IsBusy) return;
        var gm = GameManager.Instance;
        if (gm == null) { Debug.LogError("Không tìm thấy GameManager."); return; }
        if (gm.IsMandatoryDeduction) return;
        ChapterDefinition config = ChapterDefinition.Load(chapter, true);
        if (config == null)
        {
            Debug.LogWarning("[CHAPTER SELECT] Chapter " + chapter + " chưa đủ dữ liệu để chơi. Không khởi tạo lượt mới.");
            return;
        }
        // Show Loading first; preload and validate before committing the new session.
        SceneTransitionManager.NewChapter(chapter, () =>
        {
            if (gm == null || gm.IsMandatoryDeduction) return false;
            gm.BeginNewGame(chapter);
            return true;
        });
    }
}
