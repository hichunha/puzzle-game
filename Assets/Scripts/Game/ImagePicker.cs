using System;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Picks a picture from the device. Editor: file dialog. Android / iOS: needs the free "Native Gallery" package
    /// (https://github.com/yasirkula/UnityNativeGallery), used directly by the Android and iOS picker.
    /// </summary>
    public static class ImagePicker
    {
        private class Holder
        {
            public Action<byte[]> Ok;
            public Action<string> Fail;
            public void OnPick(string path)
            {
                if (string.IsNullOrEmpty(path)) { if (Fail != null) Fail(null); return; }   // cancelled
                try { if (Ok != null) Ok(System.IO.File.ReadAllBytes(path)); }
                catch (Exception e) { if (Fail != null) Fail("Không đọc được ảnh: " + e.Message); }
            }
        }

        private static Holder _keep;

        /// <summary>fail(null) = the player cancelled.</summary>
        public static void Pick(Action<byte[]> ok, Action<string> fail)
        {
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("Chọn ảnh đại diện", "", "png,jpg,jpeg");
            if (string.IsNullOrEmpty(path)) { if (fail != null) fail(null); return; }
            try { ok(System.IO.File.ReadAllBytes(path)); }
            catch (Exception e) { if (fail != null) fail("Không đọc được ảnh: " + e.Message); }
#elif UNITY_ANDROID || UNITY_IOS
            _keep = new Holder { Ok = ok, Fail = fail };
            try
            {
                NativeGallery.GetImageFromGallery(_keep.OnPick, "Choose profile picture", "image/*");
            }
            catch (Exception e)
            {
                if (fail != null) fail("Could not open the photo library: " + e.Message);
            }
#else
            if (fail != null) fail("Chọn ảnh từ máy chưa hỗ trợ trên nền tảng này.");
#endif
        }

        /// <summary>Crops to a centred square and scales to 256x256. Returns PNG bytes, or null if the file is not an image.</summary>
        public static byte[] ToAvatarPng(byte[] raw)
        {
            Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!src.LoadImage(raw)) { UnityEngine.Object.Destroy(src); return null; }
            int side = Mathf.Min(src.width, src.height);
            Vector2 scale = new Vector2(side / (float)src.width, side / (float)src.height);
            Vector2 offset = new Vector2((1f - scale.x) * 0.5f, (1f - scale.y) * 0.5f);
            RenderTexture rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt, scale, offset);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D dst = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            dst.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            byte[] png = dst.EncodeToPNG();
            UnityEngine.Object.Destroy(src);
            UnityEngine.Object.Destroy(dst);
            return png;
        }
    }
}
