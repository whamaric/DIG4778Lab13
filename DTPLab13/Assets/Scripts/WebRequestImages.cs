using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

[RequireComponent(typeof(Renderer))]
public class WebRequestImages : MonoBehaviour
{
    public enum ImageSelection { WikimediaCat, NASAImage, OpenAccessArt }

    [Header("Select which image to apply")]
    [SerializeField] private ImageSelection imageSelection = ImageSelection.WikimediaCat;

    private string materialTextureProperty = ""; // auto if empty

    private static readonly Dictionary<ImageSelection, string> Urls = new Dictionary<ImageSelection, string>
    {
        { ImageSelection.WikimediaCat, "https://upload.wikimedia.org/wikipedia/commons/thumb/1/15/Cat_August_2010-4.jpg/512px-Cat_August_2010-4.jpg" },
        { ImageSelection.NASAImage, "https://images-assets.nasa.gov/image/PIA25581/PIA25581~medium.jpg" },
        { ImageSelection.OpenAccessArt, "https://images.metmuseum.org/CRDImages/as/web-large/DP251139.jpg" }
    };

    private static readonly Dictionary<ImageSelection, Texture2D> CachedTextures = new();
    private static readonly HashSet<ImageSelection> InProgress = new();
    private static readonly Dictionary<ImageSelection, List<Action<Texture2D>>> PendingCallbacks = new();

    private static readonly string[] FallbackTextureProperties = { "_MainTex", "_BaseMap", "_BaseColorMap", "_UnlitColorMap" };

    private void Awake()
    {
        var r = GetComponent<Renderer>();
        if (r != null) _ = r.material; // instantiate
    }

    private void Start() => ApplySelectedToRenderer();

    private void OnValidate()
    {
        if (Application.isPlaying) ApplySelectedToRenderer();
    }

    private void ApplySelectedToRenderer()
    {
        var renderer = GetComponent<Renderer>();
        if (!renderer)
        {
            Debug.LogWarning("Renderer not found.");
            return;
        }
        ApplyToRenderer(renderer, imageSelection, materialTextureProperty);
    }

    public void GetWebImage(ImageSelection selection, Action<Texture2D> callback)
    {
        if (CachedTextures.TryGetValue(selection, out var cached) && cached != null)
        {
            callback?.Invoke(cached);
            return;
        }

        if (InProgress.Contains(selection))
        {
            if (!PendingCallbacks.ContainsKey(selection)) PendingCallbacks[selection] = new List<Action<Texture2D>>();
            PendingCallbacks[selection].Add(callback);
            return;
        }

        InProgress.Add(selection);
        if (!PendingCallbacks.ContainsKey(selection)) PendingCallbacks[selection] = new List<Action<Texture2D>>();
        PendingCallbacks[selection].Add(callback);

        StartCoroutine(DownloadImageCoroutine(selection, Urls[selection]));
    }

    private IEnumerator DownloadImageCoroutine(ImageSelection selection, string url)
    {
        Debug.Log($"[Image] Start download {selection}: {url}");
        var request = UnityWebRequestTexture.GetTexture(url);
        yield return request.SendWebRequest();

        bool success = request.result == UnityWebRequest.Result.Success;
        string contentType = request.GetResponseHeader("Content-Type");
        long responseCode = request.responseCode;
        Texture2D tex = null;

        if (success)
        {
            if (string.IsNullOrEmpty(contentType) || !contentType.ToLower().StartsWith("image"))
            {
                success = false;
                Debug.LogWarning($"[Image] Non-image content-type for {selection}: '{contentType}'");
            }
            else
            {
                tex = DownloadHandlerTexture.GetContent(request);
                if (tex == null)
                {
                    success = false;
                    Debug.LogWarning($"[Image] Decode failed for {selection}.");
                }
            }
        }

        if (!success)
            Debug.LogWarning($"[Image] Download failed {selection} code={responseCode} err={request.error} type={contentType}");

        CachedTextures[selection] = tex;
        InProgress.Remove(selection);

        if (PendingCallbacks.TryGetValue(selection, out var callbacks))
        {
            for (int i = 0; i < callbacks.Count; i++)
                callbacks[i]?.Invoke(tex);
            callbacks.Clear();
        }
    }

    public void ApplyToRenderer(Renderer targetRenderer, string property = "_MainTex") => ApplyToRenderer(targetRenderer, imageSelection, property);

    public void ApplyToRenderer(Renderer targetRenderer, ImageSelection selection, string propertyOverride = "_MainTex")
    {
        if (!targetRenderer)
        {
            Debug.LogWarning("Target renderer is null.");
            return;
        }

        GetWebImage(selection, tex =>
        {
            if (tex == null)
            {
                Debug.LogWarning($"No texture for {selection}.");
                return;
            }

            var mat = targetRenderer.material;
            if (!mat)
            {
                Debug.LogWarning("Material instance missing.");
                return;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            string chosen = propertyOverride;
            if (string.IsNullOrWhiteSpace(chosen) || !mat.HasProperty(chosen))
            {
                chosen = null;
                foreach (var p in FallbackTextureProperties)
                {
                    if (mat.HasProperty(p)) { chosen = p; break; }
                }
            }

            if (chosen != null) mat.SetTexture(chosen, tex); else mat.mainTexture = tex;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);

            if (mat.HasProperty("_MainTex") && mat.GetTextureScale("_MainTex") != Vector2.one) mat.SetTextureScale("_MainTex", Vector2.one);
            if (mat.HasProperty("_BaseMap") && mat.GetTextureScale("_BaseMap") != Vector2.one) mat.SetTextureScale("_BaseMap", Vector2.one);

            //Debug.Log($"[Apply] {selection} -> Material '{mat.name}' Shader='{mat.shader.name}' Set: chosen='{chosen ?? "mainTexture"}' size={tex.width}x{tex.height}");
            var reported = mat.mainTexture;
            //Debug.Log($"[Verify] mainTexture ref: {(reported != null ? reported.width + "x" + reported.height : "null")}");
        });
    }
}