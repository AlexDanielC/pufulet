using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;

/// What Pufuleț wants. Every behaviour is a small script that runs a step per tick;
/// "yield return null" waits a tick, "yield return Other()" plays another script first.
partial class Cat
{
    public bool Quiet, Hidden, Asleep; public float Energy = .8f; public string routine = "";
    readonly Stack<IEnumerator> stack = new Stack<IEnumerator>(); string lastPick = "";
    float nextChase = 60, petting, petCool, clickAt = -9; bool wasAway; int clicks;

    public void Do(IEnumerator what, string name)
    {
        stack.Clear(); stack.Push(Life()); stack.Push(what); routine = name;
        Tidy(); if (Mode == Mode.Ground) VX = 0;
    }
    /// Leaves no half-finished trick behind.
    void Tidy() { sink = angle = pivot = 0; sx = sy = 1; shake = false; Asleep = false; AnimRate = 1; Ball.Hidden = false; }
    void Think()
    {
        if (stack.Count == 0) stack.Push(Life());
        for (int guard = 0; guard < 20; guard++)
        {
            var top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            var sub = top.Current as IEnumerator; if (sub == null) return;
            stack.Push(sub);
        }
    }
    void Feel(float dt)
    {
        Energy = Math.Max(0, Math.Min(1, Energy + dt * (Asleep ? 1 / 100f : -1 / 420f)));
        if (petCool > 0) petCool -= dt; petting *= (float)Math.Exp(-dt * .9);
        double idle = UserIdle();
        if (idle > 300) wasAway = true;
        else if (wasAway && idle < 5 && Mode == Mode.Ground) { wasAway = false; if (!Quiet) Do(Welcome(), "Welcome"); }
        if (Ball.Alive && Ball.Fresh && !Ball.Held && Mode == Mode.Ground && routine != "ChaseYarn" && !Asleep) Do(ChaseYarn(), "ChaseYarn");
    }

    float R(double a, double b) { return (float)(a + Rnd.NextDouble() * (b - a)); }
    bool Chance(double p) { return Rnd.NextDouble() < p; }
    string Any(params string[] s) { return s[Rnd.Next(s.Length)]; }
    static bool Night { get { int h = DateTime.Now.Hour; return h >= 23 || h < 6; } }
    float Dist(Point p) { float dx = p.X - X, dy = p.Y - (Y - 60 * S); return (float)Math.Sqrt(dx * dx + dy * dy); }

    // ---------------------------------------------------------------- hands
    public void Clicked()
    {
        if (Mode != Mode.Ground) return;
        clicks = Clock - clickAt < .9f ? clicks + 1 : 1; clickAt = Clock;
        if (clicks >= 6) { clicks = 0; Do(Dizzy(), "Dizzy"); return; }
        if (routine == "Dizzy") return;
        if (Asleep) { Do(WokenUp(), "WokenUp"); return; }
        if (sink > 0) { Do(PopOut(), "PopOut"); Say("Cucu-bau!"); return; }
        Squash(-2.4f); if (clicks > 1) { Heart(); return; }
        switch (Rnd.Next(8))
        {
            case 0: Do(Love(), "Love"); break;
            case 1: Do(Meow(), "Meow"); break;
            case 2: Do(Startled(), "Startled"); break;
            case 3: Do(Belly(), "Belly"); break;
            case 4: Do(Rolling(), "Rolling"); break;
            case 5: Do(Happy(), "Happy"); break;
            case 6: Do(Wave(), "Wave"); Say(Any("Salut!", "Bună!")); break;
            default: Do(Butt(), "Butt"); break;
        }
    }
    /// The pointer is stroking her (moving over her without a button).
    public void Stroke(float px)
    {
        if (Mode != Mode.Ground || petCool > 0 || sink > 0) return;
        petting += px / S; if (petting < 620) return;
        petting = 0; petCool = 7;
        if (Asleep) { Say("Mrrr…"); Heart(); Heart(); } else Do(Purr(), "Purr");
    }
    /// Asked for from the menu.
    public void Trick(string name)
    {
        if (Mode != Mode.Ground) return;
        if (name == "Yarn") ThrowYarn();
        if (name == "Hunt") Fly.Come();
        bool floor = name == "Eat" || name == "Drink" || name == "Hunt" || name == "Box" || name == "Peek";
        var r = Script(name); Do(floor ? Floor(r) : r, name == "Yarn" ? "ChaseYarn" : name);
    }
    void ThrowYarn() { Ball.Throw(X + Facing * 60 * S, Y - 150 * S, Facing * R(300, 650) * S, -R(250, 600) * S); }

