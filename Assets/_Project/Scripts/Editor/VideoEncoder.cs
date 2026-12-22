using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace MFR.Editor
{
    /// <summary>
    /// Turns frames saved by the game's "-mfrvideo" tool into a silent H.264 MP4 (CrazyGames preview video):
    /// -executeMethod MFR.Editor.VideoEncoder.Encode -mfrframes &lt;folder&gt; -mfrout &lt;file.mp4&gt;
    /// [-mfrstart N] [-mfrcount N] [-mfrcover image] [-mfrcoverframes N]. The optional cover image is shown first.
    /// Several videos in one run: repeat the whole group after a "-mfrnext" argument.
    /// </summary>
    public static class VideoEncoder
    {
        public static void Encode()
        {
            var all = Environment.GetCommandLineArgs();
            int from = Array.IndexOf(all, "-mfrframes");
            while (from >= 0)
            {
                int next = Array.IndexOf(all, "-mfrnext", from);
                int to = next < 0 ? all.Length : next;
                var args = new string[to - from];
                Array.Copy(all, from, args, 0, args.Length);
                One(args);
                from = next < 0 ? -1 : Array.IndexOf(all, "-mfrframes", next);
            }
        }

        private static string Arg(string[] a, string name, string fallback = null)
        {
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        private static void One(string[] a)
        {
            string dir = Arg(a, "-mfrframes"), output = Arg(a, "-mfrout");
            int start = int.Parse(Arg(a, "-mfrstart", "0")), count = int.Parse(Arg(a, "-mfrcount", "510"));
            string cover = Arg(a, "-mfrcover");
            int coverFrames = int.Parse(Arg(a, "-mfrcoverframes", "30"));

            var src = new Texture2D(2, 2, TextureFormat.RGB24, false);
            src.LoadImage(File.ReadAllBytes(Path.Combine(dir, $"f{start:D5}.jpg")));
            int w = src.width, h = src.height;
            var frame = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var attrs = new VideoTrackAttributes
            {
                frameRate = new MediaRational(30),
                width = (uint)w,
                height = (uint)h,
                includeAlpha = false,
                bitRateMode = Arg(a, "-mfrbitrate", "high") == "low" ? VideoBitrateMode.Low
                    : Arg(a, "-mfrbitrate", "high") == "medium" ? VideoBitrateMode.Medium : VideoBitrateMode.High,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            int written = 0;
            using (var enc = new MediaEncoder(output, attrs))
            {
                if (!string.IsNullOrEmpty(cover) && File.Exists(cover))
                {
                    src.LoadImage(File.ReadAllBytes(cover));
                    if (src.width == w && src.height == h)
                    {
                        frame.SetPixels32(src.GetPixels32());
                        frame.Apply(false);
                        for (int i = 0; i < coverFrames; i++) { enc.AddFrame(frame); written++; }
                    }
                    else Debug.LogWarning($"[MFR] Cover {src.width}x{src.height} does not match frames {w}x{h}: skipped");
                }
                for (int i = 0; i < count; i++)
                {
                    string f = Path.Combine(dir, $"f{start + i:D5}.jpg");
                    if (!File.Exists(f)) break;
                    src.LoadImage(File.ReadAllBytes(f));
                    frame.SetPixels32(src.GetPixels32());
                    frame.Apply(false);
                    enc.AddFrame(frame);
                    written++;
                }
            }
            Debug.Log($"[MFR] Video written: {output} {w}x{h}, {written} frames ({written / 30f:0.0} s), {new FileInfo(output).Length / 1048576f:0.0} MB");
        }
    }
}
