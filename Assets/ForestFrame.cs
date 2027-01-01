using UnityEngine;

[ExecuteAlways]
public class ForestFrame : MonoBehaviour
{
    int width, heightPixels;

    public void Refresh() => width = -1;

    void OnEnable() => Refresh();

    void Update()
    {
        if (width == Screen.width && heightPixels == Screen.height) return;
        var cam = Camera.main;
        if (!cam) return;
        var image = GetComponent<Renderer>().sharedMaterial.mainTexture;
        if (!image) return;
        width = Screen.width;
        heightPixels = Screen.height;
        float ratio = (float)image.width / image.height;
        cam.orthographicSize = Mathf.Max(3f, 3.6f / cam.aspect);
        float height = 2 * cam.orthographicSize * Mathf.Max(1, cam.aspect / ratio);
        transform.localScale = new Vector3(height * ratio, height, 1);
    }
}
