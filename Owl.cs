// The mechanical owl: a great horned owl, brown with ear tufts, with one eye replaced by a red lens, a steel plate with
// a copper cable on its skull (the neural control) and a steel plate on its chest.
// It is called from the mod's window (World, Owl): it flies in from behind the player, lands about two metres in front,
// folds its wings and follows the player with its head, up to three quarters of a turn each side; the body stays still.
// Pointing at its head and holding: "explore". Pointing at its body and holding: "send away".
// Explore: the view leaves the survivor and flies with the owl's eyes. The survivor stands where it was, unable to act
// (the game's own "locked" state). The game's camera keeps its effects; what moves it normally (the first person camera
// script) is switched off and the mod moves it instead.
// Mouse: where the owl looks, and so where it flies. W forward, S brake, A D sideways, Shift faster. No limit of distance.
// Holding the mouse button brings the view back to the survivor, and the owl flies back and lands in front again.
// Anything that takes the survivor out of the locked state (an animal's attack) ends the flight too.
// It is only drawn and moved by this mod: the game knows nothing about it and nothing is saved.
using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.Interactions;
using MelonLoader;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class Owl
    {
        public static bool Flying;                   // the view is in the air
        public static bool Armed;                    // asked: starts when no menu is open
        public static float Cruise = 5f, Fast = 11f, Dash = 24f, SideSpeed = 5f;
        public static float MinHeight = 1.6f;        // above the ground under it
        public static float HoldToReturn = 0.8f;     // seconds the mouse button must be held
        public static float LandAhead = 2.2f;        // metres in front of the player
        public static float HeadTurn = 135f;         // degrees each side
        public static string Info = "mai chiamato";

        public static bool Present => Pending || (_root != null && _state != St.Away);
        // called from the menu: it comes after a wait, so there is time to close the menu and look around
        public static float CallDelay = 10f, CallDelayAfterMenu = 4f;
        public static float CallFrom = 70f, CallHigh = 20f, CallSide = 25f;       // metres ahead, metres up, degrees to the right
        static float _callIn = -1f;
        public static bool Pending => _callIn >= 0f;
        /// <summary>Called or with the player: not away and not on its way out.</summary>
        public static bool Here => Pending || (_root != null && _state != St.Away && _state != St.Leaving);
        static bool _muteHold;
        public static bool Perched => _root != null && _state == St.Perched;

        enum St { Away, Arriving, Turning, Perched, Leaving }
        static St _state = St.Away;

        static MelonLogger.Instance _log;

        // ---- the flight of the view
        static vp_FPSCamera _fps;
        static Transform _cam;
        static Vector3 _homeLocalPos;
        static Quaternion _homeLocalRot;
        static Camera _weaponCam;
        static bool _weaponCamWasOn;
        static Vector3 _pos;
        static float _yaw, _pitch, _speed, _held;

        // ---- the bird
        static GameObject _root;
        static Transform _head, _wingBase;
        static readonly Transform[] _wing = new Transform[2], _elbow = new Transform[2], _wrist = new Transform[2], _tert = new Transform[2], _prim = new Transform[16];
        static Transform _lid, _lens;
        static float _idle, _ruffle, _ruffleT = 6f, _glanceT = 2f, _gYaw, _gPitch, _gRoll, _headRoll, _blink, _blinkT = 3f, _focus;
        static readonly TimedHoldInteraction[] _hold = new TimedHoldInteraction[2];     // 0 head: explore, 1 body: send away
        static readonly bool[] _holdWas = new bool[2];
        static readonly float[] _holdProg = new float[2];
        static Vector3 _from, _to, _leaveDir;
        static float _t, _dur, _bodyYaw, _headYaw, _headPitch, _fold = 1f, _flapT, _turnFrom;
        static int _mask = ~0;

        public static void Init(MelonLogger.Instance log) { _log = log; }

        static void Say(string msg)
        {
            try { HUDMessage.AddMessage(msg, false, false); } catch { }
            _log?.Msg(msg);
        }

        // ------------------------------------------------------------------ shape

        static Material Mat(Color c, bool glow = false, float gloss = 0.15f)
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial);
            UnityEngine.Object.Destroy(probe);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", glow ? 0f : gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (glow && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2.5f);
            }
            return m;
        }

        static Transform P(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // a thin rod from a to b, in the parent's own space
        static Transform Rod(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat)
        {
            var d = b - a;
            var t = P(PrimitiveType.Cylinder, parent, name, (a + b) * 0.5f, new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f), Vector3.zero, mat);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            return t;
        }

        // flat plates: every triangle has its own corners and its own normal. 'centre' tells which side looks out;
        // two-sided plates (wings, tail) are seen from both.
        static Transform Facets(Transform parent, string name, List<Vector3> tris, Material mat, Vector3? centre, bool twoSided = false)
        {
            int n = tris.Count;
            var pos = new List<Vector3>(); var nor = new List<Vector3>();
            for (int i = 0; i + 2 < n; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                var nn = Vector3.Cross(b - a, c - a).normalized;
                if (nn.sqrMagnitude < 0.5f) continue;
                if (centre.HasValue)
                {
                    var mid = (a + b + c) / 3f;
                    var cen = centre.Value; cen.y = mid.y;
                    var outw = mid - cen;
                    if (outw.sqrMagnitude < 1e-6f) outw = mid - centre.Value;
                    if (Vector3.Dot(nn, outw) < 0f) { var t = b; b = c; c = t; nn = -nn; }
                }
                pos.Add(a); pos.Add(b); pos.Add(c); nor.Add(nn); nor.Add(nn); nor.Add(nn);
                if (twoSided) { pos.Add(a); pos.Add(c); pos.Add(b); nor.Add(-nn); nor.Add(-nn); nor.Add(-nn); }
            }
            var idx = new int[pos.Count];
            var uv = new Vector2[pos.Count];
            for (int i = 0; i < idx.Length; i++) { idx[i] = i; uv[i] = new Vector2(pos[i].x * 2f, pos[i].y * 2f); }
            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = pos.ToArray();
            mesh.normals = nor.ToArray();
            mesh.uv = uv;
            mesh.triangles = idx;
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Vector3 RingPoint(float[] r, int k, int sides, float grow)
        {
            float a = (k + 0.5f) * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Sin(a) * r[1] * grow, r[0], Mathf.Cos(a) * r[2] * grow + r[3]);
        }

        // rings stacked along y: (y, half width, half depth, shift along z). 'from'..'to' picks the sides
        // (with 8 sides, 7 and 0 are the two at the front)
        static List<Vector3> Lathe(float[][] rings, int sides, int from = 0, int to = -1, bool caps = true, float grow = 1f)
        {
            if (to < 0) to = sides;
            var tris = new List<Vector3>();
            for (int i = 0; i + 1 < rings.Length; i++)
                for (int k = from; k < to; k++)
                {
                    Vector3 a = RingPoint(rings[i], k, sides, grow), b = RingPoint(rings[i], k + 1, sides, grow);
                    Vector3 c = RingPoint(rings[i + 1], k + 1, sides, grow), d = RingPoint(rings[i + 1], k, sides, grow);
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            if (caps)
                foreach (var r in new[] { rings[0], rings[rings.Length - 1] })
                {
                    var mid = new Vector3(0f, r[0], r[3]);
                    for (int k = 0; k < sides; k++) { tris.Add(mid); tris.Add(RingPoint(r, k, sides, grow)); tris.Add(RingPoint(r, k + 1, sides, grow)); }
                }
            return tris;
        }

        static void Tri(List<Vector3> l, Vector3 a, Vector3 b, Vector3 c) { l.Add(a); l.Add(b); l.Add(c); }
        static void Quad(List<Vector3> l, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(l, a, b, c); Tri(l, a, c, d); }

        public static string BankInfo = "non caricato";
        static float _bankAt = -100f;
        static string _bankLast = "";

        static void LoadBank()
        {
            if (Time.unscaledTime - _bankAt < 4f) return;
            _bankAt = Time.unscaledTime;
            try
            {
                uint id;
                var r = AkSoundEngine.LoadBank("AnimalPtarmigan", out id);
                BankInfo = "AnimalPtarmigan: " + r + " id=" + id;
                if (BankInfo != _bankLast) { _bankLast = BankInfo; _log?.Msg("gufo, suoni delle ali: " + BankInfo); }
            }
            catch (Exception e) { BankInfo = "AnimalPtarmigan: " + e.Message; if (BankInfo != _bankLast) { _bankLast = BankInfo; _log?.Warning("gufo, banco dei suoni: " + e); } }
        }

        // the ptarmigan's wing sounds follow its "flying" value (ground, take-off, in the air): told to the emitter if set
        public static float FlapFlying = 100f;
        public static int FlapCopies = 1;
        const uint PtarmiganFlyingRtpc = 419475361u;

        static void FlyingValue(GameObject at)
        {
            if (at == null) return;
            if (FlapReach > 0f && (at == _root || at == _testGo))
            {
                try
                {
                    GameAudioManager.EnsureEmitterIsRegistered(at);
                    var e2 = GameAudioManager.GetSoundEmitterFromGameObject(at);
                    AkSoundEngine.SetScalingFactor(e2 != null ? e2 : at, FlapReach);
                }
                catch { }
            }
            if (FlapFlying < 0f) return;
            try
            {
                GameAudioManager.SetRTPCValue(PtarmiganFlyingRtpc, FlapFlying, at);
                var em = GameAudioManager.GetSoundEmitterFromGameObject(at);
                if (em != null && em != at) GameAudioManager.SetRTPCValue(PtarmiganFlyingRtpc, FlapFlying, em);
            }
            catch { }
        }

        static void Build()
        {
            LoadBank();
            _root = new GameObject("GufoMeccanico");
            var rt = _root.transform;
            var feather = Mat(new Color(0.42f, 0.31f, 0.21f));
            var featherDark = Mat(new Color(0.27f, 0.19f, 0.13f));
            var featherLight = Mat(new Color(0.62f, 0.50f, 0.37f));
            var disc = Mat(new Color(0.70f, 0.56f, 0.40f));
            var steel = Mat(new Color(0.52f, 0.56f, 0.59f), false, 0.6f);
            var steelDark = Mat(new Color(0.16f, 0.18f, 0.20f), false, 0.5f);
            var copper = Mat(new Color(0.70f, 0.40f, 0.18f), false, 0.6f);
            var black = Mat(new Color(0.03f, 0.03f, 0.035f), false, 0.7f);
            var amber = Mat(new Color(0.90f, 0.62f, 0.10f), false, 0.7f);
            var horn = Mat(new Color(0.10f, 0.10f, 0.11f), false, 0.5f);
            var toe = Mat(new Color(0.66f, 0.58f, 0.40f));
            var red = Mat(new Color(1f, 0.16f, 0.10f), true);

            // body: an egg, fuller at the belly
            var body = new[]
            {
                new[] { 0.085f, 0.060f, 0.060f, -0.010f }, new[] { 0.130f, 0.105f, 0.100f, -0.005f }, new[] { 0.220f, 0.128f, 0.118f, 0.004f },
                new[] { 0.320f, 0.120f, 0.108f, 0.006f }, new[] { 0.390f, 0.095f, 0.088f, 0.002f }, new[] { 0.430f, 0.062f, 0.060f, 0.000f },
            };
            Facets(rt, "corpo", Lathe(body, 8), feather, Vector3.zero);
            // lighter belly, under the chest plate
            var belly = new[] { body[0], body[1], body[2] };
            Facets(rt, "ventre", Lathe(belly, 8, 0, 1, false, 1.03f), featherLight, Vector3.zero);
            Facets(rt, "ventre", Lathe(belly, 8, 7, 8, false, 1.03f), featherLight, Vector3.zero);
            // chest plate: steel over the breast, with a seam and rivets
            var chest = new[] { new[] { 0.215f, 0.128f, 0.118f, 0.004f }, new[] { 0.320f, 0.120f, 0.108f, 0.006f }, new[] { 0.385f, 0.097f, 0.090f, 0.002f } };
            Facets(rt, "piastra del petto", Lathe(chest, 8, 0, 1, false, 1.07f), steel, Vector3.zero);
            Facets(rt, "piastra del petto", Lathe(chest, 8, 7, 8, false, 1.07f), steel, Vector3.zero);
            P(PrimitiveType.Cube, rt, "giunto", new Vector3(0f, 0.30f, 0.121f), new Vector3(0.006f, 0.17f, 0.012f), new Vector3(-4f, 0f, 0f), steelDark);
            foreach (float sx in new[] { -1f, 1f })
            {
                P(PrimitiveType.Sphere, rt, "rivetto", new Vector3(sx * 0.030f, 0.365f, 0.098f), Vector3.one * 0.012f, Vector3.zero, steelDark);
                P(PrimitiveType.Sphere, rt, "rivetto", new Vector3(sx * 0.040f, 0.235f, 0.124f), Vector3.one * 0.012f, Vector3.zero, steelDark);
            }

            // tail: a flat wedge down and back
            var tail = new List<Vector3>();
            Quad(tail, new Vector3(-0.045f, 0.150f, -0.085f), new Vector3(0.045f, 0.150f, -0.085f), new Vector3(0.070f, 0.035f, -0.200f), new Vector3(-0.070f, 0.035f, -0.200f));
            Tri(tail, new Vector3(-0.070f, 0.035f, -0.200f), new Vector3(0.070f, 0.035f, -0.200f), new Vector3(0f, 0.015f, -0.235f));
            Facets(rt, "coda", tail, featherDark, null, true);

            // legs and feet: three toes forward, one back, dark claws
            foreach (float sx in new[] { -1f, 1f })
            {
                P(PrimitiveType.Sphere, rt, "zampa", new Vector3(sx * 0.048f, 0.070f, 0.010f), new Vector3(0.055f, 0.110f, 0.055f), Vector3.zero, featherLight);
                for (int k = -1; k <= 1; k++)
                {
                    var a = new Vector3(sx * 0.048f + k * 0.008f, 0.018f, 0.020f);
                    var b = new Vector3(sx * 0.048f + k * 0.030f, 0.010f, 0.068f);
                    Rod(rt, "dito", a, b, 0.008f, toe);
                    Rod(rt, "artiglio", b, b + new Vector3(k * 0.006f, -0.008f, 0.020f), 0.005f, horn);
                }
                Rod(rt, "dito", new Vector3(sx * 0.048f, 0.018f, 0.005f), new Vector3(sx * 0.048f, 0.010f, -0.030f), 0.008f, toe);
                Rod(rt, "artiglio", new Vector3(sx * 0.048f, 0.010f, -0.030f), new Vector3(sx * 0.048f, 0.002f, -0.046f), 0.005f, horn);
            }

            // wings: three bones as in a real wing (arm, forearm, hand), each with a thick cambered pad of small feathers
            // over its leading edge and a row of long separate feathers behind; the eight primaries each turn on the
            // hand, so the fan really closes when the wing folds
            var wb = new GameObject("ali"); _wingBase = wb.transform; _wingBase.SetParent(rt, false); _wingBase.localPosition = new Vector3(0f, 0.385f, -0.005f);
            for (int w = 0; w < 2; w++)
            {
                float s = w == 0 ? -1f : 1f;
                var g = new GameObject(w == 0 ? "ala sinistra" : "ala destra");
                _wing[w] = g.transform; _wing[w].SetParent(_wingBase, false); _wing[w].localPosition = new Vector3(s * 0.108f, 0f, 0f);
                // arm
                var pad = new List<Vector3>(); var mid = new List<Vector3>(); var dark = new List<Vector3>();
                Pad(pad, 0f, s * 0.13f, 0.045f, 0.048f, -0.065f, -0.060f, 0.034f, 0.030f);
                for (int j = 0; j < 4; j++)
                    Feather(j % 2 == 0 ? dark : mid, new Vector3(s * (0.005f + j * 0.036f), 0f, -0.035f), new Vector3(s * (-0.28f + j * 0.10f), 0f, -1f), 0.135f + j * 0.012f, 0.056f, 0.007f - j * 0.001f);
                Facets(_wing[w], "ala, omero", pad, feather, null, true);
                var tg = new GameObject("terziarie"); _tert[w] = tg.transform; _tert[w].SetParent(_wing[w], false);
                Facets(_tert[w], "ala, terziarie", mid, featherLight, null, true);
                Facets(_tert[w], "ala, terziarie", dark, featherDark, null, true);
                P(PrimitiveType.Sphere, _wing[w], "spalla", new Vector3(s * 0.005f, 0.002f, 0.008f), new Vector3(0.060f, 0.044f, 0.078f), Vector3.zero, feather);
                // forearm
                var e = new GameObject("gomito"); _elbow[w] = e.transform; _elbow[w].SetParent(_wing[w], false); _elbow[w].localPosition = new Vector3(s * 0.13f, 0f, 0f);
                pad = new List<Vector3>(); mid = new List<Vector3>(); dark = new List<Vector3>(); var pale = new List<Vector3>();
                Pad(pad, 0f, s * 0.15f, 0.048f, 0.050f, -0.050f, -0.040f, 0.030f, 0.024f);
                for (int j = 0; j < 6; j++)
                    Feather(j % 2 == 0 ? mid : dark, new Vector3(s * (0.008f + j * 0.026f), 0f, -0.020f), new Vector3(s * (0.04f + j * 0.055f), 0f, -1f), 0.185f, 0.046f, 0.005f - j * 0.0008f);
                for (int j = 0; j < 5; j++)      // a row of short pale-edged coverts over the roots of the long ones
                    Feather(pale, new Vector3(s * (0.014f + j * 0.030f), 0f, -0.030f), new Vector3(s * (0.05f + j * 0.04f), 0f, -1f), 0.075f, 0.040f, 0.011f);
                Facets(_elbow[w], "ala, avambraccio", pad, feather, null, true);
                Facets(_elbow[w], "ala, secondarie", mid, feather, null, true);
                Facets(_elbow[w], "ala, secondarie", dark, featherDark, null, true);
                Facets(_elbow[w], "ala, copritrici", pale, featherLight, null, true);
                // hand
                var h = new GameObject("polso"); _wrist[w] = h.transform; _wrist[w].SetParent(_elbow[w], false); _wrist[w].localPosition = new Vector3(s * 0.15f, 0f, 0f);
                pad = new List<Vector3>();
                Pad(pad, 0f, s * 0.085f, 0.050f, 0.022f, -0.040f, -0.012f, 0.024f, 0.012f);
                Facets(_wrist[w], "ala, mano", pad, feather, null, true);
                P(PrimitiveType.Sphere, _wrist[w], "polso", new Vector3(0f, 0.003f, 0.030f), new Vector3(0.034f, 0.026f, 0.044f), Vector3.zero, feather);
                for (int k = 0; k < 8; k++)
                {
                    var f = new GameObject("remigante " + (k + 1));
                    _prim[w * 8 + k] = f.transform; _prim[w * 8 + k].SetParent(_wrist[w], false);
                    _prim[w * 8 + k].localPosition = new Vector3(s * (0.070f - k * 0.008f), 0.006f - k * 0.0013f, 0.012f - k * 0.004f);
                    var blade = new List<Vector3>();
                    Feather(blade, Vector3.zero, new Vector3(s, 0f, 0f), PrimLen[k], 0.046f, 0f);
                    Facets(_prim[w * 8 + k], "remigante", blade, k % 2 == 0 ? featherDark : feather, null, true);
                }
            }

            // head: turns on the neck
            var hd = new GameObject("testa"); _head = hd.transform; _head.SetParent(rt, false); _head.localPosition = new Vector3(0f, 0.415f, 0.004f);
            var skull = new[]
            {
                new[] { -0.015f, 0.060f, 0.058f, 0f }, new[] { 0.035f, 0.098f, 0.092f, 0f }, new[] { 0.095f, 0.104f, 0.096f, 0f },
                new[] { 0.150f, 0.086f, 0.080f, 0f }, new[] { 0.178f, 0.045f, 0.042f, 0f },
            };
            Facets(_head, "testa", Lathe(skull, 8), feather, Vector3.zero);
            // ear tufts
            foreach (float sx in new[] { -1f, 1f })
            {
                var tuft = new List<Vector3>();
                Vector3 tip = new Vector3(sx * 0.112f, 0.226f, -0.016f), a = new Vector3(sx * 0.030f, 0.168f, 0.034f), b = new Vector3(sx * 0.096f, 0.132f, 0.024f), c = new Vector3(sx * 0.066f, 0.150f, -0.044f);
                Tri(tuft, a, b, tip); Tri(tuft, b, c, tip); Tri(tuft, c, a, tip);
                Facets(_head, "ciuffo", tuft, featherDark, new Vector3(sx * 0.07f, 0f, 0.005f));
            }
            // the face: two pale discs, a dark hooked beak between them
            P(PrimitiveType.Sphere, _head, "disco", new Vector3(-0.043f, 0.088f, 0.078f), new Vector3(0.086f, 0.092f, 0.040f), new Vector3(0f, -18f, 0f), disc);
            P(PrimitiveType.Sphere, _head, "disco", new Vector3(0.043f, 0.088f, 0.078f), new Vector3(0.086f, 0.092f, 0.040f), new Vector3(0f, 18f, 0f), disc);
            var beak = new List<Vector3>();
            {
                Vector3 a = new Vector3(-0.014f, 0.078f, 0.094f), b = new Vector3(0.014f, 0.078f, 0.094f), c = new Vector3(0f, 0.090f, 0.100f), tip = new Vector3(0f, 0.038f, 0.112f), back = new Vector3(0f, 0.060f, 0.088f);
                Tri(beak, a, c, tip); Tri(beak, c, b, tip); Tri(beak, a, tip, back); Tri(beak, tip, b, back);
                Facets(_head, "becco", beak, horn, null, true);
            }
            // the eye it was born with
            P(PrimitiveType.Sphere, _head, "occhio", new Vector3(-0.043f, 0.092f, 0.092f), new Vector3(0.040f, 0.040f, 0.024f), new Vector3(0f, -18f, 0f), amber);
            P(PrimitiveType.Sphere, _head, "pupilla", new Vector3(-0.045f, 0.092f, 0.101f), new Vector3(0.020f, 0.020f, 0.012f), new Vector3(0f, -18f, 0f), black);
            _lid = P(PrimitiveType.Sphere, _head, "palpebra", new Vector3(-0.0445f, 0.092f, 0.0965f), new Vector3(0.044f, 0.044f, 0.024f), new Vector3(0f, -18f, 0f), disc);
            _lid.gameObject.SetActive(false);
            // the electronic one: a riveted plate, a steel ring, a black barrel, a red lens
            var eye = new GameObject("occhio elettronico").transform; eye.SetParent(_head, false);
            eye.localPosition = new Vector3(0.043f, 0.092f, 0.086f); eye.localEulerAngles = new Vector3(0f, 18f, 0f);
            P(PrimitiveType.Cube, eye, "piastra", new Vector3(0.004f, 0.002f, 0f), new Vector3(0.080f, 0.074f, 0.016f), new Vector3(0f, 0f, 8f), steelDark);
            P(PrimitiveType.Cylinder, eye, "ghiera", new Vector3(0f, 0f, 0.012f), new Vector3(0.056f, 0.008f, 0.056f), new Vector3(90f, 0f, 0f), steel);
            P(PrimitiveType.Cylinder, eye, "canna", new Vector3(0f, 0f, 0.018f), new Vector3(0.042f, 0.010f, 0.042f), new Vector3(90f, 0f, 0f), black);
            _lens = P(PrimitiveType.Sphere, eye, "lente", new Vector3(0f, 0f, 0.024f), new Vector3(0.026f, 0.026f, 0.014f), Vector3.zero, red);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    P(PrimitiveType.Sphere, eye, "rivetto", new Vector3(0.004f + sx * 0.033f, 0.002f + sy * 0.030f, 0.008f), Vector3.one * 0.008f, Vector3.zero, steel);
            // neural control: a steel plate on the skull with three lights, and a copper cable down the nape
            P(PrimitiveType.Cube, _head, "placca", new Vector3(0f, 0.174f, -0.004f), new Vector3(0.084f, 0.016f, 0.066f), new Vector3(-6f, 0f, 0f), steel);
            P(PrimitiveType.Cube, _head, "placca, base", new Vector3(0f, 0.166f, -0.004f), new Vector3(0.096f, 0.010f, 0.078f), new Vector3(-6f, 0f, 0f), steelDark);
            for (int k = -1; k <= 1; k++)
                P(PrimitiveType.Sphere, _head, "luce", new Vector3(k * 0.024f, 0.184f, 0.008f), Vector3.one * 0.012f, Vector3.zero, red);
            foreach (float sx in new[] { -1f, 1f })
                P(PrimitiveType.Sphere, _head, "rivetto", new Vector3(sx * 0.034f, 0.183f, -0.026f), Vector3.one * 0.008f, Vector3.zero, steelDark);
            Vector3[] cable = { new Vector3(0.022f, 0.176f, -0.034f), new Vector3(0.050f, 0.165f, -0.072f), new Vector3(0.066f, 0.110f, -0.092f), new Vector3(0.052f, 0.050f, -0.088f), new Vector3(0.026f, 0.010f, -0.066f) };
            for (int k = 0; k + 1 < cable.Length; k++)
            {
                Rod(_head, "cavo", cable[k], cable[k + 1], 0.0055f, copper);
                P(PrimitiveType.Sphere, _head, "cavo, gomito", cable[k + 1], Vector3.one * 0.011f, Vector3.zero, copper);
            }
            P(PrimitiveType.Cylinder, _head, "presa", cable[4], new Vector3(0.022f, 0.008f, 0.022f), new Vector3(60f, 0f, 0f), steelDark);

            // what can be pointed at: the head (explore) and the body (send away)
            _hold[0] = null; _hold[1] = null;
            try
            {
                int layer = -1;
                foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container" })
                {
                    layer = LayerMask.NameToLayer(n);
                    if (layer >= 0) break;
                }
                var cc = GameManager.GetPlayerObject()?.GetComponent<CharacterController>();
                for (int k = 0; k < 2; k++)
                {
                    var go = new GameObject(k == 0 ? "gufo: esplora" : "gufo: manda via");
                    go.transform.SetParent(k == 0 ? _head : rt, false);
                    go.transform.localPosition = k == 0 ? new Vector3(0f, 0.10f, 0f) : new Vector3(0f, 0.21f, 0f);
                    go.layer = layer < 0 ? 0 : layer;
                    var box = go.AddComponent<BoxCollider>();
                    box.size = k == 0 ? new Vector3(0.26f, 0.26f, 0.24f) : new Vector3(0.34f, 0.40f, 0.30f);
                    if (cc != null) Physics.IgnoreCollision(cc, box, true);
                    var it = go.AddComponent<TimedHoldInteraction>();
                    string label = k == 0 ? Lang.T("Gufo: esplora", "Owl: explore") : Lang.T("Gufo: manda via", "Owl: send away");
                    it.m_DefaultHoverText = new LocalizedString { m_LocalizationID = label };
                    it.m_DefaultHoldText = new LocalizedString { m_LocalizationID = label };
                    it.m_DefaultHoldTime = 0.6f;
                    it.HoldTime = 0.6f;
                    it.m_CanInteract = true;
                    if (it.m_EventEntries == null)
                        it.m_EventEntries = new Il2CppSystem.Collections.Generic.List<InteractionEventEntry>();
                    _hold[k] = it; _holdWas[k] = false; _holdProg[k] = 0f;
                }
            }
            catch (Exception e) { _log?.Warning("gufo, comandi: " + e.Message); }

            _mask = ~0;
            try
            {
                var player = GameManager.GetPlayerObject();
                if (player != null) _mask &= ~(1 << player.layer);
                foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container", "Ignore Raycast", "NPC", "Player", "TransparentFX", "UI" })
                {
                    int l = LayerMask.NameToLayer(n);
                    if (l >= 0) _mask &= ~(1 << l);
                }
            }
            catch { }
        }

        // ------------------------------------------------------------------ the bird's life

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static Vector3 LandingSpot()
        {
            var player = GameManager.GetPlayerTransform();
            Vector3 fwd = player.forward;
            try { var c = GameManager.GetMainCamera(); if (c != null && !Flying) fwd = c.transform.forward; } catch { }
            fwd = Flat(fwd); fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            var p = player.position + fwd * LandAhead;
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 1.8f, Vector3.down, out hit, 6f, _mask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            else p.y = player.position.y;
            return p;
        }

        static void Arrive(Vector3 from, bool called = false)
        {
            _to = LandingSpot();
            var d = from - _to;
            float far = called ? 90f : 45f;
            if (d.magnitude > far) from = _to + d.normalized * far;
            _from = from;
            _dur = called ? Mathf.Clamp((_from - _to).magnitude / 8f, 4f, 9f) : Mathf.Clamp((_from - _to).magnitude / 9f, 2.2f, 5.5f);
            _t = 0f; _fold = 0f; _flapT = 0f; _beat = -1; _amp = 34f; _burst = false;
            _root.transform.localScale = Vector3.one;
            if (_lid != null) _lid.gameObject.SetActive(false);
            _state = St.Arriving;
            _root.SetActive(true);
            _head.localRotation = Quaternion.identity; _headYaw = 0f; _headPitch = 0f;
        }

        /// <summary>Call the owl: it flies in from behind the player and lands in front.</summary>
        public static void HootNow() { if (Perched) _hootT = 0f; }

        // a sound of the game played now, to find by ear which ones can be heard and how:
        // on "owl" (the bird), "near" (a thing one metre in front of the eyes) or "player"; mode "track", "plain" or "3d";
        // tod: the hour told to that emitter (below zero: untouched); sw: "Group=State" set on it first
        static GameObject _testGo;
        static string _runEv; static int _runLeft, _runCopies; static float _runGap, _runT;

        /// <summary>A run of wing beats one metre in front of the eyes: how many, how many a second, how many copies each.</summary>
        public static string Run(string ev, int beats, float rate, int copies, string label)
        {
            _runEv = string.IsNullOrEmpty(ev) ? FlapSound : ev; _runLeft = Mathf.Clamp(beats, 1, 400); _runCopies = Mathf.Clamp(copies, 1, 12);
            _runGap = 1f / Mathf.Clamp(rate, 0.3f, 12f); _runT = 0f;
            if (!string.IsNullOrEmpty(label)) Say(label);
            return "ok";
        }

        static void RunTick()
        {
            if (_runLeft <= 0) return;
            _runT -= Time.unscaledDeltaTime;
            if (_runT > 0f) return;
            _runT += _runGap; _runLeft--;
            try
            {
                if (_testGo == null) _testGo = new GameObject("GufoProvaSuono");
                var c = GameManager.GetMainCamera();
                if (c != null) _testGo.transform.position = c.transform.position + c.transform.forward * 1f;
                LoadBank(); FlyingValue(_testGo);
                for (int k = 0; k < _runCopies; k++) GameAudioManager.PlaySoundWithPositionTracking(_runEv, _testGo, null, default);
            }
            catch { _runLeft = 0; }
        }

        public static string Test(string ev, string on, string mode, float tod, string sw, string label, string rtpc = "")
        {
            try
            {
                LoadBank();
                GameObject go = null;
                if (on == "owl") go = _root;
                else if (on == "player") go = GameManager.GetPlayerObject();
                else
                {
                    if (_testGo == null) _testGo = new GameObject("GufoProvaSuono");
                    var c = GameManager.GetMainCamera();
                    if (c != null) _testGo.transform.position = c.transform.position + c.transform.forward * 1f;
                    go = _testGo;
                }
                if (go == null) return "nessun oggetto per '" + on + "'";
                string note = "";
                GameObject em = null;
                try { GameAudioManager.EnsureEmitterIsRegistered(go); em = GameAudioManager.GetSoundEmitterFromGameObject(go); } catch (Exception e) { note += " emettitore: " + e.Message; }
                if (tod >= 0f && on != "player")
                {
                    try { GameAudioManager.SetRTPCValue(TimeOfDayRtpc, tod, go); if (em != null && em != go) GameAudioManager.SetRTPCValue(TimeOfDayRtpc, tod, em); note += " ora=" + tod; }
                    catch (Exception e) { note += " ora: " + e.Message; }
                }
                if (!string.IsNullOrEmpty(sw) && sw.Contains("=") && on != "player")
                {
                    var kv = sw.Split('=');
                    try
                    {
                        var r1 = AkSoundEngine.SetSwitch(kv[0], kv[1], go);
                        string r2 = "";
                        if (em != null && em != go) r2 = "/" + AkSoundEngine.SetSwitch(kv[0], kv[1], em);
                        note += " " + sw + ":" + r1 + r2;
                    }
                    catch (Exception e) { note += " switch: " + e.Message; }
                }
                if (!string.IsNullOrEmpty(rtpc) && rtpc.Contains("=") && on != "player")
                {
                    try
                    {
                        var kv = rtpc.Split('=');
                        uint rid = uint.Parse(kv[0]); float rv = float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture);
                        GameAudioManager.SetRTPCValue(rid, rv, go); if (em != null && em != go) GameAudioManager.SetRTPCValue(rid, rv, em);
                        note += " rtpc " + rtpc;
                    }
                    catch (Exception e) { note += " rtpc: " + e.Message; }
                }
                uint id = 0;
                if (mode == "plain") id = GameAudioManager.PlaySound(ev, go);
                else if (mode == "3d") id = GameAudioManager.Play3DSound(ev, go);
                else id = GameAudioManager.PlaySoundWithPositionTracking(ev, go, null, default);
                if (!string.IsNullOrEmpty(label)) Say(label);
                return ev + " su " + on + " (" + (em != null ? em.name : "?") + ") " + mode + " id=" + id + note;
            }
            catch (Exception e) { return "errore: " + e.Message; }
        }

        public static string Call(float delay = -1f)
        {
            try
            {
                if (GameManager.GetPlayerTransform() == null) return Lang.T("non in partita", "not in a game");
                if (Flying) return Lang.T("sei in volo", "you are flying");
                if (Pending) return Lang.T("sta già arrivando", "already on its way");
                if (Indoors()) return Lang.T("al chiuso non può raggiungerti: chiamalo all'aperto", "it cannot reach you indoors: call it outside");
                if (_root != null && _state != St.Away && _state != St.Leaving) return Lang.T("il gufo è già qui", "the owl is already here");
                _callIn = delay >= 0f ? Mathf.Max(0.05f, delay) : CallDelay;
                Info = "arriva tra " + Mathf.CeilToInt(_callIn) + " secondi";
                return "ok";
            }
            catch (Exception e) { _log?.Warning("gufo, chiamata: " + e); return "errore: " + e.Message; }
        }

        static bool Indoors()
        {
            try { var w = GameManager.GetWeatherComponent(); return w != null && w.IsIndoorEnvironment(); } catch { return false; }
        }

        // the game's own owl call, now and then while it stands on the ground
        public static string HootSound = "Play_OwlSoundsDistant";
        public static float HootMin = 18f, HootMax = 40f, HootCut = 5f;
        public static float HootTimeOfDay = 0f;          // what the owl's emitter is told the hour is; below zero: left alone
        const uint TimeOfDayRtpc = 3729505769u;
        public static string HootInfo = "";
        static float _hootT = 5f, _hootStop;
        static uint _hootSnd;

        static void Hoot()
        {
            try
            {
                HootOff(200);
                if (string.IsNullOrEmpty(HootSound) || _root == null) return;
                uint id = 0;
                string night = "";
                if (HootTimeOfDay >= 0f)
                {
                    try
                    {
                        GameAudioManager.EnsureEmitterIsRegistered(_root);
                        var em = GameAudioManager.GetSoundEmitterFromGameObject(_root);
                        GameAudioManager.SetRTPCValue(TimeOfDayRtpc, HootTimeOfDay, _root);
                        if (em != null && em != _root) GameAudioManager.SetRTPCValue(TimeOfDayRtpc, HootTimeOfDay, em);
                        night = ", ora " + HootTimeOfDay.ToString("0.##") + (em != null ? " su " + em.name : "");
                    }
                    catch (Exception e) { night = ", ora non impostata: " + e.Message; }
                }
                try { id = GameAudioManager.PlaySoundWithPositionTracking(HootSound, _root, null, default); } catch { }
                if (id == 0) { try { id = GameAudioManager.PlaySound(HootSound, _root); } catch { } }
                _hootSnd = id; _hootStop = HootCut;
                HootInfo = HootSound + (id != 0 ? " ok" : " (non parte)") + night;
            }
            catch (Exception e) { HootInfo = HootSound + ": " + e.Message; }
        }

        static void HootOff(int fadeMs)
        {
            if (_hootSnd != 0) { try { GameAudioManager.StopPlayingID(ref _hootSnd, fadeMs); } catch { } _hootSnd = 0; }
        }

        // the wait is over: it flies in from far ahead of the player
        static void ComeNow()
        {
            try
            {
                var player = GameManager.GetPlayerTransform();
                if (player == null) return;
                if (Indoors()) { Info = "sei al chiuso: il gufo non viene"; Say(Lang.T("Sei al chiuso: il gufo non viene.", "You are indoors: the owl will not come.")); return; }
                if (_root == null) { _state = St.Away; Build(); }
                if (_state != St.Away && _state != St.Leaving) return;
                var look = Flat(player.forward).normalized;
                var dir = Quaternion.Euler(0f, CallSide, 0f) * look;
                Arrive(player.position + dir * CallFrom + Vector3.up * CallHigh, true);
                Info = "in arrivo, davanti a te sulla destra";
                Say(Lang.T("Il gufo sta arrivando.", "The owl is coming."));
            }
            catch (Exception e) { _log?.Warning("gufo, arrivo: " + e); Info = "errore: " + e.Message; }
        }

        /// <summary>Send it away: it takes off and disappears.</summary>
        public static string Dismiss()
        {
            if (Pending) { _callIn = -1f; Info = "chiamata annullata"; return "ok"; }
            if (_root == null || _state == St.Away) return Lang.T("il gufo non c'è", "the owl is not here");
            if (Flying) return Lang.T("sei in volo", "you are flying");
            var player = GameManager.GetPlayerTransform();
            var away = Flat(_root.transform.position - player.position);
            away = away.sqrMagnitude < 1e-4f ? Flat(player.forward).normalized : away.normalized;
            _leaveDir = (away + Vector3.Cross(Vector3.up, away) * 0.35f + Vector3.up * 0.42f).normalized;
            _t = 0f; _state = St.Leaving; _flapT = 0f; _beat = -1; _amp = 0f; _burst = false; HootOff(300);
            Info = "mandato via";
            return "ok";
        }

        static void Remove()
        {
            HootOff(100);
            try { if (_root != null) UnityEngine.Object.Destroy(_root); } catch { }
            _root = null; _state = St.Away;
        }

        static readonly float[] PrimLen = { 0.250f, 0.285f, 0.300f, 0.295f, 0.280f, 0.260f, 0.238f, 0.215f };
        static readonly float[] PrimOpen = { -9f, 1f, 11f, 22f, 34f, 46f, 58f, 70f };      // degrees from the hand, backwards

        // one long feather lying flat: two halves meeting on a raised shaft, a pointed rounded end
        static void Feather(List<Vector3> l, Vector3 b, Vector3 dir, float len, float w, float y)
        {
            dir.y = 0f; dir.Normalize();
            var side = new Vector3(dir.z, 0f, -dir.x) * (w * 0.5f);
            var up = Vector3.up * y; var ridge = Vector3.up * (w * 0.16f);
            Vector3 m = b + dir * (len * 0.74f);
            Vector3 a0 = b - side * 0.55f + up, a1 = b + side * 0.55f + up, c0 = b + up + ridge;
            Vector3 e0 = m - side + up, e1 = m + side + up, c1 = m + up + ridge * 0.8f;
            Vector3 n0 = b + dir * (len * 0.93f) - side * 0.55f + up, n1 = b + dir * (len * 0.93f) + side * 0.55f + up, t = b + dir * len + up + ridge * 0.3f;
            Quad(l, a0, e0, c1, c0); Quad(l, c0, c1, e1, a1);
            Quad(l, e0, n0, t, c1); Quad(l, c1, t, n1, e1);
        }

        // the thick part of a wing between two stations: rounded leading edge, highest at a third of its depth, thin behind
        static void Pad(List<Vector3> l, float x0, float x1, float lead0, float lead1, float trail0, float trail1, float th0, float th1)
        {
            Vector3 L0 = new Vector3(x0, th0 * 0.35f, lead0), R0 = new Vector3(x0, th0, Mathf.Lerp(lead0, trail0, 0.32f)), T0 = new Vector3(x0, 0.003f, trail0), B0 = new Vector3(x0, -th0 * 0.45f, Mathf.Lerp(lead0, trail0, 0.12f));
            Vector3 L1 = new Vector3(x1, th1 * 0.35f, lead1), R1 = new Vector3(x1, th1, Mathf.Lerp(lead1, trail1, 0.32f)), T1 = new Vector3(x1, 0.003f, trail1), B1 = new Vector3(x1, -th1 * 0.45f, Mathf.Lerp(lead1, trail1, 0.12f));
            Quad(l, L0, L1, R1, R0); Quad(l, R0, R1, T1, T0); Quad(l, B0, B1, L1, L0); Quad(l, T0, T1, B1, B0);
            Tri(l, L0, R0, B0); Tri(l, R0, T0, B0); Tri(l, L1, R1, B1); Tri(l, R1, T1, B1);
        }

        // wings. t counts beats, 'amp' is how far they swing, 'bias' where they rest; _fold 0 is open, 1 closed along the body.
        // 'level' keeps them flat while the body leans forward. Folding is a real fold: the arm swings back, the forearm
        // comes forward, the hand goes back again and the fan of primaries closes.
        static void Wings(float t, float amp, float level, float bias = 8f)
        {
            float p = t * Mathf.PI * 2f;
            float flap = bias + amp * Mathf.Sin(p);
            float lag = amp * Mathf.Sin(p - 0.8f);                         // the hand follows the arm a moment later
            float up = amp > 0.1f ? Mathf.Max(0f, Mathf.Cos(p)) : 0f;      // rising: the wing gathers itself
            float open = 1f - _fold;
            _wingBase.localRotation = Quaternion.Euler(-level * open, 0f, 0f);
            for (int w = 0; w < 2; w++)
            {
                float s = w == 0 ? -1f : 1f;
                float a = Mathf.Lerp(flap, -84f, _fold);
                float sh = Mathf.Lerp(-6f + 5f * up, 70f, _fold), el = Mathf.Lerp(14f + 26f * up, -145f, _fold), wr = Mathf.Lerp(12f + 30f * up, 107f, _fold);
                // the arm's own long feathers would stand up over the back once it lies along the body: they tuck in
                _tert[w].localScale = new Vector3(1f, 1f, Mathf.Lerp(1f, 0.22f, _fold));
                _wing[w].localRotation = Quaternion.Euler(0f, 0f, s * a) * Quaternion.Euler(0f, s * sh, 0f);
                _elbow[w].localRotation = Quaternion.Euler(0f, s * el, 0f);
                _wrist[w].localRotation = Quaternion.Euler(0f, 0f, s * lag * 0.45f * open) * Quaternion.Euler(0f, s * wr, 0f);
                for (int k = 0; k < 8; k++)
                {
                    float ang = Mathf.Lerp(Mathf.Lerp(PrimOpen[k], PrimOpen[k] * 0.55f + 8f, up), 5f + k * 2.3f, _fold);
                    _prim[w * 8 + k].localRotation = Quaternion.Euler(0f, s * ang, s * -lag * 0.10f * open * (1f - k / 7f));
                }
            }
        }

        // ------------------------------------------------------------------ sound: the ptarmigan's wing, at an owl's pace

        public static string FlapSound = "Play_FlagFlappingHeavyInterior";
        public static float FlapGap = 0.6f;          // at least this long between two wing sounds
        public static float FlapReach = 8f;          // how many times further than the recording's own five metres
        static float _flapAt = -10f;
        public static float FlapRate = 2.3f;         // beats a second in level flight
        public static string SoundInfo = "mai suonato";
        static uint _flapSnd;
        static int _beat = -1, _viewBeat = -1;
        static float _viewFlap;

        static void FlapSnd(GameObject at)
        {
            try
            {
                if (string.IsNullOrEmpty(FlapSound) || at == null) return;
                if (Time.time - _flapAt < FlapGap) return;
                _flapAt = Time.time;
                LoadBank(); FlyingValue(at);
                uint id = 0;
                for (int c = 0; c < Mathf.Clamp(FlapCopies, 1, 12); c++)
                {
                    try { id = GameAudioManager.PlaySoundWithPositionTracking(FlapSound, at, null, default); } catch { }
                }
                _flapSnd = id;
                SoundInfo = FlapSound + (id != 0 ? " ok" : " (non parte)");
            }
            catch (Exception e) { SoundInfo = FlapSound + ": " + e.Message; }
        }

        // the flurry of a bird leaving the ground or braking to land: the ptarmigan's own burst, once
        public static string BurstSound = "Play_FlagFlappingHeavyInterior";
        static float _amp;
        static bool _burst;

        static void Burst(GameObject at)
        {
            try
            {
                if (string.IsNullOrEmpty(BurstSound) || at == null) return;
                _flapAt = Time.time - FlapGap * 0.5f;
                LoadBank(); FlyingValue(at);
                for (int c = 1; c < Mathf.Clamp(FlapCopies, 1, 12); c++)
                {
                    try { GameAudioManager.PlaySoundWithPositionTracking(BurstSound, at, null, default); } catch { }
                }
                uint id = 0;
                try { id = GameAudioManager.PlaySoundWithPositionTracking(BurstSound, at, null, default); } catch { }
                if (id == 0) { var pl = GameManager.GetPlayerObject(); if (pl != null) GameAudioManager.PlaySound(BurstSound, pl); }
            }
            catch { }
        }

        // one sound at the start of every downstroke
        static void Beat(GameObject at)
        {
            int b = Mathf.FloorToInt(_flapT - 0.25f);
            if (b != _beat) { _beat = b; FlapSnd(at); }
        }

        static void Commands()
        {
            if (_muteHold)
            {
                if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) { _holdProg[0] = _holdProg[1] = 0f; _holdWas[0] = _holdWas[1] = false; return; }
                _muteHold = false;
            }
            for (int k = 0; k < 2; k++)
            {
                var it = _hold[k];
                if (it == null) continue;
                it.HoverText = k == 0 ? Lang.T("Gufo: esplora", "Owl: explore") : Lang.T("Gufo: manda via", "Owl: send away");
                it.HoldText = k == 0 ? Lang.T("Guardo con i suoi occhi…", "Looking through its eyes…") : Lang.T("Lo mando via…", "Sending it away…");
                bool active = it.m_IsHoldActive;
                bool done = false;
                if (active) _holdProg[k] = it.NormalizedProgress;
                else if (_holdWas[k] && _holdProg[k] >= 0.97f) done = true;
                if (!active && !_holdWas[k]) _holdProg[k] = 0f;
                _holdWas[k] = active;
                if (done)
                {
                    _holdProg[k] = 0f;
                    if (k == 0) Arm(); else Dismiss();
                }
            }
        }

        static void Bird(float dt)
        {
            if (_root == null) { _state = St.Away; return; }
            var rt = _root.transform;
            var player = GameManager.GetPlayerTransform();
            switch (_state)
            {
                case St.Arriving:
                {
                    _t += dt;
                    float u = Mathf.Clamp01(_t / _dur);
                    float e = 1f - (1f - u) * (1f - u);                       // fast first, slow at the end
                    var p = Vector3.Lerp(_from, _to, e);
                    p.y = Mathf.Lerp(_from.y, _to.y, Mathf.SmoothStep(0f, 1f, u)) + Mathf.Sin(u * Mathf.PI) * 0.6f;
                    var dir = Flat(_to - _from);
                    if (dir.sqrMagnitude > 1e-4f) _bodyYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    float flare = Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f);     // rears up to brake before touching down
                    float lean = Mathf.Lerp(62f, -12f, flare);
                    rt.position = p;
                    rt.rotation = Quaternion.Euler(lean, _bodyYaw, 0f);
                    _head.localRotation = Quaternion.Euler(-lean * 0.8f, 0f, 0f);    // the head stays level
                    bool braking = u >= 0.72f, gliding = u >= 0.46f && !braking;
                    float wantAmp = gliding ? 0f : braking ? 48f : 34f;
                    _amp = Mathf.MoveTowards(_amp, wantAmp, (gliding ? 110f : 260f) * dt);
                    if (braking && !_burst) { _burst = true; Burst(_root); _flapT = Mathf.Floor(_flapT) + 0.2f; }
                    if (!gliding)
                    {
                        // the braking beats start fast and slow down as it settles
                        _flapT += dt * FlapRate * (braking ? Mathf.Lerp(2.1f, 1.35f, (u - 0.72f) / 0.28f) : 1f);
                        Beat(_root);
                    }
                    else _flapT = Mathf.MoveTowards(_flapT, Mathf.Floor(_flapT) + 0.25f, dt * 0.8f);      // wings held just above level
                    Wings(_flapT, _amp, lean, gliding ? 5f : 8f);
                    if (u >= 1f) { _state = St.Turning; _t = 0f; _turnFrom = _bodyYaw; }
                    break;
                }
                case St.Turning:
                {
                    // settles upright, closes its wings and turns round to face the player
                    _t += dt;
                    float u = Mathf.Clamp01(_t / 0.7f);
                    var to = Flat(player.position - rt.position);
                    float want = to.sqrMagnitude > 1e-4f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : _turnFrom;
                    _bodyYaw = Mathf.LerpAngle(_turnFrom, want, Mathf.SmoothStep(0f, 1f, u));
                    rt.position = _to;
                    rt.rotation = Quaternion.Euler(Mathf.Lerp(-12f, 0f, u), _bodyYaw, 0f);
                    _fold = Mathf.SmoothStep(0f, 1f, u);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.identity, u);
                    Wings(0f, 0f, 0f, 10f);
                    if (u >= 1f) { _state = St.Perched; _idle = 0f; _headRoll = 0f; _gYaw = _gPitch = _gRoll = 0f; _glanceT = 1.5f; _ruffleT = 2.5f; _hootT = 0.5f; _turnFrom = _bodyYaw = want; _headYaw = 0f; _headPitch = 0f; Info = "posato davanti a te"; }
                    break;
                }
                case St.Perched:
                {
                    _idle += dt;
                    _hootT -= dt;
                    if (_hootT <= 0f) { Hoot(); _hootT = UnityEngine.Random.Range(HootMin, HootMax); _focus = 0.35f; }
                    // a call that the game would repeat for ever is faded out
                    if (_hootSnd != 0) { _hootStop -= dt; if (_hootStop <= 0f) HootOff(700); }
                    // every now and then it ruffles: the wings loosen, the body shakes and swells
                    _ruffleT -= dt;
                    if (_ruffleT <= 0f) { _ruffle = 0.9f; _ruffleT = UnityEngine.Random.Range(9f, 20f); }
                    float rk = 0f;
                    if (_ruffle > 0f) { _ruffle -= dt; rk = Mathf.Sin(Mathf.Clamp01(1f - _ruffle / 0.9f) * Mathf.PI); }
                    _fold = 1f - 0.17f * rk;
                    Wings(0f, 0f, 0f, 0f);
                    // it breathes, and shifts its weight a little
                    float br = Mathf.Sin(_idle * 2.0f);
                    rt.localScale = Vector3.one;            // no swelling for breath: the whole bird grew and it looked wrong
                    rt.rotation = Quaternion.Euler(Mathf.Sin(_idle * 0.43f) * 1.3f, _bodyYaw, Mathf.Sin(_idle * 0.31f) * 1.8f + Mathf.Sin(_idle * 40f) * 2.6f * rk);
                    // the head follows the player's eyes; the body does not turn
                    Vector3 eyes = player.position + Vector3.up * 1.6f;
                    try { var c = GameManager.GetMainCamera(); if (c != null) eyes = c.transform.position; } catch { }
                    var to = eyes - _head.position;
                    var flat = Flat(to);
                    float wantYaw = flat.sqrMagnitude > 1e-4f ? Mathf.DeltaAngle(_bodyYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) : 0f;
                    // at the very back it does not flip from one side to the other at every step
                    if (Mathf.Abs(wantYaw) > HeadTurn) wantYaw = Mathf.Sign(Mathf.Abs(_headYaw) > 20f ? _headYaw : wantYaw) * HeadTurn;
                    float wantPitch = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg;
                    // an owl's head is never quite still: it tilts, it checks something to one side, it comes back
                    _glanceT -= dt;
                    if (_glanceT <= 0f)
                    {
                        if (UnityEngine.Random.value < 0.28f)
                        {
                            _gYaw = UnityEngine.Random.Range(35f, 85f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                            _gPitch = UnityEngine.Random.Range(-10f, 8f); _gRoll = UnityEngine.Random.Range(-6f, 6f);
                            _glanceT = UnityEngine.Random.Range(0.8f, 1.7f);
                        }
                        else
                        {
                            _gYaw = UnityEngine.Random.Range(-7f, 7f); _gPitch = UnityEngine.Random.Range(-4f, 4f);
                            _gRoll = UnityEngine.Random.value < 0.45f ? UnityEngine.Random.Range(12f, 24f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f) : UnityEngine.Random.Range(-4f, 4f);
                            _glanceT = UnityEngine.Random.Range(1.4f, 4.2f);
                        }
                        _focus = 0.35f;
                    }
                    wantYaw = Mathf.Clamp(wantYaw + _gYaw, -HeadTurn, HeadTurn);
                    wantPitch = Mathf.Clamp(wantPitch + _gPitch, -45f, 30f);
                    _headYaw = Mathf.MoveTowards(_headYaw, wantYaw, 280f * dt);
                    _headPitch = Mathf.MoveTowards(_headPitch, wantPitch, 130f * dt);
                    _headRoll = Mathf.MoveTowards(_headRoll, _gRoll, 110f * dt);
                    _head.localRotation = Quaternion.Euler(_headPitch, _headYaw, _headRoll);
                    // the living eye blinks; the lens tightens when it looks at something new
                    _blinkT -= dt;
                    if (_blinkT <= 0f) { _blink = 0.13f; _blinkT = UnityEngine.Random.Range(2.2f, 6.5f); }
                    if (_blink > 0f) _blink -= dt;
                    if (_lid != null) _lid.gameObject.SetActive(_blink > 0f);
                    if (_focus > 0f) _focus -= dt;
                    if (_lens != null) { float k = 1f - 0.4f * Mathf.Sin(Mathf.Clamp01(_focus / 0.35f) * Mathf.PI); _lens.localScale = new Vector3(0.026f * k, 0.026f * k, 0.014f); }
                    Commands();
                    // left behind: it flies to the player again
                    if (_state == St.Perched && (player.position - rt.position).magnitude > 30f) { Arrive(rt.position + Vector3.up * 0.3f); Info = "ti raggiunge"; }
                    break;
                }
                case St.Leaving:
                {
                    _t += dt;
                    _fold = Mathf.MoveTowards(_fold, 0f, dt / 0.3f);
                    float speed = Mathf.Lerp(2f, 11f, Mathf.Clamp01(_t / 1.2f));
                    rt.position += _leaveDir * speed * dt;
                    _bodyYaw = Mathf.LerpAngle(_bodyYaw, Mathf.Atan2(_leaveDir.x, _leaveDir.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-6f * dt));
                    float lean = Mathf.Lerp(0f, 55f, Mathf.Clamp01(_t / 0.8f));
                    rt.rotation = Quaternion.Euler(lean, _bodyYaw, 0f);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(-lean * 0.8f, 0f, 0f), 1f - Mathf.Exp(-8f * dt));
                    if (!_burst) { _burst = true; Burst(_root); }
                    bool rest = _t > 3.2f && Mathf.Repeat(_t - 3.2f, 2.4f) > 1.5f;        // far away it glides between beats
                    _amp = Mathf.MoveTowards(_amp, rest ? 0f : Mathf.Lerp(50f, 36f, Mathf.Clamp01(_t / 2.2f)), (rest ? 110f : 300f) * dt);
                    if (!rest)
                    {
                        _flapT += dt * FlapRate * Mathf.Lerp(2.1f, 1f, Mathf.Clamp01((_t - 0.6f) / 2.0f));
                        Beat(_root);
                    }
                    Wings(_flapT, _amp, lean);
                    rt.localScale = Vector3.one;
                    if (_t > 6f) { Remove(); Info = "andato via"; }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ the flight of the view

        public static void Arm()
        {
            if (!Perched) { Info = "prima chiama il gufo e aspetta che si posi"; Say(Lang.T("Il gufo deve essere posato davanti a te.", "The owl must be perched in front of you.")); return; }
            Armed = true; Info = "pronto: parte alla chiusura del menu";
        }

        static bool MenuOpen()
        {
            try { var p = InterfaceManager.GetPanel<Panel_PauseMenu>(); return p != null && p.IsEnabled(); } catch { return false; }
        }

        static void Begin()
        {
            Armed = false;
            try
            {
                var pm = GameManager.GetPlayerManagerComponent();
                if (!Perched) { Info = "il gufo non è posato"; return; }
                if (pm.GetControlMode() != PlayerControlMode.Normal) { Info = "non adesso: il personaggio è impegnato (" + pm.GetControlMode() + ")"; Say(Lang.T("Il gufo non parte: sei impegnato in altro.", "The owl will not fly: you are busy with something else.")); return; }
                if (Sled.Riding) { Info = "non alla guida della slitta"; Say(Lang.T("Il gufo non parte mentre guidi la slitta.", "The owl will not fly while you drive the sled.")); return; }
                var main = GameManager.GetMainCamera();
                _fps = GameManager.GetVpFPSCamera();
                if (main == null || _fps == null) { Info = "telecamera del gioco non trovata"; return; }
                _cam = main.transform;
                _homeLocalPos = _cam.localPosition; _homeLocalRot = _cam.localRotation;
                _pos = _root.transform.position + Vector3.up * 0.9f;       // takes off from where the owl stands
                _yaw = _cam.eulerAngles.y; _pitch = -12f;
                _speed = 0f; _held = 0f; _viewFlap = 0f; _viewBeat = -1;
                pm.SetControlMode(PlayerControlMode.Locked);
                _fps.enabled = false;
                try { _weaponCam = GameManager.GetWeaponCamera(); if (_weaponCam != null) { _weaponCamWasOn = _weaponCam.enabled; _weaponCam.enabled = false; } } catch { _weaponCam = null; }
                _root.SetActive(false);                                    // you are behind its eyes now
                Flying = true;
                Info = "in volo";
                Say(Lang.T("Voli con gli occhi del gufo. Tieni premuto il tasto del mouse per tornare.", "You fly with the owl's eyes. Hold the mouse button to come back."));
            }
            catch (Exception ex) { Info = "errore alla partenza: " + ex.Message; _log?.Warning("gufo: " + ex); End(null); }
        }

        public static void End(string why)
        {
            bool was = Flying;
            Flying = false; Armed = false;
            try { if (_cam != null) { _cam.localPosition = _homeLocalPos; _cam.localRotation = _homeLocalRot; } } catch { }
            try { if (_fps != null) _fps.enabled = true; } catch { }
            try { if (_weaponCam != null) _weaponCam.enabled = _weaponCamWasOn; } catch { }
            _weaponCam = null;
            try
            {
                var pm = GameManager.GetPlayerManagerComponent();
                if (was && pm != null && pm.GetControlMode() == PlayerControlMode.Locked) pm.SetControlMode(PlayerControlMode.Normal);
            }
            catch { }
            _fps = null; _cam = null;
            if (was)
            {
                Info = "tornato: " + (why ?? "fine"); _muteHold = true;
                if (why != null) Say(why);
                // the owl stays out where it was flying and is gone: the player calls it again when wanted
                Remove();
                Info = "andato via dopo il volo: richiamalo quando vuoi";
            }
        }

        static float GroundUnder(Vector3 p)
        {
            try
            {
                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out hit, 400f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
            }
            catch { }
            return float.NegativeInfinity;
        }

        public static void OnUpdate(bool inGame)
        {
            if (inGame) RunTick();
            if (!inGame) { if (Flying) End(null); Armed = false; _callIn = -1f; if (_root == null) _state = St.Away; return; }
            if (_root == null && _state != St.Away) { _state = St.Away; Info = "rimasto nell'altro luogo"; }     // a new place was loaded
            if (Pending)
            {
                // real seconds from the call; while the menu is still open a few are always kept for after it closes
                bool held = MenuOpen() || Time.timeScale < 0.01f || Flying;
                _callIn -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (held && _callIn < CallDelayAfterMenu) _callIn = MenuOpen() ? CallDelayAfterMenu : Mathf.Max(_callIn, 0.3f);
                if (_callIn <= 0f) { _callIn = -1f; ComeNow(); }
                else Info = "arriva tra " + Mathf.CeilToInt(_callIn) + " secondi";
            }
            if (Armed && !Flying && !MenuOpen() && Time.timeScale > 0.01f) Begin();
            if (!Flying)
            {
                if (_state != St.Away && Time.timeScale > 0.01f)
                {
                    try { Bird(Mathf.Min(Time.deltaTime, 0.05f)); }
                    catch (Exception ex) { _log?.Warning("gufo: " + ex); Remove(); }
                }
                return;
            }
            try
            {
                var pm = GameManager.GetPlayerManagerComponent();
                if (pm.GetControlMode() != PlayerControlMode.Locked) { End(Lang.T("Qualcosa è successo al personaggio: torni a terra.", "Something happened to your survivor: you are back on the ground.")); return; }
                if (MenuOpen()) return;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (Time.timeScale < 0.01f) return;

                // look
                float mx = 0f, my = 0f;
                try { mx = Input.GetAxis("Mouse X"); my = Input.GetAxis("Mouse Y"); } catch { }
                float sens = 2.2f;
                _yaw += mx * sens;
                _pitch = Mathf.Clamp(_pitch - my * sens, -80f, 80f);
                var rot = Quaternion.Euler(_pitch, _yaw, 0f);

                // fly where it looks
                bool fwd = Input.GetKey(KeyCode.W), brake = Input.GetKey(KeyCode.S), shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                float want = brake ? 0f : fwd ? (shift ? Dash : Fast) : Cruise;
                _speed = Mathf.MoveTowards(_speed, want, (want > _speed ? 9f : 14f) * dt);
                float side = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                var step = rot * Vector3.forward * _speed * dt + rot * Vector3.right * side * SideSpeed * dt;

                // not through rock and trunks
                if (step.sqrMagnitude > 1e-8f)
                {
                    RaycastHit hit;
                    if (Physics.SphereCast(_pos, 0.35f, step.normalized, out hit, step.magnitude + 0.4f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        step = Vector3.ProjectOnPlane(step, hit.normal) * 0.6f;
                        _speed = Mathf.Min(_speed, Cruise);
                    }
                }
                var next = _pos + step;
                float g = GroundUnder(next);
                if (!float.IsNegativeInfinity(g) && next.y < g + MinHeight) next.y = g + MinHeight;
                _pos = next;                // no limit of distance: asked by the player

                if (_speed > 1f && !brake)
                {
                    _viewFlap += dt * FlapRate * Mathf.Lerp(0.75f, 1.3f, Mathf.InverseLerp(Cruise, Dash, _speed));
                    int vb = Mathf.FloorToInt(_viewFlap);
                    if (vb != _viewBeat) { _viewBeat = vb; FlapSnd(_cam.gameObject); }
                }

                // back to the survivor: the mouse button held
                if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) { _held += dt; if (_held >= HoldToReturn) { End(Lang.T("Sei tornato al personaggio.", "You are back with your survivor.")); return; } }
                else _held = 0f;
            }
            catch (Exception ex) { _log?.Warning("gufo, volo: " + ex); End(Lang.T("Il volo si è interrotto.", "The flight was cut short.")); }
        }

        // after everything the game does to its camera in the frame
        public static void OnLateUpdate()
        {
            if (!Flying || _cam == null) return;
            try
            {
                _cam.position = _pos;
                _cam.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
            catch (Exception ex) { _log?.Warning("gufo, visuale: " + ex.Message); End(Lang.T("Il volo si è interrotto.", "The flight was cut short.")); }
        }

        public static Dictionary<string, object> Status() => new Dictionary<string, object>
        {
            ["present"] = Present, ["pending"] = Pending, ["call_in"] = _callIn, ["state"] = _state.ToString(), ["flying"] = Flying, ["armed"] = Armed, ["info"] = Info, ["sound"] = SoundInfo, ["flap_sound"] = FlapSound, ["flap_rate"] = FlapRate, ["burst_sound"] = BurstSound, ["bank"] = BankInfo, ["flap_flying"] = FlapFlying, ["flap_copies"] = FlapCopies, ["flap_gap"] = FlapGap, ["flap_reach"] = FlapReach, ["hoot_sound"] = HootSound, ["hoot_tod"] = HootTimeOfDay, ["hoot_cut"] = HootCut, ["hoot"] = HootInfo, ["hoot_min"] = HootMin, ["hoot_max"] = HootMax, ["hoot_in"] = _hootT, ["indoors"] = Indoors(),
        };
    }
}
