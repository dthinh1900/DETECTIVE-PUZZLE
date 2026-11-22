using UnityEngine;
using UnityEngine.SceneManagement;

public class ChapterSelectController : MonoBehaviour
{
    public void OnBack() { SceneManager.LoadScene("MainMenu"); }

    // Gắn nút chọn Chapter trong Inspector và truyền chapterId từ dữ liệu/config.
    // Hai hàm cũ được giữ để không làm mất OnClick hiện có ở Scene.
    public void OnSelectChapter(int chapter) { StartChapter(chapter); }
    public void OnSelectChapter1() { StartChapter(1); }
    public void OnSelectChapter2() { StartChapter(2); }

    private void StartChapter(int chapter)
    {
        if (GameManager.Instance == null) { Debug.LogError("Không tìm thấy GameManager."); return; }
        ChapterDefinition config = ChapterDefinition.Load(chapter, true);
        if (config == null)
        {
            Debug.LogWarning("[CHAPTER SELECT] Chapter " + chapter + " chưa đủ dữ liệu để chơi. Không khởi tạo lượt mới.");
            return;
        }
        // Chỉ New Game mới xóa Save và dữ liệu phiên cũ.
        GameManager.Instance.BeginNewGame(chapter);
        SceneManager.LoadScene("CaseIntro");
    }
}
