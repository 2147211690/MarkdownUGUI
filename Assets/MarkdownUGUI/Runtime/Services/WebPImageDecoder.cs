using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MarkdownUGUI.Services
{
    /// <summary>
    /// Decodes WebP image bytes into a Texture2D. Unity 2022.2/2022.3's ImageConversion and
    /// DownloadHandlerTexture do not support WebP, so the default loader decodes WebP here:
    /// Windows uses the bundled native libwebp (Plugins/x86_64), Android uses BitmapFactory.
    /// </summary>
    public static class WebPImageDecoder
    {
        /// <summary>Human readable reason for the last failed decode (null when the last decode succeeded).</summary>
        public static string LastError { get; private set; }

        public static bool IsWebP(byte[] data)
        {
            return data != null
                && data.Length >= 12
                && data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F'
                && data[8] == 'W' && data[9] == 'E' && data[10] == 'B' && data[11] == 'P';
        }

        public static Texture2D DecodeTexture(byte[] data)
        {
            LastError = null;
            if (!IsWebP(data))
            {
                LastError = "Data is not a WebP image.";
                return null;
            }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            IntPtr pointer = IntPtr.Zero;
            try
            {
                pointer = WebPDecodeRGBA(data, (UIntPtr)data.Length, out var width, out var height);
                if (pointer == IntPtr.Zero || width <= 0 || height <= 0)
                {
                    LastError = "libwebp failed to decode the image.";
                    return null;
                }
                var byteCount = checked(width * height * 4);
                var rgba = new byte[byteCount];
                Marshal.Copy(pointer, rgba, 0, byteCount);
                var pixels = new Color32[width * height];
                for (var y = 0; y < height; y++)
                {
                    // libwebp returns rows top-to-bottom; Unity textures use bottom-left origin.
                    var sourceRow = (height - 1 - y) * width * 4;
                    var targetRow = y * width;
                    for (var x = 0; x < width; x++)
                    {
                        var source = sourceRow + x * 4;
                        pixels[targetRow + x] = new Color32(rgba[source], rgba[source + 1], rgba[source + 2], rgba[source + 3]);
                    }
                }
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                return texture;
            }
            catch (Exception ex)
            {
                LastError = ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException
                    ? "libwebp native plugin is missing or incompatible with this platform/build (expected Plugins/x86_64/libwebp.dll)."
                    : ex.Message;
                return null;
            }
            finally
            {
                if (pointer != IntPtr.Zero)
                {
                    WebPFree(pointer);
                }
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var factory = new AndroidJavaClass("android.graphics.BitmapFactory"))
                using (var bitmap = factory.CallStatic<AndroidJavaObject>("decodeByteArray", data, 0, data.Length))
                {
                    if (bitmap == null)
                    {
                        LastError = "Android BitmapFactory failed to decode the WebP image.";
                        return null;
                    }
                    var width = bitmap.Call<int>("getWidth");
                    var height = bitmap.Call<int>("getHeight");
                    if (width <= 0 || height <= 0)
                    {
                        LastError = "Android BitmapFactory returned an empty image.";
                        return null;
                    }
                    var argb = new int[width * height];
                    bitmap.Call("getPixels", argb, 0, width, 0, 0, width, height);
                    var pixels = new Color32[width * height];
                    for (var y = 0; y < height; y++)
                    {
                        var sourceRow = (height - 1 - y) * width;
                        var targetRow = y * width;
                        for (var x = 0; x < width; x++)
                        {
                            var color = argb[sourceRow + x];
                            pixels[targetRow + x] = new Color32(
                                (byte)((color >> 16) & 0xFF),
                                (byte)((color >> 8) & 0xFF),
                                (byte)(color & 0xFF),
                                (byte)((color >> 24) & 0xFF));
                        }
                    }
                    var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    texture.SetPixels32(pixels);
                    texture.Apply(false, false);
                    return texture;
                }
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return null;
            }
#else
            LastError = "WebP decoding is not supported on this platform.";
            return null;
#endif
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [DllImport("libwebp", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr WebPDecodeRGBA(byte[] data, UIntPtr dataSize, out int width, out int height);

        [DllImport("libwebp", CallingConvention = CallingConvention.Cdecl)]
        private static extern void WebPFree(IntPtr pointer);
#endif
    }
}
