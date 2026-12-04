using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Chang.Games
{
    public class BlurSnapshot : IDisposable
    {
        private const string MaterialPath = "UIBlur";
        private const int Downsample = 4;
        private static readonly int DirectionId = Shader.PropertyToID("_Direction");

        private Material _material;
        private RenderTexture _result;

        public Texture Texture => _result;
        public Rect UvRect { get; private set; }

        public async UniTask<bool> CaptureAsync(RectTransform area, CancellationToken ct)
        {
            await UniTask.WaitForEndOfFrame(ct);

            _material ??= UnityEngine.Resources.Load<Material>(MaterialPath);
            if (_material == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return false;
            }

            RenderTexture full = null;
            RenderTexture temp = null;

            try
            {
                full = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full);

                Release();
                int width = Mathf.Max(1, Screen.width / Downsample);
                int height = Mathf.Max(1, Screen.height / Downsample);
                _result = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear };
                temp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);

                Graphics.Blit(full, _result);
                _material.SetVector(DirectionId, new Vector4(1, 0, 0, 0));
                Graphics.Blit(_result, temp, _material);
                _material.SetVector(DirectionId, new Vector4(0, 1, 0, 0));
                Graphics.Blit(temp, _result, _material);

                UvRect = GetUvRect(area);
                return true;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Debug.LogError($"[{nameof(BlurSnapshot)}] [{nameof(CaptureAsync)}] {exception.Message}");
                Release();
                return false;
            }
            finally
            {
                if (full != null)
                {
                    full.Release();
                    UnityEngine.Object.Destroy(full);
                }

                if (temp != null)
                {
                    RenderTexture.ReleaseTemporary(temp);
                }
            }
        }

        public void Release()
        {
            if (_result == null)
            {
                return;
            }

            _result.Release();
            UnityEngine.Object.Destroy(_result);
            _result = null;
        }

        public void Dispose()
        {
            Release();
        }

        private static Rect GetUvRect(RectTransform area)
        {
            Canvas canvas = area.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera
                : null;

            Vector3[] corners = new Vector3[4];
            area.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);

            float x = min.x / Screen.width;
            float y = min.y / Screen.height;
            float width = (max.x - min.x) / Screen.width;
            float height = (max.y - min.y) / Screen.height;

            return SystemInfo.graphicsUVStartsAtTop
                ? new Rect(x, 1f - y, width, -height)
                : new Rect(x, y, width, height);
        }
    }
}
