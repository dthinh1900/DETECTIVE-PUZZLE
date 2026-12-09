
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ListCharacter : MonoBehaviour
{
    // Characters được tải theo ChapterConfig thông qua CharacterDataRepository.
    [Header("Danh sách nút nhân vật")]
    [SerializeField] private Transform characterContent;
    [SerializeField] private Button characterButtonPrefab;

    public event Action<CaseCharacterInfo> OnCharacterSelected;

    private readonly ReusableUIList characterPool = new ReusableUIList();
    private CaseCharacterListData characterListData;
    private int currentChapterId;
    private bool characterSelectionEnabled;

    public void SetCharacterSelectionEnabled(bool enabled)
    {
        characterSelectionEnabled = enabled;
    }

    // Khởi tạo theo chương hiện tại
    public void Initialize(int chapterId)
    {
        currentChapterId = chapterId;

        LoadCharacterData(chapterId);
        GenerateCharacterButtons();
        SelectFirstCharacter();
    }

    // Chọn JSON theo chương
    private void LoadCharacterData(int chapterId)
    {
        CaseCharacterListData source = CharacterDataRepository.Load(chapterId);
        characterListData = null;

        if (source == null || source.characters == null)
        {
            Debug.LogError("[LIST CHARACTER] Không tải được Characters.json của Chapter " + chapterId);
            return;
        }

        // Danh sách riêng cho Thẩm vấn, không sửa Cache dùng chung.
        // Giữ thứ tự JSON trong mỗi nhóm: còn sống trước, đã mất sau.
        var alive = new List<CaseCharacterInfo>();
        var dead = new List<CaseCharacterInfo>();
        var cleared = ChapterTwoSuspects.GetCleared(chapterId);

        foreach (CaseCharacterInfo character in source.characters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.characterId))
                continue;

            var runtimeCharacter = new CaseCharacterInfo
            {
                characterId = character.characterId,
                characterName = character.characterName,
                portraitResourcePath = character.portraitResourcePath,
                characterDescription = character.characterDescription,
                isDead = GameSessionData.IsCharacterDead(chapterId, character.characterId)
            };

            if (runtimeCharacter.isDead)
                dead.Add(runtimeCharacter);
            else if (!cleared.Contains(runtimeCharacter.characterId))
                alive.Add(runtimeCharacter);
        }

        alive.AddRange(dead);
        characterListData = new CaseCharacterListData { characters = alive.ToArray() };

        Debug.Log("[LIST CHARACTER] Đã tải " + characterListData.characters.Length +
            " nhân vật từ dữ liệu Chapter " + chapterId + ".");
    }

    // Tạo nút nhân vật
    private void GenerateCharacterButtons()
    {
        if (characterContent == null ||
            characterButtonPrefab == null)
        {
            Debug.LogError(
                "[LIST CHARACTER] Chưa gán Content hoặc Button Prefab!"
            );
            return;
        }

        characterPool.Clear(characterContent);

        if (characterListData == null ||
            characterListData.characters == null)
            return;

        foreach (CaseCharacterInfo character
                 in characterListData.characters)
        {
            if (character == null ||
                string.IsNullOrWhiteSpace(character.characterId))
                continue;

            Button button = characterPool.Rent(characterButtonPrefab.gameObject, characterContent).GetComponent<Button>();
            button.colors = characterButtonPrefab.colors;

            button.name = "BTN_" + character.characterId;

            // Gán tên nhân vật
            TMP_Text nameText =
                button.GetComponentInChildren<TMP_Text>(true);

            if (nameText != null)
                nameText.text = character.characterName;

            // Gán ảnh đại diện
            SetCharacterPortrait(button, character);

            // Nhân vật đã mất: làm tối màu nhưng vẫn cho phép chọn
            if (character.isDead)
                SetDeadButtonColor(button);

            // Không vô hiệu hóa nút
            button.interactable = true;

            CaseCharacterInfo selectedCharacter = character;

            button.onClick.RemoveAllListeners();

            button.onClick.AddListener(() =>
            {
                if (characterSelectionEnabled)
                    SelectCharacter(selectedCharacter);
            });
            button.gameObject.SetActive(true);
        }
    }

    // Tìm và gán ảnh đại diện cho nút
    private void SetCharacterPortrait(
        Button button,
        CaseCharacterInfo character)
    {
        if (button == null || character == null)
            return;

        // Tìm GameObject tên CharacterImage bên trong prefab
        Transform imageTransform =
            FindChildRecursive(button.transform, "CharacterImage");

        if (imageTransform == null)
        {
            Debug.LogWarning(
                "[LIST CHARACTER] Không tìm thấy CharacterImage trong prefab: "
                + button.name
            );
            return;
        }

        Image portraitImage =
            imageTransform.GetComponent<Image>();

        if (portraitImage == null)
        {
            Debug.LogWarning(
                "[LIST CHARACTER] CharacterImage chưa có Image component!"
            );
            return;
        }

        // Nút nhân vật trong màn hình Thẩm vấn chỉ dùng INTER_###.
        // Không lấy CHAR_### và không fallback sang Sprite Inspector cũ.
        Sprite portrait =
            GameImageLibrary.GetInterrogateCharacter(currentChapterId, character.characterId);

        // Luôn gán sprite để ảnh Inspector cũ không còn xuất hiện nếu thiếu mapping.
        portraitImage.sprite = portrait;
        portraitImage.color = Color.white;

        if (portrait == null)
        {
            Debug.LogWarning(
                "[LIST CHARACTER] Chưa có ảnh INTER cho nhân vật: "
                + character.characterId
                + " - Chapter "
                + currentChapterId
            );
            return;
        }
        portraitImage.preserveAspect = true;

        // Nhân vật đã mất: làm tối ảnh đại diện
        if (character.isDead)
        {
            portraitImage.color =
                new Color(0.35f, 0.35f, 0.35f, 1f);
        }
        else
        {
            portraitImage.color = Color.white;
        }
    }

    // Tìm GameObject theo tên, kể cả khi nằm trong nhiều cấp con
    private Transform FindChildRecursive(
        Transform parent,
        string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
                return child;

            Transform result =
                FindChildRecursive(child, childName);

            if (result != null)
                return result;
        }

        return null;
    }

    // Làm tối màu nút nhân vật đã mất
    private void SetDeadButtonColor(Button button)
    {
        if (button == null)
            return;

        ColorBlock colors = button.colors;

        Color darkColor =
            new Color(0.35f, 0.35f, 0.35f, 1f);

        colors.normalColor = darkColor;
        colors.highlightedColor = darkColor;
        colors.pressedColor = darkColor;
        colors.selectedColor = darkColor;

        button.colors = colors;
    }

    // Tự chọn nhân vật đầu tiên
    private void SelectFirstCharacter()
    {
        if (characterListData == null ||
            characterListData.characters == null ||
            characterListData.characters.Length == 0)
        {
            Debug.LogWarning(
                "[LIST CHARACTER] Danh sách nhân vật đang trống!"
            );
            return;
        }

        CaseCharacterInfo firstCharacter =
            characterListData.characters[0];

        if (firstCharacter != null)
            SelectCharacter(firstCharacter);
    }

    // Chọn nhân vật
    private void SelectCharacter(CaseCharacterInfo character)
    {
        if (character == null)
            return;

        Debug.Log(
            "[LIST CHARACTER] Đã chọn: " +
            character.characterName
        );

        OnCharacterSelected?.Invoke(character);
    }
}
