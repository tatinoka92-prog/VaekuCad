namespace Vk.Core.Analysis;

/// <summary>
/// Rrjeta e një pllake në plan: katërkëndësha sa hapi i dhënë brenda fushave dhe trekëndësha vetëm ku forma e do. Vijat e dhëna (akset e
/// trarëve e të mureve, skajet) mbeten brinjë të rrjetës dhe pikat e tyre nyje: kështu pllaka, trau dhe muri kanë të njëjtat nyje.
/// Trekëndëzimi është Delaunay me brinjë të detyruara; pastaj trekëndëshat bashkohen dy nga dy në katërkëndësha.
/// </summary>
public sealed class MeshPlan
{
    /// <summary>Nyjet (mm): të parat janë pikat e dhëna, me të njëjtën radhë; pastaj ato brenda fushave.</summary>
    public List<P2> Pts { get; } = new();
    /// <summary>Fytyrat me 3 ose 4 nyje, kundër akrepave të orës.</summary>
    public List<int[]> Faces { get; } = new();
    /// <summary>Zona e secilës fytyrë: pjesa e planit mes vijave të dhëna.</summary>
    public List<int> Zone { get; } = new();
    public double Area => Faces.Sum(f => Math.Abs(Geo.Area(f.Select(i => Pts[i]).ToList())));

    /// <param name="pts">Pikat e detyruara (mm); ato që nuk janë te asnjë brinjë mbeten nyje më vete (kolona në mes të soletës).</param>
    /// <param name="edges">Brinjët e detyruara, tashmë të ndara sipas hapit; nuk priten mes tyre veç se te pikat e dhëna.</param>
    /// <param name="at">Çfarë ka te pika: 1 soletë, 0 boshllëk, −1 trupi i një trau, muri ose kolone (nuk vendos). Fusha merret kur ka më shumë soletë se boshllëk.</param>
    public static MeshPlan Of(IReadOnlyList<P2> pts, IReadOnlyList<(int A, int B)> edges, double h, Func<P2, int> at)
    {
        var m = new MeshPlan(); m.Pts.AddRange(pts); if (pts.Count < 3) return m; new Work(m, edges, h, at).Run(); return m;
    }

    sealed class Work
    {
        readonly MeshPlan _m; readonly IReadOnlyList<(int A, int B)> _edges; readonly double _h; readonly Func<P2, int> _in;
        // trekëndëshi t: kulmet _v[t] kundër akrepave, fqinji _n[t][i] përballë kulmit i (−1 = asnjë), zona _z[t] (−1 = jashtë), _dead[t]
        readonly List<int[]> _v = new(), _n = new(); readonly List<int> _z = new(); readonly List<bool> _dead = new();
        readonly List<P2> _q = new();   // pikat në metra nga qendra; tre të fundit janë trekëndëshi i madh
        readonly List<int> _at = new(); // një trekëndësh i secilës pikë
        readonly HashSet<long> _fixed = new(); readonly P2 _o; readonly int _n0; int _last;

        public Work(MeshPlan m, IReadOnlyList<(int A, int B)> edges, double h, Func<P2, int> at)
        {
            _m = m; _edges = edges; _h = h; _in = at; var b = Geo.BoundsOf(m.Pts); _o = b.Center; _n0 = m.Pts.Count;
            foreach (var p in m.Pts) { _q.Add((p - _o) / 1000); _at.Add(-1); }
        }

        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        double Orient(int a, int b, int c) => (_q[b] - _q[a]).Cross(_q[c] - _q[a]);
        bool InCircle(int t, int p)
        {
            P2 a = _q[_v[t][0]] - _q[p], b = _q[_v[t][1]] - _q[p], c = _q[_v[t][2]] - _q[p]; double la = a.Dot(a), lb = b.Dot(b), lc = c.Dot(c);
            double det = la * b.Cross(c) - lb * a.Cross(c) + lc * a.Cross(b), m = Math.Sqrt(la * lb * lc) * (Math.Sqrt(la) + Math.Sqrt(lb) + Math.Sqrt(lc)); return det > 1e-10 * m;
        }

