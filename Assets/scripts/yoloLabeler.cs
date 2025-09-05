using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public class yoloLabeler : MonoBehaviour
{
    [Header("Capture")]
    public Camera captureCamera;
    public int outputWidth = 1280;
    public int outputHeight = 720;

    [Header("Trigger")]
    [SerializeField] private bool captureEveryFrame = false;
    [SerializeField] private KeyCode captureKey = KeyCode.C;
    [SerializeField] private float captureCooldown = 0.15f;
    private bool isCapturing = false;
    private float lastCaptureTime = -999f;

    [Header("Data & Targets")]
    private string outputRootDir;
    private string imagesDir;
    private string labelsDir;
    private int fileCounter = 1;

    [Tooltip("Sadece bu layer’lardaki collider’lar etiketlenir")]
    public LayerMask targetLayers = ~0;

    [Tooltip("Tag sýrasýna göre class id verilir (ilk = 0, ikinci = 1...)")]
    public List<string> targetTags = new List<string>();

    [Header("Mesh Tight Box")]
    [Range(1, 32)] public int meshVertexStride = 4;
    public bool includeChildrenMeshes = true;

    // === YENÝ: Kutu geniþletme (padding) ayarlarý ===
    public enum ExpandMode { None, Pixels, PercentOfBox, PercentOfImage }

    [Header("BBox Expand")]
    [Tooltip("Geniþletme (padding) modu")]
    public ExpandMode expandMode = ExpandMode.Pixels;

    [Tooltip("Geniþletme miktarý. Pixels modunda piksel; Percent* modlarýnda oran")]
    public float expandAmount = 4f;

    [Tooltip("Kutu görüntü sýnýrlarý dýþýna taþmasýn")]
    public bool keepInside01 = true;

    [Tooltip("Kutu en az þu kadar piksel boyuta sahip olsun (alt sýnýr)")]
    public int minBoxPixels = 2;

    private List<Collider> discoveredTargets = new List<Collider>();

    void Start()
    {
        if (captureCamera == null) captureCamera = Camera.main;

        outputRootDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "Dataset"
        );
        imagesDir = Path.Combine(outputRootDir, "images");
        labelsDir = Path.Combine(outputRootDir, "labels");
        Directory.CreateDirectory(imagesDir);
        Directory.CreateDirectory(labelsDir);

        int maxNum = 0;
        foreach (string path in Directory.GetFiles(imagesDir, "*.png"))
            if (int.TryParse(Path.GetFileNameWithoutExtension(path), out int num))
                maxNum = Mathf.Max(maxNum, num);

        foreach (string path in Directory.GetFiles(labelsDir, "*.txt"))
            if (int.TryParse(Path.GetFileNameWithoutExtension(path), out int num))
                maxNum = Mathf.Max(maxNum, num);

        fileCounter = maxNum + 1;

        DiscoverTargets();
    }

    void DiscoverTargets()
    {
        discoveredTargets.Clear();
        Collider[] cols = FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var col in cols)
        {
            if ((targetLayers.value & (1 << col.gameObject.layer)) == 0) continue;
            if (targetTags != null && targetTags.Count > 0)
                if (!targetTags.Contains(col.gameObject.tag)) continue;

            discoveredTargets.Add(col);
        }
    }

    void Update()
    {
        if (captureEveryFrame)
        {
            if (!isCapturing)
                StartCoroutine(CaptureOnceGuarded());
            return;
        }

        if (IsCapturePressed() && !isCapturing && (Time.time - lastCaptureTime) >= captureCooldown)
        {
            StartCoroutine(CaptureOnceGuarded());
        }
    }

    System.Collections.IEnumerator CaptureOnceGuarded()
    {
        isCapturing = true;
        yield return StartCoroutine(CaptureAndLabel());
        lastCaptureTime = Time.time;
        isCapturing = false;
    }

    bool IsCapturePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var k = Keyboard.current;
        if (k == null) return false;
        if (captureKey == KeyCode.C) return k.cKey.wasPressedThisFrame;
        if (captureKey == KeyCode.Space) return k.spaceKey.wasPressedThisFrame;
        if (captureKey == KeyCode.Return) return k.enterKey.wasPressedThisFrame;
        if (captureKey == KeyCode.LeftShift) return k.leftShiftKey.wasPressedThisFrame;
        if (captureKey == KeyCode.RightShift) return k.rightShiftKey.wasPressedThisFrame;
        return false;
