
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EvidencePanel : MonoBehaviour
{
    [Header("Danh sách vật chứng")]
    [SerializeField] private Transform content;

    [SerializeField] private GameObject evidenceCardPrefab;

    [Header("Thông báo")]
    [SerializeField] private TMP_Text noEvidenceText;

    private void OnEnable()
    {
        RefreshEvidenceList();
    }

    public void RefreshEvidenceList()
    {
        if (content == null || evidenceCardPrefab == null)
        {
            Debug.LogError(
                "Chưa gán Content hoặc Evidence Card Prefab!"
            );
            return;
        }

        // Xóa danh sách cũ trước khi tạo lại.
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        List<CollectedEvidenceInfo> evidenceList =
            GameSessionData.GetCollectedEvidence();

        bool hasEvidence = evidenceList.Count > 0;

        if (noEvidenceText != null)
        {
            noEvidenceText.gameObject.SetActive(!hasEvidence);
        }

        foreach (CollectedEvidenceInfo evidence in evidenceList)
        {
            GameObject card = Instantiate(
                evidenceCardPrefab,
                content
            );

            Outline edge = card.GetComponent<Outline>();
            if (edge == null) edge = card.AddComponent<Outline>();
            edge.effectColor = new Color(0.58f, 0.36f, 0.15f, 0.70f);
            edge.effectDistance = new Vector2(2f, -2f);
            TMP_Text[] texts =
                card.GetComponentsInChildren<TMP_Text>(true);

            Image[] images =
                card.GetComponentsInChildren<Image>(true);

            TMP_Text nameText = null;
            TMP_Text descriptionText = null;
            Image evidenceImage = null;

            foreach (TMP_Text text in texts)
            {
                if (text.name == "Text_EvidenceName")
                    nameText = text;

                else if (text.name == "Text_EvidenceDescription")
                    descriptionText = text;
            }

            foreach (Image image in images)
            {
                if (image.name == "Image_Evidence")
                {
                    evidenceImage = image;
                    break;
                }
            }

            if (nameText != null)
                nameText.text = evidence.evidenceName;

            if (descriptionText != null)
                descriptionText.text = evidence.description;

            if (evidenceImage != null)
            {
                Sprite resolvedSprite = evidence.evidenceImage != null
                    ? evidence.evidenceImage
                    : EvidenceSpawner.FindSprite(evidence.evidenceId);
                evidenceImage.sprite = resolvedSprite;
                evidenceImage.gameObject.SetActive(resolvedSprite != null);
            }
        }
    }
}
