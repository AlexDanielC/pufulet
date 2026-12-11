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
        //  name        clip       fps   loop   blend breathe frames
        A("idle",      "sit",      3f,   true,  .16f, .010f, 0, 0, 0, 1, 12, 13, 12, 0, 0, 7, 7, 0, 0, 1, 1, 0);
        A("blink",     "sit",      9f,   false, .07f, .010f, 12, 13, 13, 12, 0);
        A("sit",       "sit",      5f,   true,  .16f, .010f, 0, 0, 8, 9, 10, 10, 11, 8, 0, 0, 0, 8, 9, 11, 8, 0, 12, 13, 12, 0);
        A("content",   "sit",      2.5f, true,  .28f, .014f, 2, 3, 4, 4, 3, 13, 13, 3, 4, 5);
        A("walk",      "walk",     11f,  true,  .07f, 0,     0, 1, 2, 3, 4, 5, 6, 7);
        A("run",       "run",      17f,  true,  .05f, 0,     0, 1, 2, 3, 4, 5, 6, 7);
        A("stretch",   "stretch",  4f,   false, .18f, 0,     0, 1, 2, 3, 3, 4, 5, 5, 4, 6, 1, 7, 7);
        A("yawn",      "stretch",  4f,   false, .20f, 0,     1, 1, 4, 5, 5, 5, 4, 6, 1);
        A("groom",     "groom",    5f,   true,  .12f, .008f, 0, 1, 2, 3, 4, 3, 4, 3, 4, 5, 5, 2, 3, 4, 3, 4, 5, 6, 7, 7);
        A("play",      "play",     6f,   true,  .10f, 0,     0, 0, 1, 2, 3, 4, 5, 6, 6, 5, 4, 3, 2, 3, 4, 5, 6, 7, 7);
        A("bat",       "play",     9f,   true,  .07f, 0,     2, 3, 4, 5, 6, 5, 4, 3);
        A("settle",    "sleep",    2.5f, false, .32f, .015f, 0, 1, 2, 3, 3, 4, 5, 6, 7);
        A("wake",      "sleep",    3f,   false, .26f, .015f, 5, 4, 3, 2, 1, 0);
        A("doze",      "sleep",    1f,   true,  .40f, .020f, 3, 2);
        A("sleep1",    "sleep",    .4f,  true,  .90f, .028f, 6, 7);
        A("sleep2",    "sleep",    .3f,  true,  .90f, .028f, 5, 4, 5, 6);
        A("funkyin",   "funky",    2.2f, false, .34f, .010f, 0, 1, 2, 2, 3, 4, 5);
        A("funkyout",  "funky",    2.5f, false, .34f, .010f, 3, 2);
        A("sleep3",    "funky",    .5f,  true,  .90f, .026f, 5, 6, 7, 6);
        A("roll",      "roll",     4.5f, false, .14f, 0,     0, 1, 2, 3, 4, 5, 4, 5, 4, 3, 2, 3, 4, 5, 6, 6, 7);
        A("wiggle",    "roll",     4f,   true,  .16f, 0,     3, 4, 5, 4);
        A("belly",     "roll",     1.8f, true,  .30f, .014f, 4, 5);
        A("curious",   "emo",      1f,   true,  .18f, .010f, 0, 6, 6, 0);
        A("lookup",    "emo",      1f,   true,  .18f, .010f, 7);
        A("eatstart",  "food",     3f,   false, .20f, 0,     0, 0, 1);
        A("eat",       "food",     4f,   true,  .12f, 0,     2, 2, 2, 1, 2, 2, 1);
        A("eatend",    "food",     1f,   true,  .20f, .012f, 3);
        A("drinkstart","food",     3f,   false, .20f, 0,     4, 4, 5);
        A("drink",     "food",     4.5f, true,  .10f, 0,     6, 5, 6, 6, 5, 6);
        A("drinkend",  "food",     1f,   true,  .20f, .012f, 7);
        A("meow",      "emo",      6f,   false, .09f, 0,     0, 2, 1, 1, 1, 2, 4, 0);
        A("peek",      "emo",      1.6f, true,  .12f, 0,     0, 0, 6, 2, 2, 4);
        A("peekblink", "sit",      5f,   true,  .10f, 0,     0, 0, 0, 0, 12, 13, 12, 0, 0, 13, 0);
        A("crouch",    "jump",     4f,   true,  .10f, 0,     1);
        A("rise",      "jump",     8f,   false, .06f, 0,     2, 2, 3);
        A("apex",      "jump",     4f,   true,  .12f, 0,     3);
        A("fall",      "jump",     4f,   true,  .12f, 0,     4);
        A("leap",      "jump",     4f,   true,  .08f, 0,     2);
        A("land",      "jump",     9f,   false, .05f, 0,     5, 6, 6, 7);
        A("hang",      "jump",     4f,   true,  .12f, 0,     2);
        A("love",      "love",     1f,   true,  .18f, .014f, 0);
        A("happy",     "emo",      2f,   true,  .14f, .012f, 4, 4, 2);
        A("surprised", "emo",      1f,   true,  .06f, .006f, 3);
        A("dizzy",     "emo",      1f,   true,  .14f, 0,     5);
        A("box",       "box",      1f,   true,  .16f, .010f, 0);
        A("boxhide",   "boxhide",  1f,   true,  .16f, .012f, 0);
        A("reach",     "reach",    1f,   true,  .08f, 0,     0);
        A("hello",     "hi",       6f,   false, .12f, 0,     0, 1, 2, 3, 4, 4, 5, 6, 8, 9, 10, 11, 10, 9, 10, 11, 10, 9, 10, 12, 13, 14, 15, 15);
        A("wave",      "hi",       7f,   false, .11f, 0,     8, 9, 10, 11, 10, 9, 10, 11, 10, 9, 10, 12, 13, 14, 15);
        A("back",      "back",     1f,   true,  .22f, .012f, 0);
        A("laptop",    "laptop",   1f,   true,  .30f, .014f, 0);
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