    // ---------------------------------------------------------------- choosing
    IEnumerator Life()
    {
        while (true)
        {
            while (Mode != Mode.Ground) yield return null;
            string name = Choose(); lastPick = name; routine = name == "Yarn" ? "ChaseYarn" : name;
            if (name == "Yarn") ThrowYarn(); if (name == "Hunt") Fly.Come();
            yield return Script(name);
            Tidy(); VX = 0;
        }
    }
    string Choose()
    {
        var bag = new List<KeyValuePair<float, string>>();
        Action<float, string> add = delegate(float w, string n) { if (n == lastPick) w *= .25f; if (w > 0) bag.Add(new KeyValuePair<float, string>(w, n)); };
        bool away = UserIdle() > 300, up = On != IntPtr.Zero; float e = Energy;
        add(10, "Rest"); add(5, "Watch"); add(5, "Groom");
        add((away ? 60 : 1) + (Night ? 8 : 0) + (1 - e) * (1 - e) * 26, "Sleep");
        if (Quiet || away) add(4, "Stroll");
        else
        {
            add(14, "Stroll"); add(4, "Stretch"); add(4 * e, "Zoomies"); add(up ? 5 : 9, "ToWindow"); if (up) add(5, "HopDown");
            add(5 * e, "Play"); add(4, "Rolling"); add(3, "Meow"); add(2.5f, "Laptop"); add(2, "Belly"); add(1.5f, "Butt"); add(1.5f, "Love");
            if (!up) { add(3, "Box"); add(3, "Peek"); add(2.5f, "Eat"); add(2, "Drink"); add(3 * e, "Hunt"); add(2.5f * e, "Yarn"); }
            if (Clock > nextChase && UserIdle() < 20) add(9, "Chase");
        }
        float sum = 0; foreach (var b in bag) sum += b.Key;
        float r = R(0, sum); foreach (var b in bag) if ((r -= b.Key) <= 0) return b.Value;
        return "Rest";
    }
    IEnumerator Script(string name)
    {
        switch (name)
        {
            case "Watch": return Watch(); case "Groom": return Groom(); case "Sleep": return Sleep(); case "Stroll": return Stroll(); case "Stretch": return Stretch();
            case "Zoomies": return Zoomies(); case "ToWindow": return ToWindow(); case "HopDown": return HopDown(); case "Play": return Play(); case "Rolling": return Rolling();
            case "Meow": return Meow(); case "Laptop": return Laptop(); case "Belly": return Belly(); case "Butt": return Butt(); case "Love": return Love();
            case "Box": return Box(); case "Peek": return Peek(); case "Eat": return Eat(); case "Drink": return Drink(); case "Hunt": return Hunt();
            case "Yarn": return ChaseYarn(); case "Chase": return ChasePointer(); case "Purr": return Purr(); case "Come": return Come(); case "Dizzy": return Dizzy();
            case "Arrive": return Arrive(); case "Startled": return Startled(); case "Happy": return Happy();
        }
        return Rest();
    }

    // ---------------------------------------------------------------- building blocks
    IEnumerator Wait(float t) { float end = Clock + t; while (Clock < end) yield return null; }
    IEnumerator Once(string a) { Anim_(a, true); while (!AnimDone) yield return null; }
    IEnumerator Hold(string a, float t) { Anim_(a); yield return Wait(t); }
    IEnumerator Floor(IEnumerator then) { if (On != IntPtr.Zero) yield return HopDown(); yield return then; }

