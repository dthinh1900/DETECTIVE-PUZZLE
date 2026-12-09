using UnityEngine;

// References existing UI sprites and fonts so Unity can warm dependencies outside Resources.
public sealed class SharedLoadingAssets : ScriptableObject
{
    public Object[] assets;
}
