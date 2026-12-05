
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class StatementPanel : MonoBehaviour
{
    // Danh sách nhân vật được tải theo ChapterConfig qua CharacterDataRepository.

    [Header("Danh sách nút nghi phạm")]
    [SerializeField] private Transform characterContent;
    [SerializeField] private GameObject characterButtonPrefab;
    [SerializeField] private Sprite characterButtonNormalSprite;
    [SerializeField] private Sprite characterButtonSelectedSprite;

    [Header("Thông tin nhân vật")]
    [SerializeField] private TMP_Text characterNameText;

    [Header("Danh sách lời khai")]
    [SerializeField] private Transform statementContent;
    [SerializeField] private GameObject statementCardPrefab;

    [Header("Thông báo")]
    [SerializeField] private TMP_Text noStatementText;

    private List<CaseCharacterInfo> characters =
        new List<CaseCharacterInfo>();

    private string selectedCharacterId;

    // Chương hiện tại
    private int currentChapterId;

    private void Start()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("[HỒ SƠ] Không tìm thấy GameManager!");
            return;
        }

        currentChapterId = GameManager.Instance.SelectedChapter;

        Debug.Log(
            "[HỒ SƠ] Đang mở hồ sơ chương " + currentChapterId
        );

        LoadCharacters();
        GenerateCharacterButtons();
    }

    // Đọc danh sách nghi phạm từ JSON
    private void LoadCharacters()
    {
        CaseCharacterListData data = CharacterDataRepository.Load(currentChapterId);

        if (data == null || data.characters == null)
        {
            Debug.LogError(
                "[HỒ SƠ] Không tải được Characters.json của Chapter " + currentChapterId +
                " theo ChapterConfig."
            );
            return;
        }

        characters.Clear();

        foreach (CaseCharacterInfo character in data.characters)
        {
            if (character == null ||
                string.IsNullOrWhiteSpace(character.characterId) ||
                string.IsNullOrWhiteSpace(character.characterName))
            {
                Debug.LogWarning("[HỒ SƠ] Có dữ liệu nghi phạm không hợp lệ!");
                continue;
            }

            // Trạng thái sống/chết lấy từ phiên chơi hiện tại, không sửa JSON gốc.
            character.isDead = GameSessionData.IsCharacterDead(
                currentChapterId,
                character.characterId
            );

            characters.Add(character);
        }

        Debug.Log(
            "[HỒ SƠ] Đã tải " + characters.Count +
            " nghi phạm từ ChapterConfig của Chapter " + currentChapterId + "."
        );
    }

    // Tự động tạo nút tên nghi phạm
    private void GenerateCharacterButtons()
    {
        if (characterContent == null ||
            characterButtonPrefab == null)
        {
            Debug.LogError(
                "[HỒ SƠ] Chưa gán CharacterContent hoặc ButtonPrefab!"
            );
            return;
        }

        foreach (Transform child in characterContent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        // Giữ số nút theo JSON. Ít nhân vật: tận dụng chiều rộng; nhiều: cuộn ngang.
        Canvas.ForceUpdateCanvases();
        ScrollRect characterScroll = characterContent.GetComponentInParent<ScrollRect>();
        HorizontalLayoutGroup row = characterContent.GetComponent<HorizontalLayoutGroup>();
        float width = 220f;
        if (characterScroll != null && characterScroll.viewport != null && row != null && characters.Count > 0)
        {
            float available = characterScroll.viewport.rect.width - row.padding.horizontal - row.spacing * (characters.Count - 1) - 2f;
            if (available > 0f) width = Mathf.Clamp(available / characters.Count, 190f, 300f);
        }

        foreach (CaseCharacterInfo character in characters)
        {
            GameObject buttonObject = Instantiate(
                characterButtonPrefab,
                characterContent
            );

            LayoutElement size = buttonObject.GetComponent<LayoutElement>();
            if (size != null)
            {
                size.minWidth = width;
                size.preferredWidth = width;
                size.flexibleWidth = 0f;
            }
            Button button = buttonObject.GetComponent<Button>();

            TMP_Text buttonText =
                buttonObject.GetComponentInChildren<TMP_Text>(true);

            if (buttonText != null)
            {
                buttonText.text = character.characterName;
            }
            else
            {
                Debug.LogWarning(
                    "[HỒ SƠ] Nút không có TextMeshPro: " +
                    character.characterName
                );
            }

            if (button == null)
            {
                Debug.LogError(
                    "[HỒ SƠ] CharacterButtonPrefab thiếu Button!"
                );

                Destroy(buttonObject);
                continue;
            }

            string id = character.characterId;
            string name = character.characterName;
            buttonObject.name = "CharacterButton_" + id;

            button.onClick.RemoveAllListeners();

            button.onClick.AddListener(() =>
            {
                SelectCharacter(id, name);
            });
        }

        Canvas.ForceUpdateCanvases();
        if (characterScroll != null)
            characterScroll.horizontalNormalizedPosition = 0f;

        // Mặc định chọn nghi phạm đầu tiên
        if (characters.Count > 0)
        {
            SelectCharacter(
                characters[0].characterId,
                characters[0].characterName
            );
        }
        else
        {
            selectedCharacterId = null;

            if (characterNameText != null)
                characterNameText.text = "";

            RefreshStatements();
        }
    }

    // Chọn nghi phạm
    private void SelectCharacter(
        string characterId,
        string characterName)
    {
        selectedCharacterId = characterId;

        if (characterNameText != null)
        {
            characterNameText.text = "Lời khai: " + characterName;
        }

        RefreshCharacterButtonStyle();
        RefreshStatements();

        ScrollRect scroll = statementContent != null ? statementContent.GetComponentInParent<ScrollRect>() : null;
        if (scroll != null)
        {
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
        }

        Debug.Log(
            "[HỒ SƠ] Đang xem lời khai: " + characterName
        );
    }

    // Chỉ đổi màu nút đang xem; không khóa nhân vật đã chết.
    private void RefreshCharacterButtonStyle()
    {
        if (characterContent == null) return;
        foreach (Transform child in characterContent)
        {
            Button button = child.GetComponent<Button>();
            if (button == null) continue;
            bool selected = child.name == "CharacterButton_" + selectedCharacterId;
            Image background = button.targetGraphic as Image;
            Sprite skin = selected ? characterButtonSelectedSprite : characterButtonNormalSprite;
            if (background != null)
            {
                if (skin != null)
                {
                    background.sprite = skin;
                    background.type = Image.Type.Simple;
                    background.color = Color.white;
                }
                else
                    background.color = selected
                        ? new Color(0.36f, 0.10f, 0.065f, 1f)
                        : new Color(0.86f, 0.72f, 0.49f, 1f);
            }
            TMP_Text label = child.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.color = selected
                    ? new Color(1f, 0.90f, 0.65f, 1f)
                    : new Color(0.29f, 0.12f, 0.07f, 1f);
        }
    }

    // Cập nhật danh sách lời khai
    public void RefreshStatements()
    {
        if (statementContent == null ||
            statementCardPrefab == null)
        {
            Debug.LogError(
                "[HỒ SƠ] Chưa gán StatementContent hoặc StatementCardPrefab!"
            );
            return;
        }

        foreach (Transform child in statementContent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        if (string.IsNullOrWhiteSpace(selectedCharacterId))
        {
            if (noStatementText != null)
                noStatementText.gameObject.SetActive(true);

            return;
        }

        // Chỉ lấy lời khai thuộc chương hiện tại
        List<StatementInfo> statements =
            GameSessionData.GetStatementsByCharacter(
                currentChapterId,
                selectedCharacterId
            );

        bool hasStatements =
            statements != null && statements.Count > 0;

        if (noStatementText != null)
        {
            noStatementText.gameObject.SetActive(!hasStatements);
        }

        foreach (StatementInfo statement in statements)
        {
            GameObject card = Instantiate(
                statementCardPrefab,
                statementContent
            );

            Outline edge = card.GetComponent<Outline>();
            if (edge == null) edge = card.AddComponent<Outline>();
            edge.effectColor = new Color(0.58f, 0.36f, 0.15f, 0.70f);
            edge.effectDistance = new Vector2(2f, -2f);
            TMP_Text[] texts =
                card.GetComponentsInChildren<TMP_Text>(true);

            TMP_Text titleText = null;
            TMP_Text contentText = null;

            foreach (TMP_Text text in texts)
            {
                if (text.name == "Text_StatementTitle")
                {
                    titleText = text;
                }
                else if (text.name == "Text_StatementContent")
                {
                    contentText = text;
                }
            }

            if (titleText != null)
            {
                titleText.text = statement.question;
            }

            if (contentText != null)
            {
                contentText.text = statement.answer;
            }

            if (titleText == null || contentText == null)
            {
                Debug.LogWarning(
                    "[HỒ SƠ] StatementCard thiếu Text_StatementTitle " +
                    "hoặc Text_StatementContent!"
                );
            }
        }

        Debug.Log(
            "[HỒ SƠ] Chương: " + currentChapterId +
            " | Nhân vật: " + selectedCharacterId +
            " | Số lời khai: " + statements.Count
        );
    }
}
