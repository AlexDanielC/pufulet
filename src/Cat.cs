using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

enum Mode { Ground, Air, Held }

class Bit { public char K; public float X, Y, VX, VY, Age, Life, Size, Wob; }

/// Body: where she is, how she falls, how she is drawn.  What she wants is in Brain.cs.
partial class Cat
{
    public float S; public readonly Random Rnd = new Random(); public Sprites Spr; public bool Headless, Tucked;
    public float X, Y, VX, VY; public Mode Mode = Mode.Air; public int Facing = 1;
    public Rectangle Area, Screen_; public List<Ledge> Map = new List<Ledge>();
    public IntPtr On = IntPtr.Zero; Native.RECT onRect; public float Impact;
    public readonly Yarn Ball; public readonly Butterfly Fly;
    public Func<Point> Pointer = delegate { return Cursor.Position; };
    public Func<double> UserIdle = Native.UserIdleSeconds;
    public float Clock, Tickdt = 1 / 60f; float scanIn, pointerSpeed, thrown; Point lastPointer;

    // pose
    Anim anim; string animName; float animT, AnimRate = 1; int shownFrame = -1, shownFacing; string shownAnim;
    float sink, angle, pivot, sx = 1, sy = 1, squash, squashV, fade = 1, fadeLen = .1f, swing, swingV; bool shake;
    readonly List<Bit> bits = new List<Bit>(); string bubble; float bubbleT, bubbleLen;
    Surface pose, from, film; public PetWindow Win; public int CW, CH, GX, GY; Font bubbleFont, zFont;

    public Cat(bool headless) { Headless = headless; Ball = new Yarn(this); Fly = new Butterfly(this); }

    public void SetScale(float s)
    {
        if (Spr != null) Spr.Dispose();
        S = s; Spr = new Sprites(s);
        CW = (int)(440 * s); CH = (int)(370 * s); GX = CW / 2; GY = (int)(300 * s);
        if (pose != null) { pose.Dispose(); from.Dispose(); bubbleFont.Dispose(); zFont.Dispose(); }
        pose = new Surface(CW, CH); from = new Surface(CW, CH); fade = 1; shownFrame = -1;
        bubbleFont = new Font("Segoe UI", 15 * s, FontStyle.Bold, GraphicsUnit.Pixel); zFont = new Font("Consolas", 22 * s, FontStyle.Bold, GraphicsUnit.Pixel);
        if (Headless) film = new Surface(CW, CH);
        else if (Win != null) { Win.Size = new Size(CW, CH); Win.Alloc(CW, CH); }
        Invalidate();
    }

    /// She arrives from behind the taskbar; where there is none, by dropping in from the top of the screen.
    public void Start()
    {
        FindScreen(Point.Empty); Anim_("fall");
        if (Area.Bottom < Screen_.Bottom) { X = Area.Left + Area.Width * .72f; Y = Area.Bottom; Mode = Mode.Ground; Do(Arrive(), "Arrive"); return; }
        X = Area.Left + Area.Width * .6f; Y = Area.Top + 40; Mode = Mode.Air; Do(Landing(), "Landing");
    }
    void FindScreen(Point p) { var s = System.Windows.Forms.Screen.FromPoint(p); Area = s.WorkingArea; Screen_ = s.Bounds; }

    // ---------------------------------------------------------------- animation
    void Anim_(string name) { Anim_(name, false); }
    void Anim_(string name, bool restart)
    {
        if (animName == name && !restart) return;
        animName = name; anim = Sprites.Anims[name]; animT = 0; AnimRate = 1;
    }
    bool AnimDone { get { return animT * anim.Fps >= anim.Seq.Length; } }
    int FrameNow()
    {
        int i = (int)(animT * anim.Fps); i = anim.Loop ? i % anim.Seq.Length : Math.Min(i, anim.Seq.Length - 1);
        return anim.Seq[i];
    }
    void Squash(float v) { squashV += v; }

