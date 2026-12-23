using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Use the same text element as the ranks. Render once so world badges and UI
        // can share the layout without a CPU readback or an extra camera.
        internal static Texture ViewerInitial(string sender)
        {
            if (string.IsNullOrWhiteSpace(sender)) return null;
            string initial = System.Globalization.StringInfo.GetNextTextElement(sender.Trim()).ToUpperInvariant();
            Font font = GameLanguage.Font ? GameLanguage.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            using var generator = new TextGenerator();
            var settings = new TextGenerationSettings {
                font = font, fontSize = 44, color = Color.white, scaleFactor = 1, lineSpacing = 1,
                textAnchor = TextAnchor.MiddleCenter, pivot = Vector2.zero, generationExtents = Vector2.one * 64,
                horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow
            };
            if (!generator.Populate(initial, settings) || generator.vertexCount < 4) return null;
            var vertices = generator.verts;
            var bounds = new Bounds(vertices[0].position, Vector3.zero);
            foreach (var vertex in vertices) bounds.Encapsulate(vertex.position);
            Vector3 offset = new Vector3(32,32,0) - bounds.center;
            var tint = Color.HSVToRGB((initial[0] * 137 % 360) / 360f, .80f, .72f);
            var target = new RenderTexture(64,64,0) { name = "Viewer initial" };
            var previous = RenderTexture.active;
            GL.PushMatrix();
            try
            {
                RenderTexture.active = target;
                GL.LoadPixelMatrix(0,64,0,64);
                GL.Clear(true,true,Color.clear);
                Canvas.GetDefaultCanvasMaterial().SetPass(0);
                GL.Begin(GL.TRIANGLES);
                GL.Color(tint);
                GL.TexCoord2(.5f,.5f);
                for (int i=0;i<48;i++)
                {
                    GL.Vertex3(32,32,0);
                    for (int j=i;j<=i+1;j++)
                    {
                        float a = j * Mathf.PI / 24;
                        GL.Vertex3(32+32*Mathf.Cos(a),32+32*Mathf.Sin(a),0);
                    }
                }
                GL.End();
                font.material.SetPass(0);
                GL.Begin(GL.QUADS);
                GL.Color(Color.white);
                foreach (var v in vertices)
                {
                    GL.TexCoord2(v.uv0.x,v.uv0.y);
                    GL.Vertex(v.position + offset);
                }
                GL.End();
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
            }
            return target;
        }

        sealed class ViewerPhoto
        {
            internal Texture2D Texture;
            internal System.Action<Texture2D> Ready;
            internal float LastUse;
        }

        readonly Dictionary<string, ViewerPhoto> viewerPhotos = new();
        int activePhotos;
        float nextPhotoWarning;

        void PhotoWarning(string reason)
        {
            if (Time.unscaledTime < nextPhotoWarning) return;
            nextPhotoWarning = Time.unscaledTime + 5;
            Debug.LogWarning("[GiftAvatar] " + reason);
        }

        internal void RequestViewerPhoto(string url, System.Action<Texture2D> ready = null)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                if (ready == null) PhotoWarning("missing avatar URL");
                return;
            }
            url = url.Trim();
            if (url.StartsWith("//", System.StringComparison.Ordinal)) url = "https:" + url;
            if (url.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase)) url = "https://" + url.Substring(7);
            if (!System.Uri.TryCreate(url, System.UriKind.Absolute, out var uri) || uri.Scheme != "https" || !(
                uri.Host.EndsWith(".tiktokcdn.com", System.StringComparison.OrdinalIgnoreCase) ||
                uri.Host.EndsWith(".tiktokcdn-us.com", System.StringComparison.OrdinalIgnoreCase)))
            {
                PhotoWarning("invalid avatar URL");
                return;
            }
            url = uri.AbsoluteUri;
            if (viewerPhotos.TryGetValue(url, out var photo))
            {
                photo.LastUse = Time.unscaledTime;
                if (photo.Texture) ready?.Invoke(photo.Texture);
                else photo.Ready += ready;
                return;
            }
            if (viewerPhotos.Count >= 32 && !EvictViewerPhoto(null))
            {
                PhotoWarning("download capacity reached");
                return;
            }
            photo = new ViewerPhoto { Ready = ready, LastUse = Time.unscaledTime };
            viewerPhotos.Add(url, photo);
            StartCoroutine(DownloadViewerPhoto(url, photo));
        }

        long CachedPixels()
        {
            long pixels = 0;
            foreach (var item in viewerPhotos.Values)
                if (item.Texture) pixels += item.Texture.width * item.Texture.height;
            return pixels;
        }

        bool EvictViewerPhoto(ViewerPhoto keep)
        {
            string oldest = null;
            foreach (var pair in viewerPhotos)
                if (pair.Value != keep && pair.Value.Texture &&
                    (oldest == null || pair.Value.LastUse < viewerPhotos[oldest].LastUse))
                    oldest = pair.Key;
            if (oldest == null) return false;
            Destroy(viewerPhotos[oldest].Texture);
            viewerPhotos.Remove(oldest);
            return true;
        }

        IEnumerator DownloadViewerPhoto(string url, ViewerPhoto photo)
        {
            while (activePhotos >= 3) yield return null;
            activePhotos++;
            try
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    using var request = UnityWebRequestTexture.GetTexture(url, true);
                    request.redirectLimit = 2;
                    request.timeout = 8;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                        photo.Texture = DownloadHandlerTexture.GetContent(request);
                    if (photo.Texture)
                    {
                        if (photo.Texture.width > 2048 || photo.Texture.height > 2048)
                        {
                            Destroy(photo.Texture);
                            photo.Texture = null;
                            PhotoWarning("oversized image");
                            yield break;
                        }
                        // Keep at most eight megapixels across the cached originals.
                        while (CachedPixels() > 8 * 1024 * 1024)
                            if (!EvictViewerPhoto(photo)) break;
                        photo.Ready?.Invoke(photo.Texture);
                        yield break;
                    }
                    PhotoWarning($"download failed {request.result} HTTP {request.responseCode}");
                    if (request.responseCode >= 400 && request.responseCode < 500) yield break;
                    if (attempt == 0) yield return new WaitForSecondsRealtime(.4f);
                }
            }
            finally
            {
                activePhotos--;
                photo.Ready = null;
                if (!photo.Texture) viewerPhotos.Remove(url);
            }
        }
    }
}
