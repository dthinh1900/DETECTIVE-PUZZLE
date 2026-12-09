
using UnityEngine;
using UnityEngine.SceneManagement;

public class InvestigationController : MonoBehaviour
{
    public void ShowExplore()
    {
        SceneTransitionManager.Load("Explore");
    }

    public void ShowInterrogate()
    {
        SceneTransitionManager.Load("Interrogate");
    }

    public void ShowStory()
    {
        SceneTransitionManager.Load("Story");
    }

    public void ShowCaseFile()
    {
        SceneTransitionManager.Load("CaseFile");
    }

    // Chuyển sang màn hình kết luận.
    // Timer tiếp tục chạy, không đặt lại.
    public void ShowDeduction()
    {
        SceneTransitionManager.Load("Deduction");
    }
}