    IEnumerator Go(float tx, bool run)
    {
        float until = Clock + 14, puff = 0;
        while (Clock < until && Mode == Mode.Ground)
        {
            tx = Math.Max(Lo, Math.Min(Hi, tx)); float d = tx - X; if (Math.Abs(d) < 5 * S) break;
            float near = Math.Min((run ? 470 : 105) * S, Math.Abs(d) * (run ? 4.5f : 3.2f) + 34 * S);
            VX += (Math.Sign(d) * near - VX) * Math.Min(1, Tickdt * (run ? 5.5f : 8)); Facing = d > 0 ? 1 : -1;
            float v = Math.Abs(VX); bool fast = v > 210 * S; Anim_(fast ? "run" : "walk"); AnimRate = fast ? .55f + .45f * v / (470 * S) : Math.Max(.35f, Math.Min(1.9f, v / (105 * S)));
            if (fast && Clock > puff) { puff = Clock + .16f; Puff(-Facing * 50); }
            yield return null;
        }
        VX = 0;
    }
    IEnumerator Jump(float tx, float ty, float clear)
    {
        Face(tx); VX = 0; Anim_("crouch"); Squash(-1.6f); yield return Wait(.26f);
        Launch(tx, ty, clear); yield return Flight();
    }
    IEnumerator Flight()
    {
        while (Mode == Mode.Air) { Anim_(VY < -420 * S ? "rise" : VY < 260 * S ? "apex" : "fall"); if (Math.Abs(VX) > 60 * S) Facing = VX > 0 ? 1 : -1; yield return null; }
        yield return Once("land");
    }
    IEnumerator Landing()
    {
        float hard = thrown; thrown = 0; yield return Flight();
        if (hard > 1250) yield return Dizzy();
        else if (Chance(.4)) yield return Hold("happy", 1);
    }
    IEnumerator Slipped()
    {
        Anim_("surprised"); Emit('!', 10, -150, 0, -20, .7f, 1.2f);
        while (Mode == Mode.Air) { if (VY > 500 * S) Anim_("fall"); yield return null; }
        yield return Once("land"); yield return Hold("sit", .8f); if (Chance(.5)) { Say("Hei!"); yield return Once("meow"); }
    }

