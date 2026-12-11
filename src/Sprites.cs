using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;

class Frame { public Bitmap Right, Left; public float W, H, AX, AY; }

class Anim
{
    public string Clip; public int[] Seq; public float Fps, Blend, Breathe; public bool Loop;
    public Anim(string clip, float fps, bool loop, float blend, float breathe, int[] seq) { Clip = clip; Fps = fps; Loop = loop; Blend = blend; Breathe = breathe; Seq = seq; }
}

class Sprites
{
    public readonly Dictionary<string, List<Frame>> Clips = new Dictionary<string, List<Frame>>();
    public static readonly Dictionary<string, Anim> Anims = new Dictionary<string, Anim>();

    static void A(string name, string clip, float fps, bool loop, float blend, float breathe, params int[] seq) { Anims[name] = new Anim(clip, fps, loop, blend, breathe, seq); }
    static Sprites()
    {
        //  name        clip        fps   loop   blend breathe frames
        A("idle",      "idle",      3f,   true,  .22f, .010f, 0, 0, 1, 1, 2, 2, 7, 3, 3, 4, 4, 3, 2, 10, 1);
        A("blink",     "idle",      9f,   false, .07f, .010f, 5, 7, 8, 7, 5);
        A("sit",       "sit",       4f,   true,  .18f, .012f, 0, 1, 2, 2, 2, 1, 0, 0, 1, 2, 3, 3, 2, 1);
        A("content",   "sit",       1.6f, true,  .35f, .016f, 3, 4, 5, 4);
        A("walk",      "walk",      11f,  true,  .07f, 0,     0, 1, 2, 3, 4, 5, 6, 7);
        A("run",       "run",       14f,  true,  .05f, 0,     6, 4, 1, 5, 3);
        A("stretch",   "stretch",   5f,   false, .16f, 0,     0, 1, 2, 3, 3, 3, 3, 2, 0, 5, 5);
        A("groom",     "groom",     5f,   true,  .12f, .008f, 0, 1, 0, 1, 0, 1, 2, 3, 2, 3, 4, 3, 2, 3, 4, 5, 5, 6);
        A("play",      "play",      6f,   true,  .10f, 0,     0, 1, 2, 3, 4, 5, 6, 5, 6, 7, 8, 7, 8, 6, 5, 4, 3, 2);
        A("bat",       "play",      9f,   true,  .07f, 0,     4, 5, 6, 5, 7, 8, 7, 6);
        A("settle",    "sleep",     2f,   false, .40f, .02f,  8, 0, 1, 1);
        A("sleep1",    "sleep",     .4f,  true,  .90f, .028f, 2, 3);
        A("sleep2",    "sleep",     1f,   true,  .90f, .028f, 5);
        A("sleep3",    "sleep",     1f,   true,  .90f, .028f, 9);
        A("sleep4",    "roll",      1f,   true,  .90f, .028f, 5);
        A("doze",      "sleep",     1f,   true,  .50f, .020f, 8);
        A("roll",      "roll",      5f,   false, .12f, 0,     0, 1, 2, 3, 4, 3, 4, 3, 2, 1, 2, 3, 4, 3, 5);
        A("wiggle",    "roll",      4f,   true,  .14f, 0,     1, 2, 3, 4, 3, 2);
        A("curious",   "curious",   1.6f, true,  .20f, .010f, 0, 1, 4, 5, 1, 0);
        A("lookup",    "curious",   1f,   true,  .20f, .010f, 6, 6, 5, 2);
        A("eat",       "eat",       5f,   true,  .12f, 0,     1, 2, 3, 2, 1, 2, 6, 2, 3, 6);
        A("eatstart",  "eat",       3f,   false, .20f, 0,     0, 0, 1);
        A("drink",     "drink",     5f,   true,  .10f, 0,     0, 1, 2, 1, 3, 1, 2, 1);
        A("meow",      "meow",      6f,   false, .09f, 0,     0, 1, 2, 4, 2, 1, 0, 0);
        A("peek",      "peek",      4f,   true,  .12f, 0,     0, 0, 5, 1, 2, 3, 3, 3, 4, 3, 3, 5, 0);
        A("peekblink", "blinkpeek", 5f,   true,  .10f, 0,     0, 0, 0, 0, 4, 4, 1, 2, 3, 1, 0, 0);
        A("crouch",    "jump",      4f,   true,  .10f, 0,     0);
        A("rise",      "jump",      8f,   false, .06f, 0,     1, 2);
        A("apex",      "jump",      4f,   true,  .12f, 0,     3);
        A("fall",      "jump",      4f,   true,  .12f, 0,     4);
        A("land",      "jump",      7f,   false, .05f, 0,     5, 6);
        A("hang",      "jump",      4f,   true,  .12f, 0,     2);
        A("love",      "love",      1f,   true,  .18f, .014f, 0);
        A("happy",     "happy",     1f,   true,  .18f, .012f, 0);
        A("yawn",      "yawn",      1f,   true,  .25f, .02f,  0);
        A("surprised", "surprised", 1f,   true,  .06f, .006f, 0);
        A("dizzy",     "dizzy",     1f,   true,  .14f, 0,     0);
        A("box",       "box",       1f,   true,  .16f, .010f, 0);
        A("boxhide",   "boxhide",   1f,   true,  .16f, .020f, 0);
        A("butt",      "behind",    1f,   true,  .16f, .008f, 0);
        A("reach",     "reach",     1f,   true,  .08f, 0,     0);
        A("back",      "back",      1f,   true,  .22f, .012f, 0);
        A("laptop",    "laptop",    1f,   true,  .30f, .014f, 0);
        A("belly",     "belly",     1f,   true,  .18f, .012f, 0);
    }

    public Sprites(float scale)
    {
        var asm = Assembly.GetExecutingAssembly();
        using (var atlas = new Bitmap(asm.GetManifestResourceStream("atlas.png")))
        using (var r = new StreamReader(asm.GetManifestResourceStream("atlas.txt")))
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                var p = line.Split(' '); if (p.Length < 8) continue;
                int x = int.Parse(p[2]), y = int.Parse(p[3]), w = int.Parse(p[4]), h = int.Parse(p[5]);
                float ax = float.Parse(p[6], CultureInfo.InvariantCulture), ay = float.Parse(p[7], CultureInfo.InvariantCulture);
                int W = Math.Max(1, (int)Math.Round(w * scale)), H = Math.Max(1, (int)Math.Round(h * scale));
                var f = new Frame(); f.W = W; f.H = H; f.AX = ax * W / w; f.AY = ay * H / h;
                f.Right = Cut(atlas, x, y, w, h, W, H, scale);
                f.Left = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(f.Left))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.TranslateTransform(W, 0); g.ScaleTransform(-1, 1); g.DrawImage(f.Right, 0, 0, W, H);
                }
                List<Frame> l; if (!Clips.TryGetValue(p[0], out l)) Clips[p[0]] = l = new List<Frame>();
                l.Add(f);
            }
        }
    }
    static Bitmap Cut(Bitmap atlas, int x, int y, int w, int h, int W, int H, float scale)
    {
        var b = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b))
        using (var ia = new ImageAttributes())
        {
            g.InterpolationMode = scale == 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half; ia.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(atlas, new Rectangle(0, 0, W, H), x, y, w, h, GraphicsUnit.Pixel, ia);
        }
        return b;
    }
    public void Dispose() { foreach (var l in Clips.Values) foreach (var f in l) { f.Right.Dispose(); f.Left.Dispose(); } }
}