    // ---------------------------------------------------------------- one step of life
    public void Tick(float dt)
    {
        Tickdt = dt; Clock += dt; scanIn -= dt;
        var p = Pointer(); float px = p.X - lastPointer.X, py = p.Y - lastPointer.Y; lastPointer = p;
        pointerSpeed += (Math.Min((float)Math.Sqrt(px * px + py * py) / dt, 6000) - pointerSpeed) * Math.Min(1, dt * 6);
        if (scanIn <= 0) { scanIn = .25f; Look(); }
        Feel(dt); Think(); Move(dt);
        Ball.Tick(dt); Fly.Tick(dt);
        animT += dt * AnimRate;
        squashV += (-squash * 260 - squashV * 17) * dt; squash = Math.Max(-.35f, Math.Min(.35f, squash + squashV * dt));
        if (bubble != null && (bubbleT += dt) > bubbleLen) bubble = null;
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            var b = bits[i]; b.Age += dt; b.X += b.VX * dt + (float)Math.Sin(b.Age * 4 + b.Wob) * 10 * S * dt; b.Y += b.VY * dt;
            if (b.Age > b.Life) bits.RemoveAt(i);
        }
        if (Headless || !Tucked) Draw(dt);
    }

    void Look()
    {
        Map = Ledges.Scan(Area, S);
        if (Mode == Mode.Ground && On != IntPtr.Zero)
        {
            bool ok = false; foreach (var l in Map) if (l.Hwnd == On && X > l.L - 12 * S && X < l.R + 12 * S) ok = true;
            if (!ok) Slip();
        }
        if (Mode == Mode.Ground)
        {
            FindScreen(new Point((int)X, (int)Y - 10));
            if (On == IntPtr.Zero && Math.Abs(Y - Area.Bottom) > 1) { if (Y < Area.Bottom) Slip(); else Y = Area.Bottom; }
        }
        if (Headless) return;
        bool hide = Hidden || Ledges.FullscreenOn(Screen_);
        if (hide != Tucked) { Tucked = hide; if (hide && Win != null) Win.HideNow(); Invalidate(); }
    }
    /// The floor vanished (window closed, minimised or covered).
    void Slip() { On = IntPtr.Zero; Mode = Mode.Air; VX = VY = 0; Do(Slipped(), "Slipped"); }

    float MinX { get { return Area.Left + 70 * S; } }
    float MaxX { get { return Area.Right - 70 * S; } }
    float InX(float x) { return Math.Max(MinX, Math.Min(MaxX, x)); }
    Ledge? Here() { if (On != IntPtr.Zero) foreach (var l in Map) if (l.Hwnd == On && X >= l.L - 12 * S && X <= l.R + 12 * S) return l; return null; }
    float Lo { get { var l = Here(); return l.HasValue ? l.Value.L + 20 * S : MinX; } }
    float Hi { get { var l = Here(); return l.HasValue ? l.Value.R - 20 * S : MaxX; } }

    void Move(float dt)
    {
        if (Mode == Mode.Ground)
        {
            if (On != IntPtr.Zero)
            {
                if (Native.IsIconic(On) || !Native.IsWindowVisible(On)) { Slip(); return; }
                var r = Native.Bounds(On); int dx = r.L - onRect.L;                        // ride along with the window
                if (dx != 0) for (int i = 0; i < Map.Count; i++) if (Map[i].Hwnd == On) { var l = Map[i]; l.L += dx; l.R += dx; Map[i] = l; }
                X += dx; Y = r.T; onRect = r;
            }
            X = Math.Max(Lo, Math.Min(Hi, X + VX * dt));
        }
        else if (Mode == Mode.Air)
        {
            float py = Y; VY = Math.Min(2600 * S, VY + 2600 * S * dt);
            X += VX * dt; Y += VY * dt;
            if (X < MinX) { X = MinX; VX = Math.Abs(VX) * .45f; } else if (X > MaxX) { X = MaxX; VX = -Math.Abs(VX) * .45f; }
            if (VY <= 0) return;
            foreach (var l in Map)
                if (py <= l.Y + 1 && Y >= l.Y && X > l.L && X < l.R) { On = l.Hwnd; onRect = Native.Bounds(On); Y = l.Y; Touch(); return; }
            if (Y >= Area.Bottom) { On = IntPtr.Zero; Y = Area.Bottom; Touch(); }
        }
        else
        {
            var c = Pointer(); float k = Math.Min(1, dt * 16), nx = c.X, ny = c.Y + 112 * S;
            VX += ((nx - X) / dt - VX) * k; VY += ((ny - Y) / dt - VY) * k; X = nx; Y = ny; FindScreen(c);
            float want = Math.Max(-55, Math.Min(55, VX * .035f / S)); swingV += ((want - swing) * 90 - swingV * 7) * dt; swing += swingV * dt;
            if (!Headless && (Control.MouseButtons & MouseButtons.Left) == 0) Release();
        }
    }
    void Touch()
    {
        Impact = VY / S; VX = VY = 0; Mode = Mode.Ground; Squash(-Math.Min(5.5f, Impact * .0035f));
        for (int i = 0; i < (Impact > 900 ? 6 : 2); i++) Puff((Rnd.Next(2) * 2 - 1) * 40);
    }
    public void PickUp() { Mode = Mode.Held; On = IntPtr.Zero; VX = VY = swing = swingV = 0; Do(Dangle(), "Dangle"); }
    public void Release()
    {
        Mode = Mode.Air; On = IntPtr.Zero; float m = 1900 * S; VX = Math.Max(-m, Math.Min(m, VX)); VY = Math.Max(-m, Math.Min(m, VY));
        Y = Math.Min(Y, Area.Bottom - 2); X = InX(X);
        thrown = (float)Math.Sqrt(VX * VX + VY * VY) / S; Do(Landing(), "Landing");
    }
    /// Take off towards a point, with enough height to clear it.
    void Launch(float tx, float ty, float clear)
    {
        float g = 2600 * S, top = Math.Min(Y, ty) - clear * S, v = (float)Math.Sqrt(2 * g * (Y - top)), t = v / g + (float)Math.Sqrt(2 * Math.Max(0, ty - top) / g);
        VY = -v; VX = (tx - X) / t; Face(tx); Mode = Mode.Air; On = IntPtr.Zero; Squash(3f); Puff(-Facing * 30); Puff(-Facing * 45);
    }
    void Face(float tx) { if (Math.Abs(tx - X) > 3 * S) Facing = tx > X ? 1 : -1; }

    // ---------------------------------------------------------------- particles & speech
    void Emit(char k, float x, float y, float vx, float vy, float life, float size)
    {
        if (bits.Count > 40) return;
        var b = new Bit(); b.K = k; b.X = x * S; b.Y = y * S; b.VX = vx * S; b.VY = vy * S; b.Life = life; b.Size = size * S; b.Wob = (float)Rnd.NextDouble() * 6; bits.Add(b);
    }
    void Heart() { Emit('h', Rnd.Next(-45, 46), -Rnd.Next(120, 165), Rnd.Next(-14, 15), -Rnd.Next(38, 64), 1.5f, Rnd.Next(22, 36) / 10f); }
    void Puff(float x) { Emit('d', x + Rnd.Next(-8, 9), -6, x * .9f, -Rnd.Next(8, 26), .45f, Rnd.Next(9, 16)); }
    void Star() { Emit('s', Rnd.Next(-55, 56), -Rnd.Next(95, 155), Rnd.Next(-20, 21), -Rnd.Next(4, 22), .9f, Rnd.Next(7, 12)); }
    public void Say(string s) { Say(s, 1.9f); }
    public void Say(string s, float t) { if (Quiet) return; bubble = s; bubbleT = 0; bubbleLen = t; }

    // ---------------------------------------------------------------- drawing
    static readonly string[] heart = { ".##.##.", "#######", "#######", ".#####.", "..###..", "...#..." };
    long lastKey = -1; int lastX, lastY; bool wasLively;
    public void Invalidate() { lastKey = -1; lastX = int.MinValue; }
    static float Ease(float t) { return t * t * (3 - 2 * t); }

    unsafe void Draw(float dt)
    {
        int fi = FrameNow();
        if (fi != shownFrame || animName != shownAnim || Facing != shownFacing)
        {   // melt from whatever is on screen right now into the new frame
            bool clipChange = animName != shownAnim || Facing != shownFacing;
            if (shownFrame >= 0)
            {
                Surface.Lerp(from.Px, from.Px, pose.Px, CW * CH, Ease(fade)); fade = 0;
                fadeLen = clipChange ? Math.Max(anim.Blend, .09f) : Math.Min(anim.Blend, .9f / Math.Max(.5f, anim.Fps * AnimRate));
                if (Mode == Mode.Air) fadeLen = Math.Min(fadeLen, .09f);
            }
            shownFrame = fi; shownAnim = animName; shownFacing = Facing; lastKey = -1;
        }
        bool fading = fade < 1; fade = Math.Min(1, fade + dt / fadeLen);
        float br = anim.Breathe * (float)Math.Sin(Clock * (animName.StartsWith("sleep") ? 1.7 : 2.4));
        float rot = angle + (Mode == Mode.Held ? swing : 0) + (shake ? (float)Math.Sin(Clock * 34) * 2.2f : 0);
        float kx = sx * (1 - squash * .7f - br * .3f), ky = sy * (1 + squash + br);
        long key = (((((long)(kx * 400) * 2000) + (long)(ky * 400)) * 8000) + (long)(rot * 4 + 2000)) * 2000 + (long)sink;
        bool redraw = key != lastKey, lively = bubble != null || bits.Count > 0; lastKey = key;
        int wx = (int)Math.Round(X) - GX, wy = (int)Math.Round(Y) - GY;
        if (!redraw && !fading && !lively && !wasLively && wx == lastX && wy == lastY) return;   // nothing changed: do no work
        lastX = wx; lastY = wy; wasLively = lively;
        if (redraw)
        {
            var g = pose.G; pose.Clear(); var f = Spr.Clips[anim.Clip][fi]; var st = g.Save();
            if (sink > 0) g.SetClip(new Rectangle(0, 0, CW, GY));
            var img = Facing > 0 ? f.Right : f.Left; float ax = Facing > 0 ? f.AX : f.W - f.AX;
            if (Math.Abs(rot) < .1f && Math.Abs(kx - 1) < .002f && Math.Abs(ky - 1) < .002f)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(img, (int)Math.Round(GX - ax), (int)Math.Round(GY + sink - f.AY), (int)f.W, (int)f.H);
            }
            else
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TranslateTransform(GX, GY + sink + pivot * S); g.RotateTransform(rot * (Mode == Mode.Held ? 1 : Facing)); g.TranslateTransform(0, -pivot * S);
                g.ScaleTransform(kx, ky); g.DrawImage(img, -ax, -f.AY, f.W, f.H);
            }
            g.Restore(st); g.Flush(FlushIntention.Sync);
        }
        uint* dst = film != null ? film.Px : Win.Px; Graphics cg = film != null ? film.G : Win.G;
        Surface.Lerp(dst, from.Px, pose.Px, CW * CH, Ease(fade));
        Sparkles(cg); Speech(cg);
        if (film == null) Win.Present(wx, wy);
    }

    void Sparkles(Graphics g)
    {
        foreach (var b in bits)
        {
            float x = GX + b.X, y = GY + b.Y, q = b.Age / b.Life; int a = (int)(255 * Math.Max(0, Math.Min(1, Math.Min(b.Age * 8, (1 - q) * 2.5f)))); if (a < 1) continue;
            if (b.K == 'h')
            {
                float u = (float)Math.Max(1, Math.Round(b.Size)), x0 = (float)Math.Round(x), y0 = (float)Math.Round(y); g.SmoothingMode = SmoothingMode.None;
                using (var br = new SolidBrush(Color.FromArgb(a, 255, 110, 140))) using (var hi = new SolidBrush(Color.FromArgb(a, 255, 190, 205)))
                    for (int r = 0; r < heart.Length; r++) for (int c = 0; c < 7; c++) if (heart[r][c] == '#') g.FillRectangle(r == 1 && c == 1 ? hi : br, x0 + (c - 3) * u, y0 + r * u, u, u);
                g.SmoothingMode = SmoothingMode.AntiAlias;
            }
            else if (b.K == 'd') { float z = b.Size * (.6f + q); using (var br = new SolidBrush(Color.FromArgb(a * 130 / 255, 225, 215, 210))) g.FillEllipse(br, x - z / 2, y - z / 2, z, z * .7f); }
            else if (b.K == 's')
            {
                float z = b.Size * (float)Math.Abs(Math.Sin(b.Age * 5 + b.Wob)) + 1, w = z * .28f;
                using (var br = new SolidBrush(Color.FromArgb(a, 255, 215, 90))) g.FillPolygon(br, new[] { new PointF(x, y - z), new PointF(x + w, y - w), new PointF(x + z, y), new PointF(x + w, y + w), new PointF(x, y + z), new PointF(x - w, y + w), new PointF(x - z, y), new PointF(x - w, y - w) });
            }
            else
            {
                Color c = b.K == '!' ? Color.FromArgb(a, 255, 130, 170) : Color.FromArgb(a, 205, 185, 255);
                float k = b.Size / S; var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k);
                using (var dk = new SolidBrush(Color.FromArgb(a * 200 / 255, 60, 45, 80))) using (var br = new SolidBrush(c)) { g.DrawString(b.K.ToString(), zFont, dk, 1.5f * S, 1.5f * S); g.DrawString(b.K.ToString(), zFont, br, 0, 0); }
                g.Restore(st);
            }
        }
    }
    void Speech(Graphics g)
    {
        if (bubble == null) return;
        float t = Math.Min(1, Math.Min(bubbleT / .16f, (bubbleLen - bubbleT) / .2f)); if (t <= .02f) return;
        var sz = g.MeasureString(bubble, bubbleFont); float w = sz.Width + 16 * S, h = sz.Height + 10 * S, x = GX + Facing * 34 * S, y = GY - 176 * S, r = 11 * S;
        var st = g.Save(); g.TranslateTransform(Math.Max(w / 2 + 4, Math.Min(CW - w / 2 - 4, x)), y); g.ScaleTransform(Ease(t), Ease(t));
        using (var p = new GraphicsPath())
        {
            var q = new RectangleF(-w / 2, -h, w, h);
            p.AddArc(q.Left, q.Top, r * 2, r * 2, 180, 90); p.AddArc(q.Right - r * 2, q.Top, r * 2, r * 2, 270, 90); p.AddArc(q.Right - r * 2, q.Bottom - r * 2, r * 2, r * 2, 0, 90);
            p.AddLine(8 * S, 0, 0, 9 * S); p.AddLine(0, 9 * S, -6 * S, 0); p.AddArc(q.Left, q.Bottom - r * 2, r * 2, r * 2, 90, 90); p.CloseFigure();
            using (var br = new SolidBrush(Color.FromArgb(245, 255, 250, 252))) g.FillPath(br, p);
            using (var pn = new Pen(Color.FromArgb(150, 110, 120), 2 * S)) g.DrawPath(pn, p);
            using (var tb = new SolidBrush(Color.FromArgb(84, 60, 78))) g.DrawString(bubble, bubbleFont, tb, -sz.Width / 2, -h / 2 - sz.Height / 2);
        }
        g.Restore(st);
    }
    public Bitmap Film { get { return film.Bmp; } }
    public string Describe { get { return animName + "/" + shownFrame + " " + Mode + " " + routine; } }
}