    // ---------------------------------------------------------------- calm things
    IEnumerator Rest()
    {
        string calm = Chance(.6) ? "idle" : "sit"; float end = Clock + R(4, 10); Anim_(calm);
        while (Clock < end)
        {
            var p = Pointer(); float d = Dist(p);
            if (d < 420 * S && d > 60 * S && pointerSpeed > 60)        // her eyes follow the pointer
            {
                Face(p.X); Anim_(p.Y < Y - 260 * S ? "lookup" : "curious"); end = Math.Max(end, Clock + .8f);
            }
            else if (pointerSpeed < 8) Anim_(calm);
            yield return null;
        }
        if (Chance(.3)) yield return Once("blink");
    }
    IEnumerator Watch()     // sits with her back to you and stares at your screen
    {
        Anim_("back"); float end = Clock + R(5, 12);
        while (Clock < end) { if (Chance(Tickdt * .25)) Facing = -Facing; yield return null; }
        yield return Hold("content", R(1, 3));
    }
    IEnumerator Groom() { Anim_("groom"); yield return Wait(R(4, 8)); yield return Hold("content", 1.5f); }
    IEnumerator Stretch() { yield return Once("stretch"); yield return Hold("idle", 1); }
    IEnumerator Yawn() { yield return Once("yawn"); }
    IEnumerator Stroll()
    {
        for (int i = Rnd.Next(1, 4); i > 0; i--)
        {
            float span = R(160, 800) * S * (Chance(.5) ? 1 : -1); if (X + span < Lo || X + span > Hi) span = -span;
            yield return Go(X + span, false); yield return Hold(Any("idle", "curious"), R(.6, 2));
        }
    }
    IEnumerator Sleep()
    {
        if (On != IntPtr.Zero && Chance(.6)) yield return HopDown();
        yield return Go(X + R(-260, 260) * S, false);
        yield return Hold("sit", .5f); yield return Yawn(); Facing = -Facing; yield return Hold("content", .35f); Facing = -Facing;
        bool funky = Chance(.3); yield return Once(funky ? "funkyin" : "settle"); Asleep = true; Anim_(funky ? "sleep3" : "sleep1");
        float end = Clock + R(40, 100) + (Night ? 120 : 0) + (Quiet ? 90 : 0), z = 0, turn = Clock + R(15, 30);
        while (Clock < end || UserIdle() > 300)
        {
            if (Clock > z) { z = Clock + R(1.5, 2.4); Emit('z', Facing * 34, -62, Facing * 9, -26, 2.2f, R(.7, 1.2)); }
            if (Clock > turn) { turn = Clock + R(15, 35); if (funky) { yield return Once("funkyout"); funky = false; Anim_("sleep1"); } else if (Chance(.35)) { yield return Once("funkyin"); funky = true; Anim_("sleep3"); } else Anim_(Any("sleep1", "sleep2")); }
            yield return null;
        }
        Asleep = false; if (funky) yield return Once("funkyout"); yield return Once("wake"); yield return Stretch();
    }
    IEnumerator WokenUp()
    {
        yield return Hold("doze", .7f); Say(Any("Mmm… ce-i?", "Încă cinci minute…")); yield return Once("wake");
        if (Energy < .35f) yield return Sleep(); else yield return Stretch();
    }
    IEnumerator Laptop()    // the cat found your keyboard
    {
        Squash(2); Anim_("laptop"); yield return Wait(.8f); Say(Any("asdfghjkl;;;;", "Lucrez și eu!")); float end = Clock + R(10, 20), z = Clock + 2;
        while (Clock < end) { if (Clock > z) { z = Clock + 2; Emit('z', -Facing * 40, -90, 0, -26, 2, .9f); } yield return null; }
        yield return Stretch();
    }

    // ---------------------------------------------------------------- affection
    IEnumerator Love() { Anim_("love"); for (int i = 0; i < 9; i++) { Heart(); yield return Wait(.25f); } }
    IEnumerator Happy() { Anim_("happy"); for (int i = 0; i < 6; i++) { Star(); if (i % 3 == 0) Heart(); yield return Wait(.25f); } }
    IEnumerator Purr()
    {
        Say("Mrrrr…", 2.4f); Anim_("content");
        for (int i = 0; i < 12; i++) { angle = (i % 2 * 2 - 1) * 1.3f; if (i % 2 == 0) Heart(); if (i == 5) Anim_(Any("happy", "belly")); yield return Wait(.2f); }
        angle = 0;
    }
    IEnumerator Belly() { yield return Once("roll"); Anim_("belly"); for (int i = 0; i < 4; i++) { Heart(); yield return Wait(.7f); } yield return Hold("wiggle", 1.5f); yield return Hold("doze", .4f); }
    IEnumerator Meow() { Say(Any("Miau!", "Miau?", "Mrau!", "Miaaau…")); yield return Once("meow"); if (Chance(.4)) yield return Once("meow"); yield return Hold("idle", 1); }
    IEnumerator Startled() { Anim_("surprised"); Emit('!', 4, -155, 0, -16, .8f, 1.3f); Launch(X, Y, 70); while (Mode == Mode.Air) yield return null; yield return Wait(.9f); yield return Hold("curious", 1.4f); }
    IEnumerator Wave() { yield return Once("wave"); }
    /// Hello! She peeks out from behind the taskbar, climbs up, meows and waves.
    IEnumerator Arrive()
    {
        sink = 175 * S; Anim_("peekblink"); while (Tucked) yield return null;      // not over a film or a game
        yield return Wait(.6f); Face(Pointer().X); yield return Sink(175, 62); yield return Wait(1.8f); yield return Sink(62, 0); Squash(2.4f); yield return Hold("idle", .4f);
        Anim_("hello", true); Say("Miau!", 1.4f); bool said = false;
        while (!AnimDone) { if (!said && animT > 1.5f) { said = true; Say(Hello, 2.6f); } yield return null; }
        for (int i = 0; i < 3; i++) { Heart(); yield return Wait(.2f); }
        yield return Hold("content", 1.5f);
    }
    static string Hello { get { int h = DateTime.Now.Hour; return h < 5 || h >= 23 ? "Nu dormi încă?" : h < 11 ? "Bună dimineața!" : h < 18 ? "Bună ziua!" : "Bună seara!"; } }
    IEnumerator Butt() { Anim_("back"); for (float t = 0; t < 2.4f; t += Tickdt) { angle = (float)Math.Sin(t * 7) * 2; yield return null; } angle = 0; yield return Hold("back", 2); }
    IEnumerator Dizzy()
    {
        Anim_("dizzy"); Say("@_@"); float s = 0;
        for (float t = 0; t < 3; t += Tickdt) { angle = (float)Math.Sin(t * 5) * 7; if (t > s) { s += .22f; Star(); } yield return null; }
        angle = 0; yield return Hold("content", .7f); if (Chance(.5)) yield return Zoomies();
    }
    IEnumerator Dangle()
    {
        Anim_("hang"); if (Chance(.6)) Say(Any("Miau!", "Pune-mă jos!", "Uiii!"), 1.2f);
        while (Mode == Mode.Held) { pivot = -95; angle = -18 * Facing; yield return null; }
    }
    IEnumerator Welcome() { yield return Once("stretch"); yield return Come(); Say("Ai venit!", 2.4f); yield return Wave(); yield return Love(); }
    IEnumerator Come()
    {
        if (On != IntPtr.Zero) yield return HopDown();
        var p = Pointer(); yield return Go(p.X, Math.Abs(p.X - X) > 400 * S); Face(Pointer().X); Say("Salut!"); yield return Wave(); yield return Hold("idle", 1);
    }

