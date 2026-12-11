using System;
using System.Drawing;
using System.Windows.Forms;

/// A small see-through window for one prop.
class Prop
{
    PetWindow win; int size; readonly bool clickThrough; public Action<PetWindow> Setup;
    public Prop(bool clickThrough) { this.clickThrough = clickThrough; }
    public void Show(Frame f, int need, float x, float y, float ang, float kx, float ky)
    {
        if (win == null) { win = new PetWindow(need, need, clickThrough); size = need; if (Setup != null) Setup(win); }
        else if (size != need) { size = need; win.Size = new Size(need, need); win.Alloc(need, need); }
        win.ClearCanvas(); var g = win.G; g.ResetTransform();
        g.TranslateTransform(need / 2f, need / 2f); g.RotateTransform(ang); g.ScaleTransform(kx, ky);
        g.DrawImage(f.Right, -f.W / 2, -f.H / 2, f.W, f.H);
        win.Present((int)x - need / 2, (int)y - need / 2);
    }
    public void Hide() { if (win != null) win.HideNow(); }
    public void OnTop() { if (win != null) win.OnTop(); }
}

/// A ball of yarn you can grab and throw (right-click puts it away).
class Yarn
{
    public bool Alive, Hidden, Held, Fresh; public float X, Y, VX, VY, Life;
    float ang; readonly Cat cat; Point last; public readonly Prop View = new Prop(false);
    public Yarn(Cat c)
    {
        cat = c;
        View.Setup = delegate(PetWindow w)
        {
            w.Cursor = Cursors.Hand;
            w.MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { Held = true; last = Cursor.Position; VX = VY = 0; }
                else if (e.Button == MouseButtons.Right) Gone();
            };
        };
    }
    public float Rad { get { return 23 * cat.S; } }
    public void Throw(float x, float y, float vx, float vy) { Alive = true; Hidden = false; Fresh = true; X = x; Y = y; VX = vx; VY = vy; Life = 60; }
    public void Gone() { Alive = false; Held = false; View.Hide(); }
    public void Tick(float dt)
    {
        if (!Alive) return;
        float S = cat.S; var wa = cat.Area;
        Life -= dt; if (Life <= 0) { Gone(); return; }
        if (Held)
        {
            var c = Cursor.Position; float k = Math.Min(1, dt * 14);
            VX += ((c.X - last.X) / dt - VX) * k; VY += ((c.Y - last.Y) / dt - VY) * k; last = c; X = c.X; Y = c.Y; Life = 60;
            if ((Control.MouseButtons & MouseButtons.Left) == 0) { Held = false; Fresh = true; VX = Clamp(VX, 2600 * S); VY = Clamp(VY, 2600 * S); }
        }
        else if (!Hidden)
        {
            VY += 2400 * S * dt; X += VX * dt; Y += VY * dt; ang += VX * dt / Rad * 57.3f;
            if (Y > wa.Bottom - Rad) { Y = wa.Bottom - Rad; VY = VY > 160 * S ? -VY * .58f : 0; VX *= (float)Math.Exp(-dt * .9); if (Math.Abs(VX) < 14 * S) VX = 0; }
            if (X < wa.Left + Rad) { X = wa.Left + Rad; VX = Math.Abs(VX) * .7f; }
            if (X > wa.Right - Rad) { X = wa.Right - Rad; VX = -Math.Abs(VX) * .7f; }
        }
        if (cat.Headless) return;
        if (Hidden || cat.Tucked) View.Hide();
        else { float z = Math.Min(1, Life); View.Show(cat.Spr.Clips["ball"][0], (int)(Rad * 2 + 10), X, Y, ang, z, z); }
    }
    static float Clamp(float v, float m) { return Math.Max(-m, Math.Min(m, v)); }
}

/// A butterfly that flutters by. Clicks go right through it.
class Butterfly
{
    public bool Alive; public float X, Y; float t, life, hx, hy, side; readonly Cat cat; public readonly Prop View = new Prop(true);
    public Butterfly(Cat c) { cat = c; }
    public void Come()
    {
        Alive = true; life = 24; t = (float)cat.Rnd.NextDouble() * 10; side = cat.Rnd.Next(2) == 0 ? -1 : 1;
        X = side < 0 ? cat.Area.Left - 40 : cat.Area.Right + 40; Y = cat.Area.Bottom - 420 * cat.S; hx = cat.X; hy = cat.Area.Bottom - 190 * cat.S;
    }
    public void Startle() { hx = cat.X + cat.Rnd.Next(-500, 500) * cat.S; hy = cat.Area.Bottom - cat.Rnd.Next(170, 330) * cat.S; }
    public void Leave() { if (life > 3.5f) life = 3.5f; }
    public void Tick(float dt)
    {
        if (!Alive) return;
        float S = cat.S; var wa = cat.Area; t += dt; life -= dt; bool leaving = life < 3.5f;
        if (leaving) { hx = wa.Left + wa.Width / 2f + side * wa.Width; hy = wa.Top - 300 * S; }
        else { if (cat.Rnd.NextDouble() < dt * .35) Startle(); hx = Math.Max(wa.Left + 120 * S, Math.Min(wa.Right - 120 * S, hx)); }
        float dx = hx - X, dy = hy - Y, d = (float)Math.Sqrt(dx * dx + dy * dy) + 1, v = Math.Min((leaving ? 620 : 300) * S, d * 1.6f);
        X += (dx / d * v + (float)Math.Sin(t * 2.3) * 70 * S) * dt; Y += (dy / d * v + (float)Math.Cos(t * 5.1) * 95 * S) * dt;
        if (life <= 0) { Alive = false; View.Hide(); return; }
        if (cat.Headless) return;
        if (cat.Tucked) View.Hide();
        else View.Show(cat.Spr.Clips["butterfly"][0], (int)(84 * S), X, Y, (float)Math.Sin(t * 2) * 12, Math.Min(1, life) * (.35f + .65f * (float)Math.Abs(Math.Sin(t * 9))), Math.Min(1, life));
    }
}