        public void Run()
        {
            // trekëndëshi i madh rreth gjithë pikave
            double r = Math.Max(10, _q.Max(q => q.Len)) * 40; int s = _q.Count; foreach (var q in new[] { new P2(-r * 1.8, -r), new P2(r * 1.8, -r * 1.02), new P2(r * 0.01, r * 2.1) }) { _q.Add(q); _at.Add(0); }
            Add(s, s + 1, s + 2, -1, -1, -1, -1);
            // pikat me radhë sipas brezave: secila gjendet afër asaj të mëparshmes
            double band = Math.Max(1, _q.Take(_n0).Max(q => q.Len) / 12); var order = Enumerable.Range(0, _n0).OrderBy(i => Math.Floor(_q[i].Y / band)).ThenBy(i => ((int)Math.Floor(_q[i].Y / band) & 1) == 0 ? _q[i].X : -_q[i].X).ToList();
            foreach (int i in order) Insert(i);
            foreach (var (a, b) in _edges) if (a != b) Force(a, b, 0);
            Lawson(); Zones(s); Fill(); Quads();
        }

        int Add(int a, int b, int c, int na, int nb, int nc, int zone)
        {
            int t = _v.Count; _v.Add(new[] { a, b, c }); _n.Add(new[] { na, nb, nc }); _z.Add(zone); _dead.Add(false); _at[a] = _at[b] = _at[c] = t; _last = t; return t;
        }

        /// <summary>Trekëndëshi ku bie pika, duke ecur nga i fundit.</summary>
        int Locate(P2 q)
        {
            int t = _last; while (_dead[t]) t--; int from = -1;
            for (int step = 0; step < _v.Count + 50; step++)
            {
                int next = -1; double worst = -1e-13;
                for (int i = 0; i < 3; i++)
                {
                    P2 a = _q[_v[t][(i + 1) % 3]], b = _q[_v[t][(i + 2) % 3]]; double o = (b - a).Cross(q - a) / Math.Max(1e-9, (b - a).Len);
                    if (o < worst && _n[t][i] >= 0 && _n[t][i] != from) { worst = o; next = _n[t][i]; }
                }
                if (next < 0) return t; from = t; t = next;
            }
            for (t = 0; t < _v.Count; t++) if (!_dead[t] && Enumerable.Range(0, 3).All(i => (_q[_v[t][(i + 2) % 3]] - _q[_v[t][(i + 1) % 3]]).Cross(q - _q[_v[t][(i + 1) % 3]]) >= -1e-12)) return t; return _last;
        }

        /// <summary>Fut një pikë: trekëndëshat që e kanë brenda rrethit hiqen dhe boshllëku mbushet prej saj; brinjët e detyruara nuk kalohen.</summary>
        bool Insert(int p)
        {
            int t0 = Locate(_q[p]); if (_v[t0].Any(i => i != p && (_q[i] - _q[p]).Len < 1e-6)) return false;
            var hole = new HashSet<int> { t0 }; var stack = new Stack<int>(); stack.Push(t0);
            while (stack.Count > 0) { int t = stack.Pop(); for (int i = 0; i < 3; i++) { int u = _n[t][i]; if (u >= 0 && !hole.Contains(u) && !_fixed.Contains(Key(_v[t][(i + 1) % 3], _v[t][(i + 2) % 3])) && InCircle(u, p)) { hole.Add(u); stack.Push(u); } } }
            var rim = new List<(int A, int B, int Out)>();
            for (int guard = 0; ; guard++)
            {
                // çdo brinjë e boshllëkut duhet parë nga pika: përndryshe hyn edhe fqinji (pika mbi brinjë), ose del trekëndëshi
                rim.Clear(); int grow = -1, drop = -1;
                foreach (int t in hole) for (int i = 0; i < 3; i++)
                    {
                        int u = _n[t][i]; if (u >= 0 && hole.Contains(u)) continue; int a = _v[t][(i + 1) % 3], b = _v[t][(i + 2) % 3]; rim.Add((a, b, u));
                        if (Orient(a, b, p) > 1e-11 * (_q[b] - _q[a]).Len) continue; if (u >= 0 && !_fixed.Contains(Key(a, b))) grow = u; else if (t != t0) drop = t;
                    }
                if (grow < 0 && drop < 0 || guard > 60) break; if (grow >= 0) hole.Add(grow); else hole.Remove(drop);
            }
            int zone = _z[t0]; foreach (int t in hole) _dead[t] = true;
            var by = new Dictionary<int, int>(); var made = new List<int>();
            foreach (var (a, b, u) in rim) { int t = Add(a, b, p, -1, -1, u, zone); made.Add(t); by[a] = t; if (u >= 0) for (int i = 0; i < 3; i++) if (_v[u][(i + 1) % 3] == b && _v[u][(i + 2) % 3] == a) _n[u][i] = t; }
            foreach (int t in made) { int b = _v[t][1]; if (by.TryGetValue(b, out int nx)) { _n[t][0] = nx; _n[nx][1] = t; } }
            return true;
        }

