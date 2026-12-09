using System.Collections.Generic;
using UnityEngine;

// Scene-local pool: instances are owned by their original UI content.
// No prefab or serialized scene references are changed.
internal sealed class ReusableUIList
{
    private readonly List<GameObject> items = new List<GameObject>();
    private Transform owner;
    private GameObject source;
    private int used;

    public void Clear(Transform content)
    {
        if (content == null) return;
        if (owner != content)
        {
            items.Clear();
            owner = content;
            source = null;
            // Match the old initial cleanup of the dynamic content.
            foreach (Transform child in content)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
        }
        used = 0;
        foreach (GameObject item in items)
            if (item != null) item.SetActive(false);
    }

    public GameObject Rent(GameObject prefab, Transform content)
    {
        if (owner != content) Clear(content);
        if (source != prefab)
        {
            foreach (GameObject oldItem in items)
                if (oldItem != null) Object.Destroy(oldItem);
            items.Clear();
            used = 0;
            source = prefab;
        }
        GameObject item;
        if (used < items.Count)
        {
            item = items[used];
            if (item == null)
            {
                item = Object.Instantiate(prefab, content);
                items[used] = item;
            }
        }
        else
        {
            item = Object.Instantiate(prefab, content);
            items.Add(item);
        }
        used++;
        item.SetActive(false);
        item.transform.SetAsLastSibling();
        return item;
    }
}
