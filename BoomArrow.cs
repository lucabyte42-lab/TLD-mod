// The explosive arrow. It is built from the recipe of Luca's notebook: a simple arrow with a flare tied under the head.
// The game keeps it as one of its own simple arrows (so it saves it, stacks it and puts it on the bow by itself); this
// mod counts, save by save, how many of the simple arrows in the backpack carry a charge. Shot from the bow, the next
// simple arrow goes off if a charge is left, where it first touches something: every animal within the blast dies, the
// arrow is gone. Charges follow the arrows: when the backpack holds fewer simple arrows than charges, the extra ones are lost.
// The survivor is not hurt by the blast.

using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace SlittaDiLuca
{
    public static class BoomArrow
    {
        public static bool On = true;
        public static float Radius = 6f;            // metres: what is inside dies
        public static float Scare = 45f;            // metres: what is inside this runs
        public static float StickLen = 0.15f, StickWide = 0.03f, Back = 0.05f, Under = 0.022f;
        public static float FlashPower = 9f, FlashRange = 30f;
        public static string Name = "Freccia esplosiva";
        public static string Info = "";
        public static int Blasts;

        // ---- how many of the simple arrows in the backpack are explosive (one number a save) ----
        public const string ArrowItem = "GEAR_Arrow";

        /// <summary>A simple arrow (not a hardened or manufactured one, not a shaft or a head): the game names its copies GEAR_Arrow(Clone).</summary>
        public static bool IsArrowName(string n) => n != null && (n == ArrowItem || n.StartsWith(ArrowItem + "(") || n.StartsWith(ArrowItem + " "));
        public static int Charges;
        static float _countAt;
        static string ChargesFile => Slot.File("frecce");

        public static void Reload()
        {
            Charges = 0; _live.Clear(); _todo.Clear();
            try { var f = ChargesFile; if (f != null && File.Exists(f) && int.TryParse(File.ReadAllText(f).Trim(), out int n)) Charges = Math.Max(0, n); } catch { }
        }

        static void SaveCharges()
        {
            try { var f = ChargesFile; if (f != null) File.WriteAllText(f, Charges.ToString()); } catch { }
        }

        /// <summary>Explosive arrows were just built.</summary>
        public static void AddCharges(int n)
        {
            if (n <= 0) return;
            Charges += n;
            SaveCharges();
        }

        /// <summary>Simple arrows in the backpack, all stacks together.</summary>
        public static int ArrowsInBackpack()
        {
            int n = 0;
            var list = GameManager.GetInventoryComponent().m_Items;
            for (int i = 0; i < list.Count; i++)
            {
                var gi = list[i] == null ? null : list[i].m_GearItem;
                if (gi == null || !IsArrowName(gi.name)) continue;
                n += gi.m_StackableItem != null ? Math.Max(1, gi.m_StackableItem.m_Units) : 1;
            }
            return n;
        }

        // charges never outnumber the simple arrows of the backpack (not while the bow is in hand: the nocked arrow is out of it)
        static void Count()
        {
            if (Charges <= 0 || Time.unscaledTime - _countAt < 2f) return;
            _countAt = Time.unscaledTime;
            try
            {
                var hands = GameManager.GetPlayerManagerComponent().m_ItemInHands;
                if (hands != null && hands.m_BowItem != null) return;
                int have = ArrowsInBackpack();
                if (have < Charges) { Charges = have; SaveCharges(); }
            }
            catch { }
        }

        static readonly HashSet<IntPtr> _live = new HashSet<IntPtr>();       // arrows in the air, shot from the bow
        static readonly Material[] _mat = new Material[6];

        public static bool Is(Component c)
        {
            try { return On && c != null && IsArrowName(c.gameObject.name); } catch { return false; }
        }

        static Material Mat(int k, Color c)
        {
            if (_mat[k] == null)
            {
                _mat[k] = DogSparks.Bright(1);
                try
                {
                    var tx = new Texture2D(1, 1);
                    tx.SetPixel(0, 0, c); tx.Apply();
                    _mat[k].mainTexture = tx;
                }
                catch { }
                try { _mat[k].color = c; } catch { }
                try { _mat[k].SetColor("_Color", c); } catch { }
            }
            return _mat[k];
        }

        static GameObject Tube(Transform parent, string name, Vector3 at, float len, float wide, Material m, int layer)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            try { var col = g.GetComponent<Collider>(); if (col != null) UnityEngine.Object.DestroyImmediate(col); } catch { }
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);          // a cylinder stands along Y: lay it along the arrow
            var ls = parent.lossyScale;
            g.transform.localScale = new Vector3(wide / Mathf.Max(0.01f, Mathf.Abs(ls.x)), len * 0.5f / Mathf.Max(0.01f, Mathf.Abs(ls.z)), wide / Mathf.Max(0.01f, Mathf.Abs(ls.y)));
            g.layer = layer;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        // ---- the stick is the game's flare: its shape and materials are taken once from a flare made for the purpose ----
        public static string Model = "GEAR_FlareA";
        public static float FlareLen = 0.19f;
        static GameObject _model; static bool _modelTried; static Vector3 _mCentre, _mAxis; static float _mLen;
        static readonly List<ArrowItem> _todo = new List<ArrowItem>();

        static void MakeModel()
        {
            _modelTried = true;
            GameObject src = null;
            try
            {
                var gi = GearItem.InstantiateGearItem(Model);
                if (gi == null) { Info = "bengala: il gioco non lo dà"; return; }
                src = gi.gameObject;
                src.transform.position = Vector3.zero; src.transform.rotation = Quaternion.identity;
                var holder = new GameObject("Candelotto, modello");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                bool has = false; Vector3 lo = Vector3.zero, hi = Vector3.zero; int parts = 0;
                foreach (var mf in src.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled) continue;
                    if (System.Text.RegularExpressions.Regex.IsMatch(mf.gameObject.name, "LOD[1-9]|Shadow|FX|Flame|Smoke", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
                    var g = new GameObject("Candelotto, pezzo");
                    g.transform.SetParent(holder.transform, false);
                    g.transform.localPosition = mf.transform.position; g.transform.localRotation = mf.transform.rotation; g.transform.localScale = mf.transform.lossyScale;
                    g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    var r = g.AddComponent<MeshRenderer>();
                    r.sharedMaterials = mr.sharedMaterials;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var b = mf.sharedMesh.bounds;
                    for (int ix = -1; ix <= 1; ix += 2) for (int iy = -1; iy <= 1; iy += 2) for (int iz = -1; iz <= 1; iz += 2)
                    {
                        var w = mf.transform.TransformPoint(b.center + new Vector3(b.extents.x * ix, b.extents.y * iy, b.extents.z * iz));
                        if (!has) { lo = hi = w; has = true; } else { lo = Vector3.Min(lo, w); hi = Vector3.Max(hi, w); }
                    }
                    parts++;
                }
                if (!has) { UnityEngine.Object.Destroy(holder); Info = "bengala: nessuna forma"; return; }
                var size = hi - lo;
                _mCentre = (hi + lo) * 0.5f;
                _mAxis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
                _mLen = Mathf.Max(0.01f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
                _model = holder;
                Info = "bengala: " + parts + " pezzi, lungo " + _mLen.ToString("0.00");
            }
            catch (Exception e) { Info = "bengala: " + e.Message; }
            finally { try { if (src != null) GearManager.DestroyGearObject(src); } catch { try { UnityEngine.Object.Destroy(src); } catch { } } }
        }

        /// <summary>An arrow was made by the game: it is dressed at the next step, not in the middle of the game's own work.</summary>
        public static void Later(ArrowItem a) { }       // only the arrow that leaves the bow with a charge gets its stick

        /// <summary>Tie the stick under the head of a simple arrow.</summary>
        public static void Dress(ArrowItem a)
        {
            try
            {
                if (!Is(a)) return;
                if (!_modelTried) MakeModel();
                var root = a.transform;
                if (root.Find("Candelotto") != null) return;
                // where the head is: the arrow's own origin is its head, the shaft runs back from it (seen in the game:
                // measured from the other end, the stick sat on the feathers)
                float tip = 0f, tail = 0f; bool has = false;
                foreach (var mf in a.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var b = mf.sharedMesh.bounds;
                    for (int ix = -1; ix <= 1; ix += 2) for (int iy = -1; iy <= 1; iy += 2) for (int iz = -1; iz <= 1; iz += 2)
                    {
                        var w = mf.transform.TransformPoint(b.center + new Vector3(b.extents.x * ix, b.extents.y * iy, b.extents.z * iz));
                        float z = root.InverseTransformPoint(w).z;
                        if (!has) { tip = tail = z; has = true; } else { tip = Mathf.Max(tip, z); tail = Mathf.Min(tail, z); }
                    }
                }
                if (!has || tip - tail < 0.2f) { tip = 0.4f; tail = -0.4f; }
                int layer = a.gameObject.layer;
                try { if (a.m_ArrowMesh != null) layer = a.m_ArrowMesh.layer; } catch { }
                if (_model != null)
                {
                    float k = FlareLen / _mLen;
                    var f = UnityEngine.Object.Instantiate(_model, root, false);
                    f.name = "Candelotto";
                    var rot = Quaternion.FromToRotation(_mAxis, Vector3.forward);
                    f.transform.localRotation = rot;
                    f.transform.localScale = new Vector3(k, k, k);
                    f.transform.localPosition = new Vector3(0f, -Under, tail + Back + FlareLen * 0.5f) - rot * (_mCentre * k);
                    foreach (var t in f.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                    f.SetActive(true);
                    Info = "bengala su " + a.gameObject.name + ", punta a " + tip.ToString("0.00") + " coda a " + tail.ToString("0.00");
                    return;
                }
                float mid = tail + Back + StickLen * 0.5f;
                var stick = Tube(root, "Candelotto", new Vector3(0f, -Under, mid), StickLen, StickWide, Mat(0, new Color(0.62f, 0.09f, 0.07f)), layer);
                Tube(stick.transform.parent, "Candelotto, fascia 1", new Vector3(0f, -Under * 0.6f, mid + StickLen * 0.28f), 0.014f, StickWide * 1.25f, Mat(1, new Color(0.55f, 0.47f, 0.33f)), layer);
                Tube(stick.transform.parent, "Candelotto, fascia 2", new Vector3(0f, -Under * 0.6f, mid - StickLen * 0.28f), 0.014f, StickWide * 1.25f, Mat(1, new Color(0.55f, 0.47f, 0.33f)), layer);
                Tube(stick.transform.parent, "Candelotto, miccia", new Vector3(0f, -Under, mid + StickLen * 0.5f + 0.02f), 0.045f, 0.006f, Mat(2, new Color(0.08f, 0.07f, 0.06f)), layer);
                Info = "candelotto su " + a.gameObject.name + ", punta a " + tip.ToString("0.00") + " coda a " + tail.ToString("0.00");
            }
            catch (Exception e) { Info = "candelotto: " + e.Message; }
        }

        public static void Shot(ArrowItem a)
        {
            try
            {
                if (!Is(a) || Charges <= 0) return;
                Charges--;
                SaveCharges();
                Dress(a);
                _live.Add(a.Pointer);
            }
            catch { }
        }

        /// <summary>The arrow touched something. True when it went off (the game's own handling is then skipped).</summary>
        public static bool Hit(ArrowItem a, Vector3 at)
        {
            try
            {
                if (a == null || !_live.Remove(a.Pointer)) return false;
                if (!Is(a)) return false;
                Explode(at);
                try { GearManager.DestroyGearObject(a.gameObject); } catch { try { UnityEngine.Object.Destroy(a.gameObject); } catch { } }
                return true;
            }
            catch (Exception e) { Info = "scoppio: " + e.Message; return false; }
        }

        // ---- the blast: something to see, something to hear, and what it does ----
        class Puff { public GameObject Go; public Vector3 Vel; public float Age, Life, From, To; public bool Smoke; }
        static readonly List<Puff> _puffs = new List<Puff>();
        static GameObject _flash; static Light _light; static float _flashAge = 9f;
        static readonly System.Random _rnd = new System.Random();
        static float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

        // ---- the bang and the burst are the game's own: those of its noisemaker, taken once from one made for the purpose ----
        public static bool GameFx = true;
        public static string Bang = "";
        static GameObject _fx; static bool _fxTried; static string _fxInfo = "";
        static readonly List<GameObject> _bursts = new List<GameObject>(); static readonly List<float> _burstAge = new List<float>();

        static void MakeFx()
        {
            _fxTried = true;
            GameObject src = null;
            try
            {
                var gi = GearItem.InstantiateGearItem("GEAR_NoiseMaker");
                if (gi == null) { _fxInfo = "petardo: il gioco non lo dà"; return; }
                src = gi.gameObject;
                var nm = src.GetComponentInChildren<NoiseMakerItem>(true);
                if (nm == null) { _fxInfo = "petardo: senza la sua parte"; return; }
                try { Bang = nm.m_DetonateAudio ?? ""; } catch { }
                GameObject fx = null;
                try { var ef = nm.m_Effects; if (ef != null && ef.m_DetonateFX != null) fx = ef.m_DetonateFX.gameObject; } catch { }
                if (fx != null)
                {
                    _fx = UnityEngine.Object.Instantiate(fx);
                    _fx.name = "Scoppio, modello";
                    _fx.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(_fx);
                }
                _fxInfo = "petardo: suono «" + Bang + "», effetto " + (_fx != null ? fx.name : "assente");
            }
            catch (Exception e) { _fxInfo = "petardo: " + e.Message; }
            finally { try { if (src != null) GearManager.DestroyGearObject(src); } catch { try { UnityEngine.Object.Destroy(src); } catch { } } }
        }

        // true when the game's own burst and bang went off
        static bool GameBlast(Vector3 at, out bool heard)
        {
            heard = false;
            bool seen = false;
            if (!GameFx) return false;
            try
            {
                var g = new GameObject("Scoppio");
                g.transform.position = at + Vector3.up * 0.15f;
                if (_fx != null)
                {
                    var f = UnityEngine.Object.Instantiate(_fx, g.transform, false);
                    f.transform.localPosition = Vector3.zero;
                    f.SetActive(true);
                    foreach (var ps in f.GetComponentsInChildren<ParticleSystem>(true)) { try { ps.gameObject.SetActive(true); ps.Clear(true); ps.Play(true); } catch { } }
                    seen = true;
                }
                if (!string.IsNullOrEmpty(Bang))
                {
                    uint id = 0;
                    try { id = GameAudioManager.PlaySoundWithPositionTracking(Bang, g, null, default); } catch { }
                    if (id == 0) { try { id = GameAudioManager.PlaySound(Bang, g); } catch { } }
                    heard = id != 0;
                }
                _bursts.Add(g); _burstAge.Add(0f);
                try
                {
                    RaycastHit h;
                    if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out h, 2.5f)) NoiseMakerEffects.LeaveScorchMark(h);
                }
                catch { }
            }
            catch (Exception e) { _fxInfo = "petardo, scoppio: " + e.Message; }
            return seen;
        }

        public static void Explode(Vector3 at)
        {
            Blasts++;
            int dead = 0;
            try
            {
                var list = BaseAiManager.m_BaseAis;
                var hit = new List<BaseAi>();
                if (list != null)
                    for (int i = 0; i < list.Count; i++)
                    {
                        var ai = list[i];
                        if (ai == null || ai.gameObject == null || !ai.gameObject.activeInHierarchy) continue;
                        if (ai.GetAiMode() == AiMode.Dead) continue;
                        float d = (ai.transform.position - at).magnitude;
                        if (d <= Radius) hit.Add(ai);
                        else if (d <= Scare) { try { ai.SetAiMode(AiMode.Flee); } catch { } }
                    }
                foreach (var ai in hit) { try { Dog.Kill(ai, at); dead++; } catch { } }
            }
            catch (Exception e) { Info = "scoppio, animali: " + e.Message; }
            try
            {
                bool heard, seen = GameBlast(at, out heard);
                if (!heard) DogSparks.Wav("esplosione.wav");
                if (_flash == null)
                {
                    _flash = new GameObject("Scoppio, lampo");
                    _light = _flash.AddComponent<Light>();
                    _light.type = LightType.Point; _light.color = new Color(1f, 0.72f, 0.35f); _light.shadows = LightShadows.None;
                }
                _flash.transform.position = at + Vector3.up * 0.6f;
                _light.range = FlashRange; _light.intensity = FlashPower; _light.enabled = true; _flashAge = 0f;
                for (int i = 0; i < (seen ? 0 : 26); i++)
                {
                    bool smoke = i >= 9, core = i < 3;
                    var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    g.name = "Scoppio";
                    try { var col = g.GetComponent<Collider>(); if (col != null) UnityEngine.Object.DestroyImmediate(col); } catch { }
                    var r = g.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.sharedMaterial = core ? Mat(3, new Color(1f, 0.95f, 0.7f)) : !smoke ? Mat(4, new Color(1f, 0.5f, 0.1f)) : Mat(5, new Color(0.13f, 0.12f, 0.115f));
                    var dir = new Vector3(R(-1f, 1f), R(0.05f, 1f), R(-1f, 1f)).normalized;
                    g.transform.position = at + dir * R(0f, 0.4f);
                    _puffs.Add(new Puff
                    {
                        Go = g, Smoke = smoke,
                        Vel = smoke ? dir * R(1.2f, 4f) + Vector3.up * R(1f, 2.5f) : dir * R(3f, 9f),
                        Life = smoke ? R(1.6f, 3.2f) : core ? 0.22f : R(0.25f, 0.5f),
                        From = core ? 0.8f : smoke ? R(0.5f, 0.9f) : R(0.4f, 0.8f),
                        To = core ? 3.6f : smoke ? R(1.8f, 3.2f) : R(1.2f, 2.2f),
                    });
                }
            }
            catch (Exception e) { Info = "scoppio, effetti: " + e.Message; }
            Info = "scoppio n. " + Blasts + ": " + dead + (dead == 1 ? " animale" : " animali") + " entro " + Radius.ToString("0") + " m";
        }

        public static void OnUpdate(bool inGame)
        {
            float dt = Time.deltaTime;
            if (inGame) Count();
            if (inGame && !_modelTried) MakeModel();
            if (inGame && !_fxTried) MakeFx();
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                _burstAge[i] += dt;
                if (_bursts[i] == null || _burstAge[i] > 8f || !inGame) { if (_bursts[i] != null) UnityEngine.Object.Destroy(_bursts[i]); _bursts.RemoveAt(i); _burstAge.RemoveAt(i); }
            }
            if (inGame && _todo.Count > 0)
            {
                var todo = new List<ArrowItem>(_todo); _todo.Clear();
                foreach (var a in todo) { try { if (a != null && a.gameObject != null) Dress(a); } catch { } }
            }
            if (_light != null && _light.enabled)
            {
                _flashAge += dt;
                float k = 1f - _flashAge / 0.45f;
                if (k <= 0f) _light.enabled = false; else _light.intensity = FlashPower * k * k;
            }
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var p = _puffs[i];
                p.Age += dt;
                if (p.Go == null || p.Age >= p.Life || !inGame) { if (p.Go != null) UnityEngine.Object.Destroy(p.Go); _puffs.RemoveAt(i); continue; }
                float t = p.Age / p.Life;
                p.Vel *= Mathf.Exp(-dt * (p.Smoke ? 1.6f : 5f));
                if (p.Smoke) p.Vel += Vector3.up * 0.6f * dt;
                p.Go.transform.position += p.Vel * dt;
                float grow = Mathf.Lerp(p.From, p.To, 1f - (1f - t) * (1f - t));
                float fade = p.Smoke ? Mathf.Clamp01((1f - t) * 2.2f) : Mathf.Clamp01((1f - t) * 3f);      // no see-through here: it shrinks away
                float s = grow * fade;
                p.Go.transform.localScale = new Vector3(s, s, s);
            }
        }

        /// <summary>To try it: a blast some metres in front of the survivor.</summary>
        public static string Test(float ahead)
        {
            var cam = GameManager.GetMainCamera();
            if (cam == null) return "nessuna partita";
            var at = cam.transform.position + cam.transform.forward * ahead;
            RaycastHit h;
            if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out h, 30f)) at = h.point;
            Explode(at);
            return Info;
        }

        public static Dictionary<string, object> Status() => new Dictionary<string, object>
        {
            ["on"] = On, ["radius"] = Radius, ["scare"] = Scare, ["blasts"] = Blasts, ["in_flight"] = _live.Count, ["info"] = Info, ["game_fx"] = _fxInfo,
        };
    }

    [HarmonyPatch(typeof(ArrowItem), nameof(ArrowItem.Awake))]
    static class BoomArrow_Awake { static void Postfix(ArrowItem __instance) { BoomArrow.Later(__instance); } }

    [HarmonyPatch(typeof(ArrowItem), nameof(ArrowItem.Fire))]
    static class BoomArrow_Fire { static void Postfix(ArrowItem __instance) { BoomArrow.Shot(__instance); } }

    [HarmonyPatch(typeof(ArrowItem), nameof(ArrowItem.HandleCollisionWithObject))]
    static class BoomArrow_Collision
    {
        static bool Prefix(ArrowItem __instance, Vector3 collisionPoint) { return !BoomArrow.Hit(__instance, collisionPoint); }
    }

    // the simple arrows tell how many of them are explosive
    [HarmonyPatch(typeof(GearItem), nameof(GearItem.DisplayName), MethodType.Getter)]
    static class BoomArrow_Name
    {
        static void Postfix(GearItem __instance, ref string __result)
        {
            try { if (BoomArrow.On && BoomArrow.Charges > 0 && __instance != null && BoomArrow.IsArrowName(__instance.name)) __result = __result + Lang.T(" (esplosive: ", " (explosive: ") + BoomArrow.Charges + ")"; } catch { }
        }
    }
}