        IEnumerable<int> Around(int p)
        {
            int t0 = _at[p]; if (t0 < 0 || _dead[t0] || !_v[t0].Contains(p)) { t0 = Enumerable.Range(0, _v.Count).FirstOrDefault(t => !_dead[t] && _v[t].Contains(p), -1); if (t0 < 0) yield break; _at[p] = t0; }
            int t1 = t0; do { yield return t1; int i = Array.IndexOf(_v[t1], p); t1 = _n[t1][(i + 1) % 3]; } while (t1 >= 0 && t1 != t0);
            if (t1 == t0) yield break; t1 = t0; while (true) { int i = Array.IndexOf(_v[t1], p); t1 = _n[t1][(i + 2) % 3]; if (t1 < 0 || t1 == t0) yield break; yield return t1; }
        }

        /// <summary>Brinja a–b bëhet pjesë e rrjetës: brinjët që e presin kthehen (Sloan). Pika që bie mbi të e ndan në dysh.</summary>
        void Force(int a, int b, int depth)
        {
            if (a == b || depth > 40) return; var cross = new Queue<(int U, int V)>(); var d = (_q[b] - _q[a]).Unit; double len = (_q[b] - _q[a]).Len; int t = -1, u = -1, v = -1;
            foreach (int x in Around(a).ToList())
            {
                int i = Array.IndexOf(_v[x], a), p = _v[x][(i + 1) % 3], q = _v[x][(i + 2) % 3]; if (p == b || q == b) { _fixed.Add(Key(a, b)); return; }
                double op = d.Cross(_q[p] - _q[a]), oq = d.Cross(_q[q] - _q[a]);
                foreach (var (w, o) in new[] { (p, op), (q, oq) }) if (Math.Abs(o) < 1e-7 && d.Dot(_q[w] - _q[a]) is var s && s > 1e-7 && s < len) { Force(a, w, depth + 1); Force(w, b, depth + 1); return; }
                if (op < 0 && oq > 0) { t = x; u = p; v = q; break; }
            }
            if (t < 0) return;
            // ecja nga a te b: brinjët e prera me radhë
            while (true)
            {
                cross.Enqueue((u, v)); int i = Enumerable.Range(0, 3).First(k => _v[t][k] != u && _v[t][k] != v), nx = _n[t][i]; if (nx < 0) return; int w = _v[nx].First(k => k != u && k != v); if (w == b) break;
                double o = d.Cross(_q[w] - _q[a]); if (Math.Abs(o) < 1e-7) { Force(a, w, depth + 1); Force(w, b, depth + 1); return; }
                if (o < 0) u = w; else v = w; t = nx;
            }
            for (int guard = 0; cross.Count > 0 && guard < 20000; guard++)
            {
                (u, v) = cross.Dequeue(); if (!Edge(u, v, out int t1, out int i1)) continue; int t2 = _n[t1][i1]; if (t2 < 0) continue; int w1 = _v[t1][i1], w2 = _v[t2].First(k => k != u && k != v);
                // katërkëndësh i mysët: brinja kthehet; përndryshe pret radhën
                if (!Convex(w1, _v[t1][(i1 + 1) % 3], w2, _v[t1][(i1 + 2) % 3])) { cross.Enqueue((u, v)); continue; }
                Flip(t1, i1); if (w1 == a || w1 == b || w2 == a || w2 == b) continue; double o1 = d.Cross(_q[w1] - _q[a]), o2 = d.Cross(_q[w2] - _q[a]); if (o1 * o2 < 0) cross.Enqueue((w1, w2));
            }
            _fixed.Add(Key(a, b));
        }

        bool Convex(int a, int b, int c, int d) => Orient(a, b, c) > 1e-12 && Orient(b, c, d) > 1e-12 && Orient(c, d, a) > 1e-12 && Orient(d, a, b) > 1e-12;

        bool Edge(int u, int v, out int t, out int i)
        {
            foreach (int x in Around(u)) for (int k = 0; k < 3; k++) { int a = _v[x][(k + 1) % 3], b = _v[x][(k + 2) % 3]; if (a == u && b == v || a == v && b == u) { t = x; i = k; return true; } }
            t = i = -1; return false;
        }

