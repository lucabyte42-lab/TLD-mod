// When the aurora is in the sky the mechanical dog takes its charge from it: small arcs crawl over the shell, jump from the
// feet to the ground and leap off into the air, in waves, a surge and then a pause, with sparks falling and a cold light
// that flickers on the snow around it. Only something to see and hear: it changes nothing in what the dog does.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Il2Cpp;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class DogSparks
    {
        public static int Force;                 // 0 with the aurora, 1 always (to try it), -1 never
        public static float Power = 1.5f;          // how many arcs: 0.2 a few, 2 a storm
        public static float Thick = 0.018f;      // metres
        public static float LightPower = 1.6f, LightRange = 6f;
        public static float SurgeMin = 1.6f, SurgeMax = 2.4f, RestMin = 1.5f, RestMax = 4.5f, RestLevel = 0.18f;
        // The game keeps its own spark sounds silent when there is no aurora, so the crackle is ours: files made by
        // mod\fischio\scintille.py in UserData (scintille-1/2/3.wav near, a few metres, far; fulmine.wav for the bolt),
        // played by Windows itself as the whistles are. "Sound" is a sound of the game to play as well, if ever wanted.
        public static string Sound = "";
        public static bool Crackle = true;
        public static float Near = 6f, Mid = 14f, Far = 28f;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

        internal static void Wav(string name)
        {
            try
            {
                string f = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, name);
                if (!File.Exists(f)) { _sndInfo = name + " missing"; return; }
                bool ok = PlaySound(f, IntPtr.Zero, 0x0001 | 0x0002 | 0x00020000);      // async, no default beep, a file
                _sndInfo = name + (ok ? " ok" : " (Windows does not play it)");
            }
            catch (Exception e) { _sndInfo = name + ": " + e.Message; }
        }
        // the shell seen as an egg, in the body's own space: where the arcs run
        public static Vector3 Centre = new Vector3(0f, 0.03f, -0.03f), Half = new Vector3(0.17f, 0.14f, 0.42f);

        const int Bolts = 9, Segs = 5, Motes = 18;

        class Bolt
        {
            public int Kind;                     // 0 over the shell, 1 foot to ground, 2 off into the air
            public Vector3 U1, U2, End;
            public int Foot;
            public float Life, Jit, Wait;
            public bool On;
            public readonly Transform[] Seg = new Transform[Segs];
            public readonly Vector3[] Pt = new Vector3[Segs + 1];   // body space for 0 and 2, world for 1
        }

        // the shot of a charged dog: for an instant a bolt joins the muzzle to the animal, and bursts on it
        public static float StrikeTime = 0.28f, StrikeThick = 0.035f, StrikeLight = 5f;
        const int Long = 16, Burst = 5, BurstSegs = 3;
        static readonly Transform[] _long = new Transform[Long], _fork = new Transform[Long / 2];
        static readonly Transform[] _burst = new Transform[Burst * BurstSegs];
        static Light _hitLight;
        static Vector3 _sFrom, _sTo;
        static float _sLife, _sJit;
        static int _strikes;

        static GameObject _root;
        static readonly Bolt[] _bolt = new Bolt[Bolts];
        static readonly Transform[] _mote = new Transform[Motes];
        static readonly Vector3[] _moteVel = new Vector3[Motes];
        static readonly float[] _moteLife = new float[Motes];
        static Material _core, _tint;
        static Light _light;
        static float _level, _phaseT, _colT;
        static bool _surge, _was;
        static uint _snd;
        static int _active;
        static string _info = "never", _sndInfo = "";
        static Color _colour = new Color(0.45f, 1f, 0.8f);

        static float R(float a, float b) => UnityEngine.Random.Range(a, b);

        static bool Aurora(out float alpha)
        {
            alpha = 0f;
            try
            {
                var am = GameManager.GetAuroraManager();
                if (am == null || !am.AuroraIsActive()) return false;
                alpha = Mathf.Clamp01(am.GetNormalizedAlpha());
                var c = am.GetAuroraColour();
                if (c.r + c.g + c.b > 0.3f) _colour = c;
                return true;
            }
            catch (Exception e) { _info = "aurora: " + e.Message; return false; }
        }

        static void Colours()
        {
            float m = Mathf.Max(_colour.r, Mathf.Max(_colour.g, _colour.b));
            var full = m > 0.01f ? new Color(_colour.r / m, _colour.g / m, _colour.b / m) : Color.white;
            var core = Color.Lerp(full, Color.white, 0.7f);
            Paint(0, _core, core, 4f);
            Paint(1, _tint, Color.Lerp(full, Color.white, 0.25f), 3f);
            if (_light != null) _light.color = Color.Lerp(full, Color.white, 0.35f);
            if (_hitLight != null) _hitLight.color = Color.Lerp(full, Color.white, 0.35f);
        }

        static readonly Texture2D[] _tex = new Texture2D[2];
        static string _matInfo = "";

        internal static Material Bright(int k)
        {
            try
            {
                var sh = Shader.Find("Unlit/Color");
                if (sh != null) { _matInfo = "Unlit/Color"; return new Material(sh); }
                sh = Shader.Find("Unlit/Transparent Colored");
                if (sh != null)
                {
                    _tex[k] = new Texture2D(1, 1);
                    _tex[k].SetPixel(0, 0, Color.white); _tex[k].Apply();
                    var m = new Material(sh);
                    m.mainTexture = _tex[k];
                    _matInfo = "Unlit/Transparent Colored";
                    return m;
                }
            }
            catch (Exception e) { _matInfo = "error: " + e.Message; }
            if (_matInfo.Length == 0) _matInfo = "the dog's material";
            return Dog.Glow(Color.white);
        }

        static void Paint(int k, Material m, Color c, float glow)
        {
            if (m == null) return;
            if (_tex[k] != null) { _tex[k].SetPixel(0, 0, c); _tex[k].Apply(); return; }
            m.color = c;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * glow);
        }

        static Transform Part(PrimitiveType type, string name, Material mat)
        {
            var t = Dog.Part(type, _root.transform, name, mat);
            try { t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } catch { }
            t.gameObject.SetActive(false);
            return t;
        }

        static void Build(GameObject dogRoot)
        {
            _root = new GameObject("scintille dell'aurora");
            _root.transform.SetParent(dogRoot.transform, false);
            _core = Bright(0); _tint = Bright(1);
            for (int i = 0; i < Bolts; i++)
            {
                var b = new Bolt { Wait = R(0f, 0.5f) };
                for (int s = 0; s < Segs; s++) b.Seg[s] = Part(PrimitiveType.Cube, "arco", i % 3 == 2 ? _tint : _core);
                _bolt[i] = b;
            }
            for (int i = 0; i < Long; i++) _long[i] = Part(PrimitiveType.Cube, "fulmine", _core);
            for (int i = 0; i < _fork.Length; i++) _fork[i] = Part(PrimitiveType.Cube, "fulmine, ramo", _tint);
            for (int i = 0; i < _burst.Length; i++) _burst[i] = Part(PrimitiveType.Cube, "fulmine, scoppio", i % 2 == 0 ? _core : _tint);
            try
            {
                var hg = new GameObject("luce del fulmine");
                hg.transform.SetParent(_root.transform, false);
                _hitLight = hg.AddComponent<Light>();
                _hitLight.type = LightType.Point; _hitLight.shadows = LightShadows.None; _hitLight.range = 9f; _hitLight.intensity = 0f;
            }
            catch { _hitLight = null; }
            for (int i = 0; i < Motes; i++) { _mote[i] = Part(PrimitiveType.Sphere, "scintilla", i % 2 == 0 ? _core : _tint); _moteLife[i] = 0f; }
            try
            {
                var lg = new GameObject("luce delle scintille");
                lg.transform.SetParent(_root.transform, false);
                _light = lg.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.shadows = LightShadows.None;
                _light.range = LightRange;
                _light.intensity = 0f;
            }
            catch (Exception e) { _light = null; _info = "light: " + e.Message; }
            Colours();
        }

        static Vector3 OnShell(Vector3 u, float lift) =>
            Centre + new Vector3(u.x * Half.x, u.y * Half.y, u.z * Half.z) * (1f + lift);

        static Vector3 Dir()
        {
            var u = UnityEngine.Random.onUnitSphere;
            if (u.y < 0f && UnityEngine.Random.value < 0.7f) u.y = -u.y;      // most of them where they are seen: back and flanks
            return u;
        }

        static void Shape(Bolt b, Transform body)
        {
            b.Jit = R(0.025f, 0.05f);
            if (b.Kind == 0)
            {
                for (int k = 0; k <= Segs; k++)
                {
                    float t = k / (float)Segs;
                    var u = Vector3.Lerp(b.U1, b.U2, t).normalized;
                    float arch = Mathf.Sin(Mathf.PI * t);
                    b.Pt[k] = OnShell(u, 0.04f + 0.16f * arch) + UnityEngine.Random.insideUnitSphere * 0.03f * arch;
                }
            }
            else if (b.Kind == 2)
            {
                var a = OnShell(b.U1, 0.03f);
                for (int k = 0; k <= Segs; k++)
                {
                    float t = k / (float)Segs;
                    b.Pt[k] = Vector3.Lerp(a, a + b.End, t) + UnityEngine.Random.insideUnitSphere * 0.045f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.4f));
                }
            }
            else
            {
                var feet = Dog.Feet;
                var a = feet[b.Foot] != null ? feet[b.Foot].position + Vector3.up * 0.03f : body.position;
                for (int k = 0; k <= Segs; k++)
                {
                    float t = k / (float)Segs;
                    var p = Vector3.Lerp(a, b.End, t);
                    p.y += 0.10f * Mathf.Sin(Mathf.PI * t);
                    b.Pt[k] = p + UnityEngine.Random.insideUnitSphere * 0.04f * Mathf.Sin(Mathf.PI * t);
                }
            }
        }

        static void Strike(Bolt b, Transform body)
        {
            float r = UnityEngine.Random.value;
            b.Kind = r < 0.55f ? 0 : r < 0.80f ? 1 : 2;
            b.U1 = Dir();
            if (b.Kind == 0) b.U2 = (b.U1 + UnityEngine.Random.onUnitSphere * R(0.5f, 1.1f)).normalized;
            else if (b.Kind == 2) b.End = new Vector3(b.U1.x, Mathf.Abs(b.U1.y) + 0.3f, b.U1.z).normalized * R(0.16f, 0.34f);
            else
            {
                b.Foot = UnityEngine.Random.Range(0, 4);
                var feet = Dog.Feet;
                var a = feet[b.Foot] != null ? feet[b.Foot].position : body.position;
                float ang = R(0f, Mathf.PI * 2f), d = R(0.15f, 0.5f);
                var e = a + new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
                RaycastHit hit;
                if (Physics.Raycast(e + Vector3.up * 0.6f, Vector3.down, out hit, 1.6f, Dog.GroundMask, QueryTriggerInteraction.Ignore)) e.y = hit.point.y + 0.01f;
                b.End = e;
            }
            b.Life = R(0.06f, 0.18f);
            b.On = true;
            Shape(b, body);
            // a spark or two thrown where the arc ends
            int n = UnityEngine.Random.value < 0.6f ? 1 : 2;
            var from = b.Kind == 1 ? b.Pt[Segs] : body.TransformPoint(b.Pt[Segs]);
            for (int i = 0; i < Motes && n > 0; i++)
            {
                if (_moteLife[i] > 0f) continue;
                _moteLife[i] = R(0.35f, 0.8f);
                _moteVel[i] = new Vector3(R(-0.9f, 0.9f), R(0.6f, 2.2f), R(-0.9f, 0.9f));
                _mote[i].position = from;
                _mote[i].gameObject.SetActive(true);
                n--;
            }
        }

        static void Draw(Bolt b, Transform body)
        {
            float w = Thick * R(0.7f, 1.3f);
            for (int s = 0; s < Segs; s++)
            {
                Vector3 a = b.Pt[s], c = b.Pt[s + 1];
                if (b.Kind != 1) { a = body.TransformPoint(a); c = body.TransformPoint(c); }
                var d = c - a;
                float len = d.magnitude;
                var t = b.Seg[s];
                if (len < 1e-4f) { t.gameObject.SetActive(false); continue; }
                t.position = (a + c) * 0.5f;
                t.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
                float ww = w * (s == Segs - 1 ? 0.6f : 1f);
                t.localScale = new Vector3(ww, len * 1.06f, ww);
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            }
        }

        static void Stick(Transform t, Vector3 a, Vector3 c, float w)
        {
            var d = c - a;
            float len = d.magnitude;
            if (len < 1e-4f) { t.gameObject.SetActive(false); return; }
            t.position = (a + c) * 0.5f;
            t.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
            t.localScale = new Vector3(w, len * 1.04f, w);
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }

        /// <summary>The dog has fired while it is charged: the bolt from its muzzle to what it hit.</summary>
        public static void Lightning(Vector3 from, Vector3 to)
        {
            if (!_was || _root == null) return;
            _sFrom = from; _sTo = to; _sLife = StrikeTime; _sJit = 0f; _strikes++;
            if (Crackle) Wav("fulmine.wav");
            for (int i = 0, n = 6; i < Motes && n > 0; i++)
            {
                if (_moteLife[i] > 0f) continue;
                _moteLife[i] = R(0.4f, 0.9f);
                _moteVel[i] = new Vector3(R(-2f, 2f), R(0.8f, 3f), R(-2f, 2f));
                _mote[i].position = to;
                _mote[i].gameObject.SetActive(true);
                n--;
            }
        }

        static void StrikeUpdate(float dt)
        {
            if (_sLife <= 0f) return;
            _sLife -= dt; _sJit -= dt;
            if (_sLife <= 0f)
            {
                foreach (var t in _long) if (t != null) t.gameObject.SetActive(false);
                foreach (var t in _fork) if (t != null) t.gameObject.SetActive(false);
                foreach (var t in _burst) if (t != null) t.gameObject.SetActive(false);
                if (_hitLight != null) _hitLight.intensity = 0f;
                return;
            }
            float fade = Mathf.Clamp01(_sLife / StrikeTime);
            if (_hitLight != null) { _hitLight.transform.position = _sTo + Vector3.up * 0.3f; _hitLight.intensity = StrikeLight * fade * R(0.6f, 1.2f); }
            if (_sJit > 0f) return;
            _sJit = 0.035f;
            var d = _sTo - _sFrom;
            float dist = d.magnitude;
            float amp = Mathf.Min(0.9f, 0.06f + dist * 0.035f);
            float w = StrikeThick * Mathf.Lerp(0.35f, 1f, fade) * Mathf.Clamp(dist / 20f, 0.5f, 1.6f);
            var prev = _sFrom; int forkAt = UnityEngine.Random.Range(Long / 3, Long - 4); var forkFrom = _sFrom;
            for (int k = 1; k <= Long; k++)
            {
                float t = k / (float)Long;
                var p = Vector3.Lerp(_sFrom, _sTo, t) + UnityEngine.Random.insideUnitSphere * amp * Mathf.Sin(Mathf.PI * t);
                if (k == Long) p = _sTo;
                Stick(_long[k - 1], prev, p, w * R(0.75f, 1.25f));
                if (k == forkAt) forkFrom = p;
                prev = p;
            }
            // a branch that leaves the bolt and dies in the air
            var side = (d / Mathf.Max(0.01f, dist) + UnityEngine.Random.onUnitSphere * 0.7f).normalized;
            float step = Mathf.Min(1.2f, dist / Long);
            prev = forkFrom;
            for (int k = 0; k < _fork.Length; k++)
            {
                var p = prev + side * step + UnityEngine.Random.insideUnitSphere * amp * 0.45f;
                Stick(_fork[k], prev, p, w * 0.5f * (1f - k / (float)_fork.Length));
                prev = p;
            }
            // the burst on the animal
            for (int b = 0; b < Burst; b++)
            {
                var u = UnityEngine.Random.onUnitSphere; u.y = Mathf.Abs(u.y) * 0.7f - 0.15f;
                prev = _sTo;
                for (int s = 0; s < BurstSegs; s++)
                {
                    var p = prev + u.normalized * R(0.12f, 0.3f) + UnityEngine.Random.insideUnitSphere * 0.08f;
                    Stick(_burst[b * BurstSegs + s], prev, p, w * 0.55f * (1f - s / (float)(BurstSegs + 1)));
                    prev = p;
                }
            }
        }

        static void Hide(Bolt b)
        {
            b.On = false;
            for (int s = 0; s < Segs; s++) if (b.Seg[s] != null && b.Seg[s].gameObject.activeSelf) b.Seg[s].gameObject.SetActive(false);
        }

        static void Noise(bool on, Transform body)
        {
            if (on && Crackle && body != null)
            {
                var pt = GameManager.GetPlayerTransform();
                float d = pt != null ? (pt.position - body.position).magnitude : 0f;
                if (d < Near) Wav("scintille-1.wav"); else if (d < Mid) Wav("scintille-2.wav"); else if (d < Far) Wav("scintille-3.wav");
            }
            try
            {
                if (_snd != 0) { try { GameAudioManager.StopPlayingID(ref _snd, 250); } catch { } _snd = 0; }
                if (!on || string.IsNullOrEmpty(Sound) || body == null) return;
                try { _snd = GameAudioManager.PlaySoundWithPositionTracking(Sound, body.gameObject, null, default); } catch { }
                _sndInfo = Sound + (_snd != 0 ? " ok" : " (does not play)");
            }
            catch (Exception e) { _sndInfo = Sound + ": " + e.Message; }
        }

        /// <summary>The dog is gone or the scene changed: nothing left ringing.</summary>
        public static void Stop() { Noise(false, null); _was = false; _surge = false; _level = 0f; _active = 0; }

        public static void OnUpdate(float dt)
        {
            var dogRoot = Dog.RootGo; var body = Dog.BodyT;
            if (dogRoot == null || body == null) { if (_was) Stop(); return; }
            float alpha = 0f;
            bool aurora = Force >= 0 && Aurora(out alpha);
            bool on = Force > 0 || aurora;
            if (Force > 0 && !aurora) alpha = 1f;
            if (!on && !_was && _root == null) return;
            if (_root == null) Build(dogRoot);

            if (on && !_was)
            {
                _surge = true; _phaseT = R(SurgeMin, SurgeMax);
                Noise(true, body);
                _info = "charging";
            }
            if (!on && _was) { Noise(false, body); _info = "aurora over"; }
            _was = on;

            _colT -= dt;
            if (_colT <= 0f) { _colT = 0.5f; Colours(); }

            // the waves: a surge, then a pause with a stray arc now and then
            if (on)
            {
                _phaseT -= dt;
                if (_phaseT <= 0f)
                {
                    _surge = !_surge;
                    _phaseT = _surge ? R(SurgeMin, SurgeMax) : R(RestMin, RestMax);
                    Noise(_surge, body);
                }
            }
            float want = !on ? 0f : (_surge ? 1f : RestLevel) * Mathf.Lerp(0.5f, 1f, alpha) * Power;
            _level = Mathf.MoveTowards(_level, want, dt * (want > _level ? 4f : 1.5f));
            int allowed = Mathf.Clamp(Mathf.RoundToInt(Bolts * _level), _level > 0.05f ? 1 : 0, Bolts);

            _active = 0;
            for (int i = 0; i < Bolts; i++)
            {
                var b = _bolt[i];
                if (b == null) continue;
                if (b.On)
                {
                    b.Life -= dt; b.Jit -= dt;
                    if (b.Life <= 0f) { Hide(b); b.Wait = R(0.03f, 0.22f) / Mathf.Max(0.3f, _level); continue; }
                    if (b.Jit <= 0f) Shape(b, body);
                    Draw(b, body);
                    _active++;
                }
                else if (i < allowed)
                {
                    b.Wait -= dt;
                    if (b.Wait <= 0f) { Strike(b, body); Draw(b, body); _active++; }
                }
            }

            for (int i = 0; i < Motes; i++)
            {
                if (_moteLife[i] <= 0f) continue;
                _moteLife[i] -= dt;
                var t = _mote[i];
                if (_moteLife[i] <= 0f) { t.gameObject.SetActive(false); continue; }
                var v = _moteVel[i]; v.y -= 6.5f * dt; _moteVel[i] = v;
                t.position += v * dt;
                float s = 0.016f * Mathf.Clamp01(_moteLife[i] / 0.3f);
                t.localScale = new Vector3(s, s, s);
            }

            StrikeUpdate(dt);

            if (_light != null)
            {
                _light.transform.position = body.position + Vector3.up * 0.25f;
                _light.range = LightRange;
                float li = _active == 0 ? 0f : LightPower * (0.35f + 0.22f * _active) * R(0.6f, 1.25f);
                _light.intensity = Mathf.Lerp(_light.intensity, li, 0.6f);
            }
        }

        public static Dictionary<string, object> Status()
        {
            float a; bool au = Aurora(out a);
            return new Dictionary<string, object>
            {
                ["aurora"] = au, ["alpha"] = Math.Round(a, 2), ["force"] = Force, ["power"] = Power, ["thick"] = Thick, ["light"] = LightPower, ["light_range"] = LightRange,
                ["level"] = Math.Round(_level, 2), ["surge"] = _surge, ["arcs"] = _active, ["strikes"] = _strikes, ["sound"] = Sound, ["played"] = _sndInfo, ["info"] = _info, ["material"] = _matInfo,
                ["colour"] = new float[] { _colour.r, _colour.g, _colour.b },
            };
        }
    }
}
