using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace MarkdownUGUI.Services
{
    /// <summary>
    /// Default async sprite loader: supports resource:path, file://, http(s):// and caches tasks by URL.
    /// </summary>
    public sealed class UnityWebRequestAssetLoader : IMarkdownAssetLoader, IMarkdownAssetRetryController
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, Task<Sprite>> _cache = new Dictionary<string, Task<Sprite>>(StringComparer.Ordinal);
        private readonly float _timeoutSeconds;

        public UnityWebRequestAssetLoader(float timeoutSeconds = 0f)
        {
            _timeoutSeconds = timeoutSeconds;
        }

        public Task<Sprite> LoadSpriteAsync(string url, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return Task.FromException<Sprite>(new ArgumentException("Image URL is empty."));
            }
            url = url.Trim();
            if (!IsSupportedUrl(url))
            {
                return Task.FromException<Sprite>(new Exception("Unsupported image URL: " + url));
            }
            Task<Sprite> shared;
            lock (_lock)
            {
                // Failed requests are kept as a negative cache entry: scrolling/re-binding the same image
                // must not retry the network until ClearFailed(url)/ClearCache() is called explicitly.
                if (!_cache.TryGetValue(url, out shared) || shared.IsCanceled)
                {
                    shared = StartLoad(url);
                    _cache[url] = shared;
                }
            }
            return WaitWithCancellation(shared, cancellationToken);
        }

        public void ClearCache()
        {
            lock (_lock)
            {
                _cache.Clear();
            }
        }

        /// <summary>Remove a failed cached request so the next LoadSpriteAsync starts a fresh attempt.</summary>
        public bool ClearFailed(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            var key = url.Trim();
            lock (_lock)
            {
                if (_cache.TryGetValue(key, out var task) && (task.IsFaulted || task.IsCanceled))
                {
                    _cache.Remove(key);
                    return true;
                }
            }
            return false;
        }

        public static bool IsSupportedUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("resource:", StringComparison.OrdinalIgnoreCase);
        }

        private Task<Sprite> StartLoad(string url)
        {
            if (url.StartsWith("resource:", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var path = url.Substring("resource:".Length).TrimStart('/');
                    var sprite = Resources.Load<Sprite>(path);
                    if (sprite == null)
                    {
                        var texture = Resources.Load<Texture2D>(path);
                        if (texture != null)
                        {
                            sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                        }
                    }
                    if (sprite == null)
                    {
                        return Task.FromException<Sprite>(new Exception("Resource sprite not found: " + path));
                    }
                    return Task.FromResult(sprite);
                }
                catch (Exception ex)
                {
                    return Task.FromException<Sprite>(ex);
                }
            }
            return LoadWebAsync(url);
        }

        private static readonly HttpClient SharedHttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30),
        };

        private async Task<Sprite> LoadWebAsync(string url)
        {
            byte[] bytes;
            try
            {
                bytes = await DownloadBytesAsync(url);
            }
            catch (Exception unityError)
            {
                // UnityWebRequest refuses plain HTTP unless Player Settings > Allow downloads over HTTP is enabled.
                // Fall back to HttpClient for http:// URLs so existing http images still render even when that
                // project setting is locked down (or the editor has not reloaded it yet).
                if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    throw;
                }
                try
                {
                    bytes = await SharedHttpClient.GetByteArrayAsync(url);
                }
                catch (Exception fallbackError)
                {
                    throw new Exception(unityError.Message + " | HTTP fallback: " + fallbackError.Message, fallbackError);
                }
            }

            if (bytes == null || bytes.Length == 0)
            {
                throw new Exception("Image response was empty.");
            }
            return DecodeSprite(bytes);
        }

        private async Task<byte[]> DownloadBytesAsync(string url)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                if (_timeoutSeconds > 0f)
                {
                    request.timeout = Mathf.Max(1, Mathf.RoundToInt(_timeoutSeconds));
                }
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }
                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new Exception("Image load failed: " + request.error);
                }
                return request.downloadHandler != null ? request.downloadHandler.data : null;
            }
        }

        /// <summary>
        /// Decodes PNG / JPEG (Unity ImageConversion) and WebP (bundled libwebp on Windows, BitmapFactory on Android).
        /// </summary>
        private static Sprite DecodeSprite(byte[] bytes)
        {
            if (WebPImageDecoder.IsWebP(bytes))
            {
                var webpTexture = WebPImageDecoder.DecodeTexture(bytes);
                if (webpTexture == null)
                {
                    throw new Exception("WebP decode failed: " + (WebPImageDecoder.LastError ?? "unknown error"));
                }
                return CreateSprite(webpTexture);
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes, false))
                {
                    throw new Exception("Unsupported image data (supported formats: PNG, JPEG, WebP).");
                }
                return CreateSprite(texture);
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        private static Sprite CreateSprite(Texture2D texture)
        {
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "MarkdownImage";
            return sprite;
        }

        private static Task<Sprite> WaitWithCancellation(Task<Sprite> shared, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled)
            {
                return shared;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<Sprite>(cancellationToken);
            }
            if (shared.IsCompleted)
            {
                return shared;
            }
            var tcs = new TaskCompletionSource<Sprite>(TaskCreationOptions.RunContinuationsAsynchronously);
            var registration = cancellationToken.Register(() => tcs.TrySetCanceled());
            shared.ContinueWith(t =>
            {
                registration.Dispose();
                if (t.IsCanceled)
                {
                    tcs.TrySetCanceled();
                }
                else if (t.IsFaulted)
                {
                    tcs.TrySetException(t.Exception.InnerExceptions);
                }
                else
                {
                    tcs.TrySetResult(t.Result);
                }
            }, TaskScheduler.Default);
            return tcs.Task;
        }
    }
}