        /// <summary>Kthen brinjën përballë kulmit i të trekëndëshit t: diagonalja tjetër e katërkëndëshit.</summary>
        void Flip(int t, int i)
        {
            int u = _n[t][i], a = _v[t][i], b = _v[t][(i + 1) % 3], c = _v[t][(i + 2) % 3], j = Enumerable.Range(0, 3).First(k => _v[u][k] != b && _v[u][k] != c), d = _v[u][j];
            int nab = _n[t][(i + 2) % 3], nca = _n[t][(i + 1) % 3], nbd = _n[u][Array.IndexOf(_v[u], c)], ndc = _n[u][Array.IndexOf(_v[u], b)];
            _v[t] = new[] { a, b, d }; _n[t] = new[] { nbd, u, nab }; _v[u] = new[] { a, d, c }; _n[u] = new[] { ndc, nca, t };
            void Re(int x, int from, int to) { if (x >= 0) for (int k = 0; k < 3; k++) if (_n[x][k] == from) { _n[x][k] = to; break; } }
            Re(nbd, u, t); Re(nca, t, u); _at[a] = t; _at[b] = t; _at[d] = t; _at[c] = u;
        }

        /// <summary>Kthen brinjët e lira derisa asnjë rreth të mos ketë pikë brenda.</summary>
        void Lawson()
        {
            var q = new Queue<int>(Enumerable.Range(0, _v.Count).Where(t => !_dead[t])); int guard = _v.Count * 60;
            while (q.Count > 0 && guard-- > 0)
            {
                int t = q.Dequeue(); if (_dead[t]) continue;
                for (int i = 0; i < 3; i++)
                {
                    int u = _n[t][i], b = _v[t][(i + 1) % 3], c = _v[t][(i + 2) % 3]; if (u < 0 || _fixed.Contains(Key(b, c))) continue; int d = _v[u].First(k => k != b && k != c);
                    if (!InCircle(t, d) || !Convex(_v[t][i], b, d, c)) continue; Flip(t, i); q.Enqueue(t); q.Enqueue(u); foreach (int x in _n[t].Concat(_n[u])) if (x >= 0) q.Enqueue(x); break;
                }
            }
        }

        /// <summary>Fushat mes brinjëve të detyruara; merren ato me më shumë soletë se boshllëk, dhe brezat e ngushtë mes dy akseve që i kanë dy anët në soletë.</summary>
        void Zones(int big)
        {
            for (int t = 0; t < _v.Count; t++) _z[t] = -2; int zone = 0; var thin = new List<List<int>>(); var leak = new List<List<int>>();
            for (int t = 0; t < _v.Count; t++)
            {
                if (_dead[t] || _z[t] != -2) continue; var l = new List<int> { t }; _z[t] = -3; bool open = false;
                for (int k = 0; k < l.Count; k++) { int x = l[k]; open |= _v[x].Any(v => v >= big); for (int i = 0; i < 3; i++) { int u = _n[x][i]; if (u >= 0 && _z[u] == -2 && !_fixed.Contains(Key(_v[x][(i + 1) % 3], _v[x][(i + 2) % 3]))) { _z[u] = -3; l.Add(u); } } }
                double off = 0, on = 0; if (!open) foreach (int x in l) { var (i, o) = Cover(x); on += i; off += o; }
                int z = on > 1e-6 && on > off ? zone++ : -1; foreach (int x in l) _z[x] = z; if (!open && z < 0 && off < 1e-6) thin.Add(l); else if (z < 0 && (open || on > 0.5)) leak.Add(l);
            }
            foreach (var l in leak) zone = Save(l, big, zone);
            foreach (var l in thin)
            {
                double all = 0, ok = 0; foreach (int x in l) for (int i = 0; i < 3; i++) { int u = _n[x][i], a = _v[x][(i + 1) % 3], b = _v[x][(i + 2) % 3]; if (!_fixed.Contains(Key(a, b))) continue; double s = (_q[b] - _q[a]).Len; all += s; if (u >= 0 && _z[u] >= 0) ok += s; }
                if (ok > 0.8 * all) { foreach (int x in l) _z[x] = zone; zone++; }
            }
        }