    // ---------------------------------------------------------------- mischief
    IEnumerator Zoomies()
    {
        yield return Hold("crouch", .4f);
        for (int i = Rnd.Next(2, 5); i > 0; i--)
        {
            yield return Go(X + R(350, 1100) * S * (X < (Lo + Hi) / 2 ? 1 : -1), true);
            if (Chance(.35)) yield return Jump(InX(X + Facing * 170 * S), Y, 60);
        }
        Energy -= .1f; yield return Hold("sit", 1.2f);
    }
    IEnumerator ToWindow()  // hop onto the top edge of an open window
    {
        var ok = new List<Ledge>(); foreach (var l in Map) if (l.Hwnd != On && Y - l.Y < 850 * S && Math.Abs(l.Y - Y) > 40 * S) ok.Add(l);
        if (ok.Count == 0) { yield return Hold("lookup", 2); yield return Stroll(); yield break; }
        var w = ok[Rnd.Next(ok.Count)]; float tx = R(w.L + 45 * S, w.R - 45 * S), start = tx + (tx > X ? -1 : 1) * R(120, 300) * S;
        yield return Go(start, Math.Abs(start - X) > 700 * S);
        Face(tx); yield return Hold("lookup", R(.6, 1.2));
        bool still = false; foreach (var l in Map) if (l.Hwnd == w.Hwnd && tx > l.L && tx < l.R) { w = l; still = true; break; }
        if (!still || Math.Abs(tx - X) > 1000 * S) yield break;
        yield return Jump(tx, w.Y, 70); yield return Hold(Any("idle", "back"), R(2, 5));
    }
    IEnumerator HopDown()
    {
        if (On == IntPtr.Zero) yield break;
        var h = Here(); int d = Chance(.5) ? 1 : -1;
        if (h.HasValue)
        {
            if (d > 0 && h.Value.R + 220 * S > MaxX) d = -1; else if (d < 0 && h.Value.L - 220 * S < MinX) d = 1;
            float edge = d > 0 ? h.Value.R : h.Value.L; if (Math.Abs(edge - X) < 900 * S) yield return Go(edge, false);
        }
        for (int i = 0; i < 6 && On != IntPtr.Zero && Mode == Mode.Ground; i++) yield return Jump(InX(X + d * 190 * S), Area.Bottom, 40);
    }
    IEnumerator Play() { Anim_("play"); yield return Wait(R(4, 8)); Energy -= .04f; yield return Hold("content", 1); }
    IEnumerator Rolling() { yield return Once("roll"); if (Chance(.5)) yield return Hold("wiggle", 2); yield return Hold("doze", .5f); }
    IEnumerator Eat() { yield return Once("eatstart"); float end = Clock + R(5, 8); Anim_("eat"); while (Clock < end) { Squash(-.7f); yield return Wait(.36f); } Energy += .15f; yield return Hold("eatend", 1.2f); yield return Happy(); yield return Groom(); }
    IEnumerator Drink() { yield return Once("drinkstart"); yield return Hold("drink", R(4, 7)); yield return Hold("drinkend", 1.5f); }
    IEnumerator Box()       // if it fits, I sits
    {
        Anim_("crouch"); yield return Wait(.3f); Launch(X, Y, 80); while (Mode == Mode.Air) { Anim_("apex"); yield return null; }
        Anim_("box"); Squash(-3); float end = Clock + R(9, 16); if (Chance(.6)) Say("E cutia mea.");
        while (Clock < end)
        {
            yield return Wait(R(1.5, 3)); Anim_("boxhide"); Squash(-1.2f); yield return Wait(R(.8, 2)); shake = Chance(.6); yield return Wait(.6f); shake = false;
            var p = Pointer(); Face(p.X); Anim_("box"); Squash(1.6f); if (Dist(p) < 260 * S) Emit('!', 0, -150, 0, -16, .7f, 1.1f);
        }
        yield return Jump(InX(X + Facing * 110 * S), Y, 90); yield return Hold("idle", 1);
    }
    IEnumerator Peek()      // dives behind the taskbar and pops up somewhere else
    {
        if (On != IntPtr.Zero || Area.Bottom >= Screen_.Bottom) yield break;
        Anim_("crouch"); Squash(-2); yield return Wait(.25f); yield return Sink(0, 175);
        for (int i = Rnd.Next(2, 4); i > 0; i--)
        {
            float span = R(250, 900) * S * (Chance(.5) ? 1 : -1); if (X + span < MinX || X + span > MaxX) span = -span; X = InX(X + span);
            Face(Pointer().X); Anim_(Chance(.6) ? "peek" : "peekblink", true); yield return Wait(R(.4, 1));
            yield return Sink(175, 62); yield return Wait(R(2.2, 4)); yield return Sink(62, 175);
        }
        yield return PopOut();
    }
    IEnumerator PopOut() { Anim_("sit"); yield return Sink(sink > 0 ? sink / S : 175, 0); Squash(2); yield return Once("blink"); yield return Happy(); }
    IEnumerator Sink(float a, float b) { for (float t = 0; t < 1; t += Tickdt / .38f) { sink = (a + (b - a) * Ease(t)) * S; yield return null; } sink = b * S; }