#else
        return Input.GetKeyDown(captureKey);
#endif
    }

    System.Collections.IEnumerator CaptureAndLabel()
    {
        RenderTexture rt = new RenderTexture(outputWidth, outputHeight, 24);
        var prevRT = captureCamera.targetTexture;
        var prevAS = captureCamera.aspect;

        captureCamera.targetTexture = rt;
        captureCamera.aspect = (float)outputWidth / outputHeight;

        Texture2D tex = new Texture2D(outputWidth, outputHeight, TextureFormat.RGB24, false);

        captureCamera.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, outputWidth, outputHeight), 0, 0);
        tex.Apply();

        string baseName = fileCounter.ToString();
        string pngPath = Path.Combine(imagesDir, baseName + ".png");
        string txtPath = Path.Combine(labelsDir, baseName + ".txt");
        fileCounter++;

        File.WriteAllBytes(pngPath, tex.EncodeToPNG());

        using (var sw = new StreamWriter(txtPath, false, System.Text.Encoding.UTF8))
        {
            foreach (var col in discoveredTargets)
            {
                if (col == null) continue;

                if (TryGetMeshViewportRect(col.gameObject, captureCamera, meshVertexStride, includeChildrenMeshes,
                                           out float minX, out float minY, out float maxX, out float maxY))
                {
                    // === YENÝ: geniþletme ve minimum boyut uygulamasý ===
                    ApplyExpandAndMinSize(ref minX, ref minY, ref maxX, ref maxY);

                    // Geçerli kutu mu?
                    if (minX >= maxX || minY >= maxY) continue;

                    float cx = (minX + maxX) * 0.5f;
                    float cy = (minY + maxY) * 0.5f;
                    float bw = (maxX - minX);
                    float bh = (maxY - minY);

                    // Tag -> ClassId
                    int classId = 0;
                    if (targetTags != null && targetTags.Count > 0)
                    {
                        int idx = targetTags.IndexOf(col.gameObject.tag);
                        if (idx >= 0) classId = idx;
                    }

                    sw.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} {1:F6} {2:F6} {3:F6} {4:F6}",
                        classId, cx, 1f - cy, bw, bh
                    ));
                }
            }
        }

        RenderTexture.active = null;
        captureCamera.targetTexture = prevRT;
        captureCamera.aspect = prevAS;
        Destroy(rt);
        Destroy(tex);

        yield return null;
    }

    // Mesh’lerden ekran dikdörtgeni toparlar
    bool TryGetMeshViewportRect(GameObject go, Camera cam, int stride, bool includeChildren,
                                out float minX, out float minY, out float maxX, out float maxY)
    {
        minX = minY = 1f; maxX = maxY = 0f;
        bool any = false;

        if (includeChildren)
        {
            var skinneds = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in skinneds)
                any |= AccumulateSkinned(smr, cam, stride, ref minX, ref minY, ref maxX, ref maxY);

            var filters = go.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in filters)
                any |= AccumulateStatic(mf, cam, stride, ref minX, ref minY, ref maxX, ref maxY);
        }
        else
        {
            var smr = go.GetComponent<SkinnedMeshRenderer>();
            if (smr) any |= AccumulateSkinned(smr, cam, stride, ref minX, ref minY, ref maxX, ref maxY);

            var mf = go.GetComponent<MeshFilter>();
            if (mf) any |= AccumulateStatic(mf, cam, stride, ref minX, ref minY, ref maxX, ref maxY);
        }

        return any && minX < maxX && minY < maxY;
    }

    bool AccumulateStatic(MeshFilter mf, Camera cam, int stride,
                          ref float minX, ref float minY, ref float maxX, ref float maxY)
    {
        var mesh = mf.sharedMesh;
        if (mesh == null || mesh.vertexCount == 0) return false;

        var M = mf.transform.localToWorldMatrix;
        var verts = mesh.vertices;
        bool any = false;

        int step = Mathf.Max(1, stride);
        for (int i = 0; i < verts.Length; i += step)
        {
            Vector3 w = M.MultiplyPoint3x4(verts[i]);
            Vector3 vp = cam.WorldToViewportPoint(w);
            if (vp.z <= 0f) continue;
            any = true;
            minX = Mathf.Min(minX, vp.x);
            minY = Mathf.Min(minY, vp.y);
            maxX = Mathf.Max(maxX, vp.x);
            maxY = Mathf.Max(maxY, vp.y);
        }
        return any;
    }

    bool AccumulateSkinned(SkinnedMeshRenderer smr, Camera cam, int stride,
                           ref float minX, ref float minY, ref float maxX, ref float maxY)
    {
        if (smr.sharedMesh == null) return false;

        Mesh baked = new Mesh();
        try
        {
            smr.BakeMesh(baked);
            var verts = baked.vertices;
            if (verts == null || verts.Length == 0) return false;

            var M = smr.transform.localToWorldMatrix;
            bool any = false;
            int step = Mathf.Max(1, stride);

            for (int i = 0; i < verts.Length; i += step)
            {
                Vector3 w = M.MultiplyPoint3x4(verts[i]);
                Vector3 vp = cam.WorldToViewportPoint(w);
                if (vp.z <= 0f) continue;
                any = true;
                minX = Mathf.Min(minX, vp.x);
                minY = Mathf.Min(minY, vp.y);
                maxX = Mathf.Max(maxX, vp.x);
                maxY = Mathf.Max(maxY, vp.y);
            }
            return any;
        }
        finally
        {
            if (Application.isPlaying) Destroy(baked);
            else DestroyImmediate(baked);
        }
    }

    // === YENÝ: Geniþletme + min boyut ===
    void ApplyExpandAndMinSize(ref float minX, ref float minY, ref float maxX, ref float maxY)
    {
        // Ýlk hali [0..1] normalize viewport uzayýnda
        float w = Mathf.Max(0f, maxX - minX);
        float h = Mathf.Max(0f, maxY - minY);

        // 1) Simetrik geniþletme miktarýný hesapla
        float addXNorm = 0f;
        float addYNorm = 0f;

        switch (expandMode)
        {
            case ExpandMode.Pixels:
                addXNorm = (expandAmount > 0f) ? (expandAmount / Mathf.Max(1, outputWidth)) : 0f;
                addYNorm = (expandAmount > 0f) ? (expandAmount / Mathf.Max(1, outputHeight)) : 0f;
                break;

            case ExpandMode.PercentOfBox:
                addXNorm = w * Mathf.Max(0f, expandAmount);
                addYNorm = h * Mathf.Max(0f, expandAmount);
                break;

            case ExpandMode.PercentOfImage:
                addXNorm = Mathf.Max(0f, expandAmount);
                addYNorm = Mathf.Max(0f, expandAmount);
                break;

            case ExpandMode.None:
            default:
                addXNorm = addYNorm = 0f;
                break;
        }

        // Her iki yana yarý yarý ekle
        minX -= addXNorm;
        maxX += addXNorm;
        minY -= addYNorm;
        maxY += addYNorm;

        // 2) Minimum boyut korumasý (piksel cinsinden)
        float minWNorm = (float)minBoxPixels / Mathf.Max(1, outputWidth);
        float minHNorm = (float)minBoxPixels / Mathf.Max(1, outputHeight);

        if ((maxX - minX) < minWNorm)
        {
            float need = (minWNorm - (maxX - minX)) * 0.5f;
            minX -= need; maxX += need;
        }
        if ((maxY - minY) < minHNorm)
        {
            float need = (minHNorm - (maxY - minY)) * 0.5f;
            minY -= need; maxY += need;
        }

        // 3) Opsiyonel clamp
        if (keepInside01)
        {
            minX = Mathf.Clamp01(minX);
            minY = Mathf.Clamp01(minY);
            maxX = Mathf.Clamp01(maxX);
            maxY = Mathf.Clamp01(maxY);
        }
    }

}