        /// <summary>Sa nga trekëndëshi bie mbi soletë dhe sa mbi boshllëk (m²).</summary>
        (double On, double Off) Cover(int x)
        {
            P2 a = _q[_v[x][0]], b = _q[_v[x][1]], c = _q[_v[x][2]]; double s = (b - a).Cross(c - a) / 2; int n = s > 4 * _h * _h / 1e6 ? 6 : 2, hit = 0, no = 0, cnt = 0;
            for (int i = 0; i < n; i++) for (int j = 0; j < n - i; j++) { double u = (i + 1.0 / 3) / n, v = (j + 1.0 / 3) / n; cnt++; int w = _in((a + (b - a) * u + (c - a) * v) * 1000 + _o); if (w > 0) hit++; else if (w == 0) no++; }
            return (s * hit / cnt, s * no / cnt);
        }

        /// <summary>
        /// Fusha që nuk mbyllet plotësisht (një hapje e vogël te kontura e soletës) lidhet me jashtë. Ajo nuk hidhet e gjitha: trekëndëshat mbi soletë mbahen një nga
        /// një, dhe rrjeta mbyllet te brinja e Delaunay-t përmes hapjes. Merren vetëm pjesët nga gjysmë metri katror e lart.
        /// </summary>
        int Save(List<int> l, int big, int zone)
        {
            var keep = new HashSet<int>(); var bare = new List<int>(); foreach (int x in l) { if (_v[x].Any(v => v >= big)) continue; var (on, off) = Cover(x); if (on > off && on > 1e-7) keep.Add(x); else if (on + off < 1e-9) bare.Add(x); }
            if (keep.Count == 0) return zone; bool Wall(int x, int i) => _fixed.Contains(Key(_v[x][(i + 1) % 3], _v[x][(i + 2) % 3]));
            // trekëndëshi mbi trupin e një trau a muri, i mbyllur mes soletës dhe aksit, shkon me soletën
            for (bool more = true; more;) { more = false; foreach (int x in bare) if (!keep.Contains(x)) { int near = 0, shut = 0; for (int i = 0; i < 3; i++) if (Wall(x, i)) shut++; else if (_n[x][i] >= 0 && keep.Contains(_n[x][i])) near++; if (near > 0 && near + shut >= 2) { keep.Add(x); more = true; } } }
            foreach (int t in keep.OrderBy(t => t).ToList())
            {
                if (_z[t] >= 0) continue; var part = new List<int> { t }; var seen = new HashSet<int> { t }; for (int k = 0; k < part.Count; k++) for (int i = 0; i < 3; i++) { int u = _n[part[k]][i]; if (u >= 0 && keep.Contains(u) && _z[u] < 0 && !Wall(part[k], i) && seen.Add(u)) part.Add(u); }
                if (part.Sum(x => Cover(x).On) > 0.5) { foreach (int x in part) _z[x] = zone; zone++; for (int k = 0; k < part.Count; k++) for (int i = 0; i < 3; i++) { int u = _n[part[k]][i]; if (u < 0 || _z[u] != _z[part[k]]) _fixed.Add(Key(_v[part[k]][(i + 1) % 3], _v[part[k]][(i + 2) % 3])); } } else foreach (int x in part) keep.Remove(x);
            }
            return zone;
        }