    /// One stretch of running, short enough that she can change her mind.
    IEnumerator Dash(float tx, bool run, float t) { float until = Clock + t; var go = Go(tx, run); while (Clock < until && go.MoveNext()) yield return null; }

    IEnumerator ChasePointer()
    {
        nextChase = Clock + R(90, 240); Anim_("crouch"); Face(Pointer().X); Emit('!', 0, -140, 0, -16, .8f, 1.2f); shake = true; yield return Wait(.9f); shake = false;
        float end = Clock + 8; bool got = false;
        while (Clock < end && !got)
        {
            var p = Pointer(); if (!Screen_.Contains(p)) break;
            float off = p.X - X, aim = Math.Max(Lo, Math.Min(Hi, p.X - Math.Sign(off) * 120 * S));
            if (Math.Abs(off) > 190 * S && Math.Abs(aim - X) > 20 * S) { yield return Dash(aim, true, .5f); continue; }
            VX = 0; float up = Y - p.Y; Face(p.X);
            if (up > 150 * S)
            {   // pounce
                Anim_("crouch"); shake = true; yield return Wait(.45f); shake = false;
                Launch(InX(X + Math.Max(-480 * S, Math.Min(480 * S, off * 1.6f))), Y, Math.Min(up / S - 60, 520));
                while (Mode == Mode.Air) { Anim_(VY < 200 * S ? "leap" : "fall"); if (Dist(Pointer()) < 90 * S) got = true; yield return null; }
                yield return Once("land");
            }
            else { Anim_("reach"); Squash(1.6f); yield return Wait(.35f); if (Dist(Pointer()) < 200 * S) got = true; else yield return Hold("crouch", .3f); }
        }
        Energy -= .06f;
        if (got) { Say("Te-am prins!"); yield return Happy(); } else { yield return Hold("sit", 1); yield return Groom(); }
    }
    IEnumerator ChaseYarn()
    {
        Ball.Fresh = false; if (On != IntPtr.Zero) yield return HopDown();
        int bats = Rnd.Next(3, 7); float give = Clock + 45;
        while (Ball.Alive && bats > 0 && Clock < give)
        {
            float d = Ball.X - X;
            if (Ball.Held) { give = Clock + 45; VX = 0; Face(Ball.X); Anim_("lookup"); yield return null; continue; }
            if (Math.Abs(d) > 110 * S)
            {
                float was = X; yield return Dash(Ball.X - Math.Sign(d) * 72 * S, true, .3f);
                if (Math.Abs(X - was) > 1) continue;                // stuck by a wall: fall through and bat it from here
            }
            VX = 0; Face(Ball.X);
            if (Ball.Y < Y - 110 * S) { Anim_("lookup"); yield return null; continue; }
            Anim_("crouch"); shake = true; yield return Wait(R(.3, .7)); shake = false;
            if (!Ball.Alive) break; if (Ball.Held || Math.Abs(Ball.X - X) > 170 * S) continue;
            Ball.Hidden = true; Anim_("bat"); yield return Wait(R(1.2, 2.6)); Ball.Hidden = false; bats--;
            Ball.X = X + Facing * 84 * S; Ball.Y = Y - Ball.Rad; Ball.VX = (Chance(.75) ? Facing : -Facing) * R(260, 900) * S; Ball.VY = -R(80, 620) * S; Ball.Life = Math.Max(Ball.Life, 25);
            yield return Hold("surprised", .3f);
        }
        Ball.Fresh = false; Energy -= .1f; if (Ball.Alive) Ball.Life = Math.Min(Ball.Life, 12);
        yield return Hold("sit", 1); yield return Yawn();
    }
    IEnumerator Hunt()      // the butterfly
    {
        float end = Clock + 20; yield return Hold("lookup", 1.2f);
        while (Fly.Alive && Clock < end)
        {
            float d = Fly.X - X; Face(Fly.X);
            if (Fly.X < MinX - 60 * S || Fly.X > MaxX + 60 * S) { Anim_("lookup"); yield return null; continue; }
            if (Math.Abs(d) > 130 * S) { yield return Dash(Fly.X, Math.Abs(d) > 380 * S, .35f); yield return null; continue; }
            VX = 0; Anim_("reach"); Squash(1); yield return Wait(R(.3, .8));
            if (Y - Fly.Y < 420 * S && Chance(.7))
            {
                Launch(InX(X + Math.Max(-160 * S, Math.Min(160 * S, d * 2))), Y, 120); while (Mode == Mode.Air) { Anim_(VY < 250 * S ? "leap" : "fall"); yield return null; }
                Fly.Startle(); yield return Once("land");
            }
            else yield return Hold("lookup", .7f);
        }
        Fly.Leave(); yield return Hold("lookup", 1.5f); yield return Hold("back", 3);
    }
    public IEnumerator Nothing() { yield return Hold("idle", .5f); }
}
