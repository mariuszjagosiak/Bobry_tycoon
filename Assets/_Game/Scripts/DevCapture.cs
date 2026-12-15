#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BeaverTown
{
    /// <summary>
    /// Development only. F9 records the whole screen (6 s, 10 frames a second), F10 a 400x400 cut around the
    /// beaver or animal nearest to the middle (4 s, 20 a second). The frames are read back without waiting and
    /// the contact sheets are written on another thread after the recording.
    /// </summary>
    public class DevCapture : MonoBehaviour
    {
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "";

        public static string Folder
        {
            get
            {
                string root = Application.isEditor ? Path.Combine(Application.dataPath, "..") : Application.persistentDataPath;
                return Path.GetFullPath(Path.Combine(root, "Captures"));
            }
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f9Key.wasPressedThisFrame) Record(false);
            if (keys.f10Key.wasPressedThisFrame) Record(true);
        }

        public void Record(bool zoomed)
        {
            if (!Busy) StartCoroutine(Run(zoomed));
        }

        IEnumerator Run(bool zoomed)
        {
            Busy = true;
            Status = "REC";
            float seconds = zoomed ? 4f : 6f, fps = zoomed ? 20f : 10f;
            int columns = zoomed ? 5 : 4, rows = zoomed ? 8 : 5;
            int cellWidth = 400, cellHeight = zoomed ? 400 : 240;
            int count = CaptureMath.Frames(seconds, fps);

            int width = Screen.width, height = Screen.height;
            var screen = new RenderTexture(width, height, 0);
            var upright = new RenderTexture(width, height, 0) { useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear };
            int partWidth, partHeight;
            if (zoomed) partWidth = partHeight = Mathf.Min(CaptureMath.CropSize, Mathf.Min(width, height));
            else CaptureMath.Fit(width, height, cellWidth, cellHeight, out partWidth, out partHeight);
            var part = new RenderTexture(partWidth, partHeight, 0);

            var frames = new byte[count][];
            var times = new float[count];
            int pending = 0;
            Transform target = null;
            Vector3 targetAt = Vector3.zero;
            if (zoomed) target = FindTarget(out targetAt);

            var wait = new WaitForEndOfFrame();
            yield return wait; // the panel of the dev tools is hidden from the next picture on
            float start = Time.unscaledTime;
            int taken = 0;
            while (taken < count)
            {
                yield return wait;
                float now = Time.unscaledTime - start;
                if (now < taken / fps) continue;
                if (Screen.width != width || Screen.height != height) break; // the window changed its size

                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                // On Direct3D and the like the captured picture is upside down.
                if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(screen, upright, new Vector2(1f, -1f), new Vector2(0f, 1f));
                else Graphics.Blit(screen, upright);

                if (zoomed)
                {
                    if (target != null) targetAt = target.position;
                    Camera cam = Camera.main;
                    Vector3 at = cam != null ? cam.WorldToScreenPoint(targetAt + new Vector3(0f, 0.4f, 0f)) : new Vector3(width, height) * 0.5f;
                    int x = CaptureMath.CropStart(at.x, partWidth, width), y = CaptureMath.CropStart(at.y, partHeight, height);
                    Graphics.Blit(upright, part, new Vector2((float)partWidth / width, (float)partHeight / height),
                                  new Vector2((float)x / width, (float)y / height));
                }
                else Graphics.Blit(upright, part);

                int frame = taken++;
                times[frame] = now;
                pending++;
                AsyncGPUReadback.Request(part, 0, TextureFormat.RGBA32, request =>
                {
                    pending--;
                    if (!request.hasError) frames[frame] = request.GetData<byte>().ToArray();
                });
            }
            Status = "saving...";
            while (pending > 0) yield return null;
            screen.Release();
            upright.Release();
            part.Release();
            Destroy(screen);
            Destroy(upright);
            Destroy(part);

            string folder = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + (zoomed ? "_zoom" : ""));
            string error = null;
            var writer = new Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    int sheetWidth = columns * cellWidth, sheetHeight = rows * cellHeight;
                    for (int s = 0; s < CaptureMath.Sheets(taken, columns, rows); s++)
                    {
                        var sheet = new byte[sheetWidth * sheetHeight * 4];
                        for (int i = 3; i < sheet.Length; i += 4) sheet[i] = 255;
                        for (int f = s * columns * rows; f < Math.Min(taken, (s + 1) * columns * rows); f++)
                        {
                            CaptureMath.Cell(f, columns, rows, cellWidth, cellHeight, out _, out int x, out int y);
                            if (frames[f] != null)
                                CaptureMath.Paste(sheet, sheetWidth, frames[f], partWidth, partHeight,
                                                  x + (cellWidth - partWidth) / 2, y + (cellHeight - partHeight) / 2);
                            CaptureMath.DrawLabel(sheet, sheetWidth, x + 4, y + cellHeight - 4, CaptureMath.Label(f, times[f]), 3);
                        }
                        byte[] png = ImageConversion.EncodeArrayToPNG(sheet, GraphicsFormat.R8G8B8A8_SRGB, (uint)sheetWidth, (uint)sheetHeight);
                        File.WriteAllBytes(Path.Combine(folder, "sheet_" + (s + 1) + ".png"), png);
                    }
                }
                catch (Exception e)
                {
                    error = e.Message;
                }
            });
            writer.Start();
            while (writer.IsAlive) yield return null;

            if (error != null) Debug.LogError("Capture: could not save: " + error);
            else Debug.Log("Capture: " + taken + " frames saved in " + folder);
            Status = error == null ? "saved " + taken + " frames" : "save failed";
            Busy = false;
        }

        // The beaver (also a builder) or animal nearest to the middle of the screen.
        static Transform FindTarget(out Vector3 at)
        {
            var found = new List<Transform>();
            foreach (BeaverSpriteAnimator beaver in FindObjectsByType<BeaverSpriteAnimator>())
            {
                if (beaver.DevVisible) found.Add(beaver.transform);
            }
            foreach (BridgeVisuals bridge in BridgeVisuals.DevAll) found.AddRange(bridge.DevAnimals());

            Camera cam = Camera.main;
            var xs = new List<float>();
            var ys = new List<float>();
            foreach (Transform t in found)
            {
                Vector3 p = cam != null ? cam.WorldToScreenPoint(t.position) : t.position;
                xs.Add(p.x);
                ys.Add(p.y);
            }
            int best = CaptureMath.Nearest(xs, ys, Screen.width * 0.5f, Screen.height * 0.5f);
            // Nobody to follow: the middle of the screen.
            at = best >= 0 ? found[best].position
                 : cam != null ? cam.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 10f)) - new Vector3(0f, 0.4f, 0f) : Vector3.zero;
            return best >= 0 ? found[best] : null;
        }
    }
}
#endif
