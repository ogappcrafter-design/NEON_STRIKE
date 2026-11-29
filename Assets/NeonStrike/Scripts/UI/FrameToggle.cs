using UnityEngine;
using UnityEngine.UI;

/// <summary>Lets a 4-edge frame be shown/hidden through its marker Image's enabled flag.</summary>
public class FrameToggle : MonoBehaviour
{
    Image marker; bool last = true;
    public Image Init(Image m) { marker = m; return m; }
    void LateUpdate()
    {
        if (marker == null || marker.enabled == last) return;
        last = marker.enabled;
        for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(last);
    }
}