        /// <summary>Pikat brenda çdo fushe: rrjetë katrore me këndin e brinjëve të saj dhe hap sa <see cref="_h"/>.</summary>
        void Fill()
        {
            double h = _h / 1000; var zones = Enumerable.Range(0, _v.Count).Where(t => !_dead[t] && _z[t] >= 0).GroupBy(t => _z[t]).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var (zone, l) in zones)
            {
                var rim = new List<(P2 A, P2 B)>(); var own = new HashSet<int>();
                foreach (int t in l) { foreach (int v in _v[t]) own.Add(v); for (int i = 0; i < 3; i++) if (_fixed.Contains(Key(_v[t][(i + 1) % 3], _v[t][(i + 2) % 3]))) rim.Add((_q[_v[t][(i + 1) % 3]], _q[_v[t][(i + 2) % 3]])); }
                // këndi që ka më shumë brinjë (mod 90°)
                var hist = new double[90]; foreach (var (a, b) in rim) { double g = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI; int k = ((int)Math.Round(g) % 90 + 90) % 90; hist[k] += (b - a).Len; }
                int best = Enumerable.Range(0, 90).MaxBy(k => hist[(k + 89) % 90] + hist[k] + hist[(k + 1) % 90]); double sw = 0, sa = 0;
                foreach (var (a, b) in rim) { double g = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI; double e = (g - best) % 90; if (e > 45) e -= 90; if (e < -45) e += 90; if (Math.Abs(e) <= 1.6) { double w = (b - a).Len; sw += w; sa += w * e; } }
                double ang = (best + (sw > 0 ? sa / sw : 0)) * Math.PI / 180; var bb = Geo.BoundsOf(rim.SelectMany(s => new[] { s.A, s.B }).Concat(own.Select(i => _q[i])).Select(q => q.Rot(-ang)).ToList());
                int nx = Math.Max(1, (int)Math.Ceiling(bb.W / h - 0.05)), ny = Math.Max(1, (int)Math.Ceiling(bb.H / h - 0.05)); double hx = bb.W / nx, hy = bb.H / ny, keep = 0.55 * Math.Min(hx, hy); if (nx < 2 && ny < 2) continue;
                // brinjët dhe pikat e fushës sipas qelizave: largësia shihet vetëm nga ato afër
                double cell = Math.Max(hx, hy); var near = new Dictionary<(int, int), List<(P2 A, P2 B)>>(); (int, int) C(P2 q) => ((int)Math.Floor(q.X / cell), (int)Math.Floor(q.Y / cell));
                void Put(P2 a, P2 b) { var (x0, y0) = C(new P2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y))); var (x1, y1) = C(new P2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y))); for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) { if (!near.TryGetValue((x, y), out var o)) near[(x, y)] = o = new(); o.Add((a, b)); } }
                foreach (var (a, b) in rim) Put(a, b); foreach (int i in own) Put(_q[i], _q[i]);
                for (int j = 1; j < ny; j++) for (int k = 1; k < nx; k++)
                    {
                        int i = (j & 1) == 1 ? k : nx - k; var q = new P2(bb.MinX + i * hx, bb.MinY + j * hy).Rot(ang); var (cx, cy) = C(q); bool ok = true;
                        for (int x = cx - 1; x <= cx + 1 && ok; x++) for (int y = cy - 1; y <= cy + 1 && ok; y++) if (near.TryGetValue((x, y), out var o)) foreach (var (a, b) in o) if (Geo.DistToSeg(q, a, b) < keep) { ok = false; break; }
                        if (!ok) continue; int t = Locate(q); if (_z[t] != zone) continue; int id = _q.Count; _q.Add(q); _at.Add(-1); _last = t; if (!Insert(id)) { _q.RemoveAt(id); _at.RemoveAt(id); }
                    }
            }
        }

        /// <summary>Bashkon trekëndëshat në katërkëndësha, më të mirët të parët; ç'mbetet rri trekëndësh.</summary>
        void Quads()
        {
            int big = _n0; var map = new int[_q.Count]; for (int i = 0; i < _q.Count; i++) { if (i < big) map[i] = i; else if (i < big + 3) map[i] = -1; else { map[i] = _m.Pts.Count; _m.Pts.Add(_q[i] * 1000 + _o); } }
            var pair = new List<(double Q, int T, int I)>(); var used = new bool[_v.Count];
            for (int t = 0; t < _v.Count; t++)
            {
                if (_dead[t] || _z[t] < 0) continue;
                for (int i = 0; i < 3; i++)
                {
                    int u = _n[t][i], b = _v[t][(i + 1) % 3], c = _v[t][(i + 2) % 3]; if (u <= t || _z[u] != _z[t] || _fixed.Contains(Key(b, c))) continue; int d = _v[u].First(k => k != b && k != c); var l = new[] { _q[_v[t][i]], _q[b], _q[d], _q[c] };
                    double worst = 0; for (int k = 0; k < 4; k++) { P2 e = l[(k + 3) % 4] - l[k], f = l[(k + 1) % 4] - l[k]; worst = Math.Max(worst, Math.Abs(Math.Atan2(f.Cross(e), f.Dot(e)) * 180 / Math.PI - 90)); }
                    if (worst < 50) pair.Add((worst, t, i));
                }
            }
            foreach (var (_, t, i) in pair.OrderBy(x => x.Q).ThenBy(x => x.T).ThenBy(x => x.I))
            {
                int u = _n[t][i]; if (used[t] || used[u]) continue; used[t] = used[u] = true; int b = _v[t][(i + 1) % 3], c = _v[t][(i + 2) % 3], d = _v[u].First(k => k != b && k != c);
                _m.Faces.Add(new[] { map[_v[t][i]], map[b], map[d], map[c] }); _m.Zone.Add(_z[t]);
            }
            for (int t = 0; t < _v.Count; t++) if (!_dead[t] && _z[t] >= 0 && !used[t]) { _m.Faces.Add(_v[t].Select(i => map[i]).ToArray()); _m.Zone.Add(_z[t]); }
        }
    }
}
