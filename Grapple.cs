// The grapple: a hook thrown from below with a mountaineering rope tied to it. It is built from the recipe of Luca's notebook
// (a prybar bent into a hook, a mountaineering rope, scrap metal): the result is a prybar of the game that this mod knows by its
// instance number (one list a save) and calls "Rampino". No new kind of object for the game to save. The prybar's "use" button in the backpack takes it in hand (or puts it away); with it in hand, aim at a
// high spot of a rock and click to throw.
// If the hook finds, there or just beyond, ground flat enough to bite, it holds, and the rope lies down the rock to where the
// player stands and stays there until the player, up at the hook, takes hook and rope back; it is
// one of the game's own climbing ropes, climbed with the game's own climbing. If it finds nothing it falls back and is kept.
// A throw that holds costs the prybar and the mountaineering rope. One that does not hold costs nothing: the hook comes back. The ropes hung this way are remembered by this mod
// (UserData\Rampino.txt), region by region, and hung again every time the region is loaded.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppSuperSplines;
using Il2CppTLD.Interactions;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;

namespace SlittaDiLuca
{
    public static class Grapple
    {
        public static bool InHand;                   // the grapple is held ready to throw
        static GameObject _held;                     // what is seen of it, low on the right of the view
        public static float MaxHeight = 25f;         // how high the hook can be thrown
        public static float MaxReach = 30f;          // how far the ledge can be
        public const string RopeItem = "GEAR_Rope", HookItem = "GEAR_Prybar";     // the prybar weighs 1 kg
        public static Vector3 HeldPos = new Vector3(0.33f, -0.27f, 0.50f), HeldRot = new Vector3(0f, -105f, 38f);   // where it is held, in the view
        public static float HeldScale = 1f;
        static string _heldInfo = "";
        static float _heldAt;

        public static bool HasRope() { try { return FindRope() != null; } catch { return false; } }

        /// <summary>Any prybar: with a mountaineering rope in the backpack it becomes the grapple when it is taken in hand.</summary>
        public static bool IsPrybar(GearItem gi) { try { return gi != null && gi.name != null && gi.name.StartsWith(HookItem); } catch { return false; } }
        public static void RefreshHeld() { if (InHand) ShowHeld(true); }

        class Line
        {
            public string Scene;
            public List<Vector3> P = new List<Vector3>();   // the rope, from the hook down to its foot, lying on the rock
            public Vector3 A => P[0];
            public Vector3 B => P[P.Count - 1];
            public GameObject Go;
            public Rope Rope;
            public Spline Spline;
            public TimedHoldInteraction Low, High;
            public bool LowWas, HighWas;
            public float LowProg, HighProg;
            public float Cond = 1f, RopeCond = 1f;   // condition of the prybar and of the rope thrown: they come back as they went
            public TimedHoldInteraction Hook;        // at the hook itself: take prybar and rope back
            public bool HookWas, Gone;
            public float HookProg;
            public TimedHoldInteraction Foot;        // and at the loose end on the ground: a tug brings it all down
            public bool FootWas;
            public float FootProg;
        }

        static readonly List<Line> _lines = new List<Line>();
        static bool _loaded;
        static int _mask = ~0;
        static float _lastAction;
        static string _info = "", _sample = "no game rope seen";
        static MelonLogger.Instance _log;

        static string StateFile => Slot.File("rampino");

        // ---- which prybars of the backpack are grapples (instance numbers, kept with the save) ----
        public static void Reload()
        {
            if (InHand) { InHand = false; ShowHeld(false); }
            foreach (var l in _lines) { try { if (l.Go != null) UnityEngine.Object.Destroy(l.Go); } catch { } }
            _lines.Clear();
            _loaded = false;
        }

        public static void Init(MelonLogger.Instance log) { _log = log; }

        public static void Say(string msg)
        {
            try { HUDMessage.AddMessage(msg, false, false); } catch { }
            _log?.Msg(msg);
        }

        static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###}", v.x, v.y, v.z);

        static Vector3 PV(string s)
        {
            var p = s.Split(',');
            return new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
        }

        static void Load()
        {
            _loaded = true;
            try
            {
                var sf = StateFile;
                if (sf == null || !File.Exists(sf)) return;
                foreach (var raw in File.ReadAllLines(sf))
                {
                    var l = raw.Trim();
                    if (l.StartsWith("have=")) continue;      // from the first version, when the grapple was only a number
                    var p = l.Split('|');
                    if (p.Length < 3) continue;
                    var head = p[0].Split('#');
                    var line = new Line { Scene = head[0] };
                    if (head.Length > 1 && float.TryParse(head[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float cnd)) line.Cond = Mathf.Clamp(cnd, 0.01f, 1f);
                    if (head.Length > 2 && float.TryParse(head[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float rc)) line.RopeCond = Mathf.Clamp(rc, 0.01f, 1f);
                    for (int i = 1; i < p.Length; i++) line.P.Add(PV(p[i]));
                    _lines.Add(line);
                }
            }
            catch (Exception e) { _log?.Warning("grapple, read: " + e.Message); }
        }

        static void Save()
        {
            try
            {
                var o = new List<string>();
                foreach (var l in _lines)
                {
                    var row = l.Scene + "#" + l.Cond.ToString("0.###", CultureInfo.InvariantCulture) + "#" + l.RopeCond.ToString("0.###", CultureInfo.InvariantCulture);
                    foreach (var q in l.P) row += "|" + V(q);
                    o.Add(row);
                }
                var sf = StateFile;
                if (sf != null) File.WriteAllLines(sf, o);
            }
            catch (Exception e) { _log?.Warning("grapple, write: " + e.Message); }
        }

        static void Mask()
        {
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

        static bool Down(Vector3 at, float fromY, float toY, out RaycastHit hit)
        {
            return Physics.Raycast(new Vector3(at.x, fromY, at.z), Vector3.down, out hit, fromY - toY, _mask, QueryTriggerInteraction.Ignore);
        }

        static GearItem Find(string prefab, out int count)
        {
            GearItem first = null;
            count = 0;
            var list = GameManager.GetInventoryComponent().m_Items;
            for (int i = 0; i < list.Count; i++)
            {
                var gi = list[i] == null ? null : list[i].m_GearItem;
                if (gi == null || gi.name == null || !gi.name.StartsWith(prefab)) continue;
                count++;
                if (first == null) first = gi;
            }
            return first;
        }

        static GearItem FindRope() { int n; return Find(RopeItem, out n); }
        static GearItem FindHook() { int n; return Find(HookItem, out n); }

        /// <summary>Take the grapple in hand, or put it away. In hand it needs a prybar and a mountaineering rope in the backpack.</summary>
        public static void Hold(bool on) { Hold(on, null); }

        // "say": other words than the usual ones when it is taken in hand
        public static void Hold(bool on, string say)
        {
            if (on)
            {
                if (FindHook() == null) { Say(Lang.T("Per il rampino ti serve un piede di porco nello zaino.", "For the grapple you need a prybar in your backpack.")); return; }
                if (FindRope() == null) { Say(Lang.T("Per il rampino ti serve anche una corda da alpinismo nello zaino.", "For the grapple you also need a mountaineering rope in your backpack.")); return; }
                try { var pm = GameManager.GetPlayerManagerComponent(); if (pm.m_ItemInHands != null) pm.UnequipItemInHands(); } catch { }
                InHand = true;
                _heldAt = Time.unscaledTime;
                ShowHeld(true);
                Say(say ?? Lang.T("Hai legato la corda al centro del piede di porco: mira in alto e fai clic per lanciare il rampino (per riporlo, di nuovo dallo zaino o prendendo altro in mano).", "You tied the rope to the middle of the prybar: aim high and click to throw the grapple (to put it away, use the backpack again or take something else in hand)."));
            }
            else
            {
                if (!InHand) return;
                InHand = false;
                ShowHeld(false);
                Say(Lang.T("Hai riposto il rampino.", "You put the grapple away."));
            }
        }

        // the prybar itself, as the game draws it: its shapes and materials taken from the one in the backpack
        public static bool WorldTail;                // the rope hangs towards the ground of the world, not the bottom of the view
        public static void HeldVisible(bool on) { try { if (_held != null) _held.SetActive(on); } catch { } }

        public static bool HeldModel(Transform t)
        {
            var gi = FindHook();
            if (gi == null) return false;
            return Model(t, gi, "piede di porco in mano");
        }

        // Up on the rock the hook is the same prybar with the same turns of rope as in the hand. The one that was thrown is no
        // longer in the backpack, so its shapes are taken once from a prybar made for the purpose and kept aside.
        public static bool HungFlip;                 // the claw of the head the other way up
        public static float HungIn = 0.40f, HungUp = 0.035f;
        static GameObject _hungModel; static bool _hungTried;

        /// <summary>Hang again the ropes of this region, to see a change at once.</summary>
        public static void Rebuild()
        {
            if (Climbing()) return;
            foreach (var l in _lines) { try { if (l.Go != null) UnityEngine.Object.Destroy(l.Go); } catch { } l.Go = null; }
        }

        static GameObject HungModel()
        {
            if (_hungTried) return _hungModel;
            _hungTried = true;
            GameObject src = null;
            try
            {
                var gi = GearItem.InstantiateGearItem(HookItem);
                if (gi == null) return null;
                src = gi.gameObject;
                var holder = new GameObject("piede di porco, modello");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                if (Model(holder.transform, gi, "piede di porco del rampino")) _hungModel = holder; else UnityEngine.Object.Destroy(holder);
            }
            catch (Exception e) { _log?.Warning("hung grapple, model: " + e.Message); }
            finally { try { if (src != null) GearManager.DestroyGearObject(src); } catch { try { UnityEngine.Object.Destroy(src); } catch { } } }
            return _hungModel;
        }

        static bool Model(Transform t, GearItem gi, string pieceName)
        {
            var root = gi.transform;
            int n = 0;
            string info = "";
            foreach (var mf in gi.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                string nm = mf.name.ToUpperInvariant();
                if (nm.Contains("LOD1") || nm.Contains("LOD2") || nm.Contains("LOD3") || nm.Contains("SHADOW")) continue;
                var go = new GameObject(pieceName);
                go.transform.SetParent(t, false);
                go.transform.localPosition = root.InverseTransformPoint(mf.transform.position);
                go.transform.localRotation = Quaternion.Inverse(root.rotation) * mf.transform.rotation;
                var a = mf.transform.lossyScale; var b = root.lossyScale;
                go.transform.localScale = new Vector3(a.x / Mathf.Max(1e-4f, b.x), a.y / Mathf.Max(1e-4f, b.y), a.z / Mathf.Max(1e-4f, b.z));
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var bd = mf.sharedMesh.bounds;
                info += " [" + mf.name + " centre " + V(bd.center) + " size " + V(bd.size) + " position " + V(go.transform.localPosition) + " rotation " + V(go.transform.localRotation.eulerAngles) + " scale " + V(go.transform.localScale) + "]";
                n++;
            }
            if (pieceName.EndsWith("in mano")) { _heldInfo = n + " shapes from the prybar in the backpack:" + info; _log?.Msg("grapple in hand, " + _heldInfo); }
            return n > 0;
        }

        // where the turns begin along the prybar (head at +x) and the centre of its shank, measured on the game's own shape:
        // a flat bar, 74 mm wide along y (0 to 0.074) and 10 mm thick along z (-0.022 to -0.012)
        public static Vector3 CoilAt = new Vector3(0.10f, 0.037f, -0.017f);
        public static float CoilR = 0.044f, CoilThin = 0.013f, CoilTurns = 6f, RopeR = 0.0055f;
        public static float TailLen = 0.7f;          // how much rope hangs from the turns

        // the rope tied to the prybar: tight turns wound round the shank below the head, and the rest of it hanging down
        // out of the view. The prybar lies along its own x axis, the head at +x
        public static void Coil(Transform t) { Coil(t, true); }

        public static void Coil(Transform t, bool tail)
        {
            try
            {
                var ropeMat = Sled.KitMat(Color.white, "Rope_50m_Mesh.png", new Vector2(1f, 1f), Vector2.zero, new Color(0.62f, 0.24f, 0.20f));
                Vector3 W(Vector3 local) => t.TransformPoint(local);
                const int per = 14;
                float pitch = RopeR * 2.05f;                      // each turn against the one before
                int n = Mathf.RoundToInt(CoilTurns * per);
                Vector3 prev = Vector3.zero, first = Vector3.zero;
                for (int i = 0; i <= n; i++)
                {
                    float a = i * Mathf.PI * 2f / per;
                    var q = W(new Vector3(CoilAt.x + pitch * i / per, CoilAt.y + Mathf.Cos(a) * CoilR, CoilAt.z + Mathf.Sin(a) * CoilThin));
                    if (i == 0) first = q;
                    else Stick(t, "spira", prev + (prev - q) * 0.15f, q, RopeR, ropeMat);
                    prev = q;
                }
                // the rope leaves the lowest turn on the side the player sees best and hangs straight down, out of the bottom of the view
                var cam = t.parent;
                var down = cam != null && !WorldTail ? -cam.up : Vector3.down;
                var right = WorldTail ? Vector3.zero : (cam != null ? cam.right : Vector3.right);
                var from = first;
                if (cam != null && !WorldTail)
                {
                    float best = float.MaxValue;
                    for (int i = 0; i < per; i++)
                    {
                        float a = i * Mathf.PI * 2f / per;
                        var q = W(new Vector3(CoilAt.x + pitch * i / per, CoilAt.y + Mathf.Cos(a) * CoilR, CoilAt.z + Mathf.Sin(a) * CoilThin));
                        var c = cam.InverseTransformPoint(q);
                        float score = c.x + c.z * 0.5f;          // to the left, and towards the eye
                        if (score < best) { best = score; from = q; }
                    }
                }
                var start = from;
                for (int i = 1; i <= (tail ? 10 : 0); i++)
                {
                    float k = i / 10f;
                    var q = start + down * (TailLen * k) - right * (0.035f * Mathf.Sin(k * Mathf.PI * 0.5f));
                    Stick(t, "corda che pende", from + (from - q) * 0.1f, q, RopeR, ropeMat);
                    from = q;
                }
            }
            catch (Exception e) { _log?.Warning("grapple in hand, rope: " + e.Message); }
        }

        // the hook and a coil of rope, low on the right of the view. It does not move: no animation
        static void ShowHeld(bool on)
        {
            try
            {
                if (_held != null) { UnityEngine.Object.Destroy(_held); _held = null; }
                if (!on) return;
                var cam = GameManager.GetMainCamera();
                if (cam == null) return;
                _held = new GameObject("rampino in mano");
                _held.transform.SetParent(cam.transform, false);
                _held.transform.localPosition = HeldPos;
                _held.transform.localRotation = Quaternion.Euler(HeldRot);
                _held.transform.localScale = Vector3.one * HeldScale;
                try { if (HeldModel(_held.transform)) { Coil(_held.transform); return; } }
                catch (Exception ex) { _heldInfo = "error: " + ex.Message; }
                var ropeMat = Sled.KitMat(Color.white, "Rope_50m_Mesh.png", new Vector2(1f, 3f), Vector2.zero, new Color(0.55f, 0.20f, 0.18f));
                var iron = Sled.KitMat(new Color(0.8f, 0.8f, 0.8f), "PotBellyStove_PipeB_LOD0.png", new Vector2(1f, 0.2f), new Vector2(0f, 0.78f), new Color(0.25f, 0.25f, 0.27f));
                var t = _held.transform;
                Vector3 W(Vector3 local) => t.TransformPoint(local);
                Stick(t, "gambo", W(new Vector3(0, -0.16f, 0)), W(new Vector3(0, 0.14f, 0)), 0.010f, iron);
                foreach (var d in new[] { new Vector3(0.07f, -0.06f, 0f), new Vector3(-0.035f, -0.06f, 0.06f), new Vector3(-0.035f, -0.06f, -0.06f) })
                    Stick(t, "unghia", W(new Vector3(0, 0.14f, 0)), W(new Vector3(0, 0.14f, 0) + d), 0.008f, iron);
                for (int i = 0; i < 4; i++)      // the coil: a few turns of rope round the shank
                {
                    float y = -0.15f + i * 0.022f;
                    Stick(t, "spira", W(new Vector3(-0.045f, y, 0)), W(new Vector3(0.045f, y + 0.011f, 0)), 0.010f, ropeMat);
                }
            }
            catch (Exception e) { _log?.Warning("grapple in hand: " + e.Message); }
        }

        /// <summary>Throw the hook where the player is looking. Returns what happened, in words.</summary>
        public static string Throw()
        {
            try
            {
                var hookItem = FindHook();
                if (hookItem == null) { Say(Lang.T("Per il rampino ti serve un piede di porco nello zaino.", "For the grapple you need a prybar in your backpack.")); Hold(false); return "no prybar"; }
                var ropeItem = FindRope();
                if (ropeItem == null) { Say(Lang.T("Per il rampino ti serve anche una corda da alpinismo nello zaino.", "For the grapple you also need a mountaineering rope in your backpack.")); Hold(false); return "no rope"; }
                var pt = GameManager.GetPlayerTransform();
                var cam = GameManager.GetMainCamera();
                if (pt == null || cam == null) return "no player";
                Mask();
                var pp = pt.position;
                // aimed down, over an edge: the hook is set where the player stands and the rope is let down the wall
                if (cam.transform.forward.y < -0.17f) return Lower(hookItem, ropeItem, pp, cam.transform.forward);
                // thrown level it is not a throw: nothing leaves the hands
                if (cam.transform.forward.y < 0.17f) { Say(Lang.T("Mira in alto, al bordo di una parete, per salire; in basso, oltre un ciglio, per calare la corda.", "Aim high, at the edge of a wall, to climb; aim low, past a ledge, to let the rope down.")); return "aimed at mid height"; }
                RaycastHit aim;
                Vector3 target;
                if (Physics.Raycast(cam.transform.position, cam.transform.forward, out aim, MaxReach + 15f, _mask, QueryTriggerInteraction.Ignore)) target = aim.point;
                else { Say(Lang.T("Hai lanciato il rampino nel vuoto: è ricaduto e lo recuperi.", "You threw the grapple into thin air: it fell back and you pick it up.")); return "into thin air"; }
                var h = target - pp; h.y = 0f;
                float d0 = h.magnitude;
                if (d0 < 0.3f) { Say(Lang.T("Mira al bordo di una sporgenza, più in alto.", "Aim at the edge of a ledge, higher up.")); return "too close"; }
                h /= d0;
                if (d0 > MaxReach) { Say(Lang.T("È troppo lontano per il rampino: è ricaduto e lo recuperi.", "That is too far for the grapple: it fell back and you pick it up.")); return "too far"; }

                // the ground from the player towards the aimed spot and a little beyond it, column by column, seen from above
                float top = pp.y + MaxHeight + 3f, floor = pp.y - 6f;
                const float step = 0.25f;
                var ground = new List<Vector3>();
                var flat = new List<bool>();
                for (float d = 0.6f; d <= d0 + 3f; d += step)
                {
                    RaycastHit hit;
                    if (Down(pp + h * d, top, floor, out hit)) { ground.Add(hit.point); flat.Add(hit.normal.y > 0.6f); }
                    else { ground.Add(new Vector3(float.NaN, float.NaN, float.NaN)); flat.Add(false); }
                }
                // the hook bites the first ground flat enough, at least two metres up, from a little before the aimed spot onwards
                int hook = -1;
                bool tooHigh = false;
                float bestRise = 0f;
                for (int i = 0; i < ground.Count; i++)
                {
                    if (float.IsNaN(ground[i].y)) continue;
                    float dd = 0.6f + i * step, rise = ground[i].y - pp.y;
                    bestRise = Mathf.Max(bestRise, rise);
                    if (dd < d0 - 1.5f || rise < 2f || !flat[i]) continue;
                    if (rise > MaxHeight) { tooHigh = true; continue; }
                    hook = i;
                    break;
                }
                _info = "throw: aimed at " + d0.ToString("0.0") + " m and " + (target.y - pp.y).ToString("0.0") + " m higher, highest ground found +" + bestRise.ToString("0.0") + " m, grip " + (hook >= 0 ? "at column " + hook : "none");
                _log?.Msg("grapple, " + _info);
                if (hook < 0)
                {
                    Say(tooHigh ? Lang.T("È troppo in alto per il rampino: è ricaduto e lo recuperi.", "That is too high for the grapple: it fell back and you pick it up.")
                                 : Lang.T("Il rampino non ha trovato dove fare presa: è ricaduto e lo recuperi.", "The grapple found nothing to bite on: it fell back and you pick it up."));
                    return tooHigh ? "too high" : "no grip";
                }
                // the rope lies on the rock from the hook back down to the player's feet
                var pts = new List<Vector3>();
                for (int i = hook; i >= 0; i--)
                {
                    if (float.IsNaN(ground[i].y)) continue;
                    var q = ground[i] + Vector3.up * 0.04f;
                    // leave out the points that add nothing to the line
                    if (pts.Count >= 2)
                    {
                        var a0 = pts[pts.Count - 2]; var a1 = pts[pts.Count - 1];
                        if (Vector3.Angle(a1 - a0, q - a1) < 6f && (q - a0).magnitude < 3f) { pts[pts.Count - 1] = q; continue; }
                    }
                    pts.Add(q);
                    if (q.y - pp.y < 0.25f && pts.Count >= 2) break;
                }
                if (pts.Count < 2 || pts[0].y - pts[pts.Count - 1].y < 1.8f)
                {
                    Say(Lang.T("Il rampino non ha trovato dove fare presa: è ricaduto e lo recuperi.", "The grapple found nothing to bite on: it fell back and you pick it up."));
                    return "drop too low";
                }
                // and it is for walls: where the ground can be walked up, the hook is not thrown away
                float steep = 0f;
                for (int i = 1; i <= hook; i++)
                {
                    if (float.IsNaN(ground[i].y) || float.IsNaN(ground[i - 1].y)) continue;
                    float dy = ground[i].y - ground[i - 1].y;
                    if (dy >= 0.43f) steep += dy;         // sixty degrees and more
                }
                if (steep < 1.5f)
                {
                    _info += ", wall of only " + steep.ToString("0.0") + " m";
                    Say(Lang.T("Lì si sale a piedi: il rampino serve per le pareti. È ricaduto e lo recuperi.", "You can walk up there: the grapple is for walls. It fell back and you pick it up."));
                    return "no wall";
                }
                float topY = pts[0].y;
                Vector3 b = pts[pts.Count - 1];

                float thrownCond = 1f, ropeCond = 1f;
                try { thrownCond = hookItem.GetNormalizedCondition(); } catch { }
                try { ropeCond = ropeItem.GetNormalizedCondition(); } catch { }
                try { GameManager.GetInventoryComponent().DestroyGear(ropeItem.gameObject); }
                catch (Exception ex) { _log?.Warning("grapple, rope from the backpack: " + ex.Message); }
                try { GameManager.GetInventoryComponent().DestroyGear(hookItem.gameObject); }
                catch (Exception ex) { _log?.Warning("grapple, prybar from the backpack: " + ex.Message); }
                InHand = false;
                ShowHeld(false);
                var line = new Line { Scene = GameManager.m_ActiveScene ?? "", Cond = thrownCond, RopeCond = ropeCond };
                line.P.AddRange(pts);
                _lines.Add(line);
                Save();
                Build(line);
                Say(Lang.T("Il rampino ha fatto presa " + (topY - b.y).ToString("0") + " metri più in alto: la corda resta lì finché non la recuperi, dall'uncino o dal capo a terra.", "The grapple caught " + (topY - b.y).ToString("0") + " metres up: the rope stays there until you take it back, from the hook or from its end on the ground."));
                return "caught at " + (topY - b.y).ToString("0.0") + " m";
            }
            catch (Exception ex)
            {
                _log?.Error("grapple, throw: " + ex);
                return "error: " + ex.Message;
            }
        }

        public static float LipReach = 6f;           // how far in front of the player the edge can be, to let the rope down

        // Going down. The ground in front of the player, column by column: the edge is where it starts to fall away, the foot
        // is the first flat ground below where it stops falling. The hook bites just behind the edge, on the player's side.
        static string Lower(GearItem hookItem, GearItem ropeItem, Vector3 pp, Vector3 look)
        {
            var h = look; h.y = 0f;
            if (h.sqrMagnitude < 1e-4f) { Say(Lang.T("Per calare la corda mira in basso oltre il ciglio, non ai tuoi piedi.", "To let the rope down, aim low past the ledge, not at your feet.")); return "aimed at the feet"; }
            h.Normalize();
            float top = pp.y + 1.5f, floor = pp.y - MaxHeight - 4f;
            const float step = 0.25f;
            var ground = new List<Vector3>();
            var flat = new List<bool>();
            for (float d = 0f; d <= MaxReach; d += step)
            {
                RaycastHit hit;
                if (Down(pp + h * d, top, floor, out hit)) { ground.Add(hit.point); flat.Add(hit.normal.y > 0.6f); }
                else { ground.Add(new Vector3(float.NaN, float.NaN, float.NaN)); flat.Add(false); }
            }
            if (ground.Count < 3 || float.IsNaN(ground[0].y)) { Say(Lang.T("Qui il rampino non ha dove fare presa.", "The grapple has nothing to bite on here.")); return "no ground underfoot"; }
            // the edge: the last column before the ground is well below the player's feet
            int drop = -1;
            for (int i = 1; i < ground.Count; i++)
                if (float.IsNaN(ground[i].y) || ground[i].y < pp.y - 1.8f) { drop = i; break; }
            if (drop < 0) { Say(Lang.T("Davanti a te non c'è un salto: la corda si cala da un ciglio.", "There is no drop in front of you: the rope is let down from a ledge.")); return "no drop"; }
            int lip = drop - 1;
            while (lip > 0 && !float.IsNaN(ground[lip - 1].y) && ground[lip - 1].y - ground[lip].y >= 0.43f) lip--;
            if (lip * step > LipReach) { Say(Lang.T("Il ciglio è troppo lontano: avvicinati al bordo per calare la corda.", "The ledge is too far: get closer to the edge to let the rope down.")); return "ledge too far"; }
            int bite = lip;
            for (int i = lip; i >= Mathf.Max(0, lip - 4); i--) if (flat[i]) { bite = i; break; }
            // the foot
            int foot = -1; bool bottomless = false;
            for (int i = drop; i < ground.Count; i++)
            {
                if (float.IsNaN(ground[i].y)) { if (i == drop || foot < 0) bottomless = true; continue; }
                if (ground[bite].y - ground[i].y < 1.8f || !flat[i]) continue;
                bool stillFalling = i + 1 < ground.Count && !float.IsNaN(ground[i + 1].y) && ground[i].y - ground[i + 1].y >= 0.43f;
                if (stillFalling) continue;
                foot = i; break;
            }
            float fall = foot >= 0 ? ground[bite].y - ground[foot].y : 0f;
            _info = "lowering: ledge at " + (lip * step).ToString("0.0") + " m, foot " + (foot >= 0 ? "at " + (foot * step).ToString("0.0") + " m, " + fall.ToString("0.0") + " m lower" : "not found");
            _log?.Msg("grapple, " + _info);
            if (foot < 0)
            {
                Say(bottomless ? Lang.T("Lì sotto è troppo profondo: la corda non arriva a terra. Il rampino resta in mano.", "It is too deep down there: the rope does not reach the ground. The grapple stays in your hand.")
                               : Lang.T("Lì sotto non c'è un punto piano dove arrivare: il rampino resta in mano.", "There is no flat spot to reach down there: the grapple stays in your hand."));
                return "no foot";
            }
            if (fall > MaxHeight) { Say(Lang.T("Sono più di " + MaxHeight.ToString("0") + " metri: la corda non arriva a terra. Il rampino resta in mano.", "That is more than " + MaxHeight.ToString("0") + " metres: the rope does not reach the ground. The grapple stays in your hand.")); return "too high"; }
            float steep = 0f;
            for (int i = lip + 1; i <= foot; i++)
            {
                if (float.IsNaN(ground[i].y)) continue;
                int j = i - 1; while (j > lip && float.IsNaN(ground[j].y)) j--;
                float dy = ground[j].y - ground[i].y;
                if (dy >= 0.43f) steep += dy;
            }
            if (steep < 1.5f) { Say(Lang.T("Lì si scende a piedi: il rampino serve per le pareti.", "You can walk down there: the grapple is for walls.")); return "no wall"; }
            var pts = new List<Vector3>();
            for (int i = bite; i <= foot; i++)
            {
                if (float.IsNaN(ground[i].y)) continue;
                var q = ground[i] + Vector3.up * 0.04f;
                if (pts.Count >= 2)
                {
                    var a0 = pts[pts.Count - 2]; var a1 = pts[pts.Count - 1];
                    if (Vector3.Angle(a1 - a0, q - a1) < 6f && (q - a0).magnitude < 3f) { pts[pts.Count - 1] = q; continue; }
                }
                pts.Add(q);
            }
            if (pts.Count < 2) { Say(Lang.T("Il rampino non ha trovato dove fare presa.", "The grapple found nothing to bite on.")); return "rope without points"; }
            float thrownCond = 1f, ropeCond = 1f;
            try { thrownCond = hookItem.GetNormalizedCondition(); } catch { }
            try { ropeCond = ropeItem.GetNormalizedCondition(); } catch { }
            try { GameManager.GetInventoryComponent().DestroyGear(ropeItem.gameObject); }
            catch (Exception ex) { _log?.Warning("grapple, rope from the backpack: " + ex.Message); }
            try { GameManager.GetInventoryComponent().DestroyGear(hookItem.gameObject); }
            catch (Exception ex) { _log?.Warning("grapple, prybar from the backpack: " + ex.Message); }
            InHand = false;
            ShowHeld(false);
            var line = new Line { Scene = GameManager.m_ActiveScene ?? "", Cond = thrownCond, RopeCond = ropeCond };
            line.P.AddRange(pts);
            _lines.Add(line);
            Save();
            Build(line);
            Say(Lang.T("Hai piantato il rampino sul ciglio e calato la corda per " + fall.ToString("0") + " metri: prendila appena sotto il bordo per scendere.", "You set the grapple on the ledge and let the rope down " + fall.ToString("0") + " metres: grab it just below the edge to climb down."));
            return "lowered " + fall.ToString("0.0") + " m";
        }

        // a cylinder primitive stretched from a to b
        static void Stick(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, true);
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
            go.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static TimedHoldInteraction Zone(Transform parent, string name, Vector3 at, Vector3 size, string hover, string hold, Action act)
        {
            int layer = -1;
            foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container" })
            {
                layer = LayerMask.NameToLayer(n);
                if (layer >= 0) break;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            go.layer = layer < 0 ? 0 : layer;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            var cc = GameManager.GetPlayerObject()?.GetComponent<CharacterController>();
            if (cc != null) Physics.IgnoreCollision(cc, box, true);
            var it = go.AddComponent<TimedHoldInteraction>();
            it.m_DefaultHoverText = new LocalizedString { m_LocalizationID = hover };
            it.m_DefaultHoldText = new LocalizedString { m_LocalizationID = hold };
            it.m_DefaultHoldTime = 0.8f;
            it.HoldTime = 0.8f;
            it.m_CanInteract = true;
            if (it.m_EventEntries == null)
                it.m_EventEntries = new Il2CppSystem.Collections.Generic.List<InteractionEventEntry>();
            Action<BaseInteraction> done = _ => act();
            it.AddEventCallback(InteractionEventType.HoldEnd, DelegateSupport.ConvertDelegate<UnityAction<BaseInteraction>>(done));
            return it;
        }

        static string _climbText;                    // the game's own words on its climbing ropes

        // the words the game shows on its own ropes, read from any climbing point of the game
        static string ClimbText()
        {
            if (_climbText != null) return _climbText;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<RopeClimbPoint>())
                {
                    if (c == null || c.name.StartsWith("corda, ")) continue;
                    var bi = c.GetComponent<BaseInteraction>();
                    var id = bi == null || bi.m_DefaultHoverText == null ? null : bi.m_DefaultHoverText.m_LocalizationID;
                    if (string.IsNullOrEmpty(id)) continue;
                    _climbText = id;
                    _log?.Msg("grapple, text of the game's ropes: " + id + " (from " + c.name + ")");
                    return id;
                }
            }
            catch (Exception e) { _log?.Warning("grapple, rope text: " + e.Message); }
            return "GAMEPLAY_Climb";
        }

        // a point of the rope that works like the game's own: one click, the game's own words, the game's own way of getting on
        static void RopeZone(Line l, Transform parent, string name, Vector3 at, Vector3 size, Quaternion rot)
        {
            int layer = -1;
            foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container" })
            {
                layer = LayerMask.NameToLayer(n);
                if (layer >= 0) break;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            go.transform.rotation = rot;
            go.layer = layer < 0 ? 0 : layer;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            var cc = GameManager.GetPlayerObject()?.GetComponent<CharacterController>();
            if (cc != null) Physics.IgnoreCollision(cc, box, true);
            var point = go.AddComponent<RopeClimbPoint>();
            point.m_Rope = l.Rope;
            var it = go.AddComponent<SimpleInteraction>();
            it.m_DefaultHoverText = new LocalizedString { m_LocalizationID = ClimbText() };
            it.m_CanInteract = true;
            if (it.m_EventEntries == null)
                it.m_EventEntries = new Il2CppSystem.Collections.Generic.List<InteractionEventEntry>();
            Action<BaseInteraction> done = _ =>
            {
                if (Time.unscaledTime - _lastAction < 0.6f) return;
                try
                {
                    var pcr = GameManager.GetPlayerClimbRopeComponent();
                    if (Climbing()) return;       // already on a rope
                    point.PerformInteraction();
                    _lastAction = Time.unscaledTime;
                    _info = "rope taken like the game's ones, from " + name + ": " + ClimbState();
                    _log?.Msg("grapple, " + _info);
                }
                catch (Exception e)
                {
                    _log?.Error("grapple, taking the rope: " + e);
                    Climb(l);
                }
            };
            it.AddEventCallback(InteractionEventType.PerformInteraction, DelegateSupport.ConvertDelegate<UnityAction<BaseInteraction>>(done));
        }

        // what a rope of the game looks like inside: read once from any rope of the region, to give ours the same numbers
        static void LookAtGameRope(Rope ours)
        {
            try
            {
                var all = Resources.FindObjectsOfTypeAll<Rope>();
                foreach (var r in all)
                {
                    if (r == null || r.Pointer == ours.Pointer || r.name.StartsWith("corda del rampino")) continue;
                    ours.m_BreakRopeThreshold = r.m_BreakRopeThreshold;
                    ours.m_BreakRopePlayerDamagePercent = r.m_BreakRopePlayerDamagePercent;
                    ours.m_DeployDurationMinutes = r.m_DeployDurationMinutes;
                    ours.m_RetreiveDurationMinutes = r.m_RetreiveDurationMinutes;
                    var s = r.m_Spline;
                    string nodes = "";
                    if (s != null && s.SplineNodes != null)
                        foreach (var n in s.SplineNodes) if (n != null) nodes += " (" + V(n.Position) + ")";
                    _sample = r.name + ": unused at top " + r.m_UnusedLengthAtTop + ", bottom " + r.m_UnusedLengthAtBottom + ", from the edge " + r.m_TopDistanceToEdge
                        + ", break " + r.m_BreakRopeThreshold + "/" + r.m_BreakRopePlayerDamagePercent + ", parameter " + r.m_SplineParameter
                        + (s != null ? ", spline " + s.interpolationMode + " length " + s.Length + " nodes" + nodes : ", no spline");
                    _log?.Msg("grapple, game rope: " + _sample);
                    return;
                }
            }
            catch (Exception e) { _sample = "error: " + e.Message; }
        }

        static void Build(Line l)
        {
            try
            {
                if (l.Go != null) UnityEngine.Object.Destroy(l.Go);
                var go = new GameObject("corda del rampino");
                go.SetActive(false);
                go.transform.position = l.A;
                var spline = go.AddComponent<Spline>();
                spline.interpolationMode = Spline.InterpolationMode.Linear;
                foreach (var p in l.P)
                {
                    var n = spline.AddSplineNode();
                    n.transform.position = p;
                }
                var rope = go.AddComponent<Rope>();
                rope.m_Spline = spline;
                rope.m_UnusedLengthAtTop = 0.3f;
                rope.m_TopDistanceToEdge = 0.3f;        // set again below, once the line is known: how far the edge is from the hook
                rope.m_UnusedLengthAtBottom = 0.6f;
                LookAtGameRope(rope);
                try { rope.m_TopDistanceToEdge = Mathf.Max(0.3f, EdgeAlong(l) + 0.05f); } catch { }
                go.SetActive(true);
                spline.UpdateSpline();

                var ropeMat = Sled.KitMat(Color.white, "Rope_50m_Mesh.png", new Vector2(1f, 6f), Vector2.zero, new Color(0.55f, 0.20f, 0.18f));
                var iron = Sled.KitMat(new Color(0.8f, 0.8f, 0.8f), "PotBellyStove_PipeB_LOD0.png", new Vector2(1f, 0.2f), new Vector2(0f, 0.78f), new Color(0.25f, 0.25f, 0.27f));
                for (int i = 0; i + 1 < l.P.Count; i++) Stick(go.transform, "corda", l.P[i], l.P[i + 1], 0.011f, ropeMat);
                // the hook: a shank lying towards the lip and three claws dug into the ground
                var inward = (l.A - l.P[1]); inward.y = 0f;
                inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
                var side = new Vector3(inward.z, 0f, -inward.x);
                var tip = l.A + inward * 0.22f + Vector3.up * 0.03f;
                bool real = false;
                try
                {
                    var model = HungModel();
                    if (model != null)
                    {
                        // the prybar lies on the ground from the lip inwards, its head (at +x) farthest in and its claw dug down
                        var bar = UnityEngine.Object.Instantiate(model, go.transform, false);
                        bar.name = "piede di porco del rampino";
                        // it lies on the ground as the ground is there: along the slope, not level through it
                        var along = inward; var normal = Vector3.up; var from = l.A + inward * (HungIn - 0.376f);
                        RaycastHit h0, h1;
                        if (Down(l.A + inward * (HungIn - 0.33f), l.A.y + 1.2f, l.A.y - 1.5f, out h0) && Down(l.A + inward * (HungIn + 0.33f), l.A.y + 1.2f, l.A.y - 1.5f, out h1))
                        {
                            var d = h1.point - h0.point;
                            if (d.sqrMagnitude > 0.04f && Mathf.Abs(d.normalized.y) < 0.8f)
                            {
                                along = d.normalized;
                                normal = (Vector3.up - along * Vector3.Dot(Vector3.up, along)).normalized;
                                from = h0.point - along * 0.046f;
                            }
                        }
                        var zw = HungFlip ? normal : -normal;
                        bar.transform.rotation = Quaternion.LookRotation(zw, Vector3.Cross(zw, along));
                        bar.transform.position = from + along * 0.376f + normal * HungUp;
                        bar.SetActive(true);
                        Coil(bar.transform, false);
                        var knot = bar.transform.TransformPoint(CoilAt);
                        Stick(go.transform, "corda fino al piede di porco", l.A, knot, 0.011f, ropeMat);
                        tip = bar.transform.position;
                        real = true;
                    }
                }
                catch (Exception e) { _log?.Warning("hung grapple, prybar: " + e.Message); }
                if (!real)
                {
                    Stick(go.transform, "gambo del rampino", l.A + Vector3.up * 0.03f, tip, 0.012f, iron);
                    foreach (var dir in new[] { inward * 0.10f - Vector3.up * 0.09f, (inward * 0.4f + side).normalized * 0.11f - Vector3.up * 0.07f, (inward * 0.4f - side).normalized * 0.11f - Vector3.up * 0.07f })
                        Stick(go.transform, "unghia del rampino", tip + Vector3.up * 0.02f, tip + dir, 0.009f, iron);
                }

                l.Go = go; l.Rope = rope; l.Spline = spline;
                var foot = l.B + Vector3.up * 1.0f;
                RopeZone(l, go.transform, "corda, in basso", foot, new Vector3(0.5f, 2.0f, 0.5f), Quaternion.identity);
                // and the rope can be grabbed anywhere along it: wherever the player can reach it
                for (int i = 0; i + 1 < l.P.Count; i++)
                {
                    var d = l.P[i + 1] - l.P[i];
                    float len = d.magnitude;
                    if (len < 0.05f) continue;
                    RopeZone(l, go.transform, "corda, tratto " + i, (l.P[i] + l.P[i + 1]) * 0.5f + Vector3.up * 0.1f, new Vector3(0.45f, len, 0.45f), Quaternion.FromToRotation(Vector3.up, d / len));
                }
                // going down: the rope a step below the hook. Taking it all back: the hook itself
                var down = l.P[1] - l.A;
                var grab = l.A + (down.magnitude > 0.9f ? down.normalized * 0.9f : down) + Vector3.up * 0.3f;
                RopeZone(l, go.transform, "corda, in alto", grab, new Vector3(0.55f, 0.6f, 0.55f), Quaternion.identity);
                // the hook is one thing to point at, with both uses: the game's own click gets on the rope, the right button takes it all back
                l.Hook = Zone(go.transform, "rampino", tip + Vector3.up * 0.15f, new Vector3(real ? 1.1f : 0.6f, 0.6f, real ? 1.1f : 0.6f), Lang.T("Rampino", "Grapple"), Lang.T("Prendo la corda…", "Taking the rope…"), () => GetOnFromTop(l));
                l.Hook.m_DefaultHoldTime = 0.35f; l.Hook.HoldTime = 0.35f;
                l.Foot = Zone(go.transform, "capo della corda", l.B - inward * 0.55f + Vector3.up * 0.15f, new Vector3(0.4f, 0.35f, 0.4f), Lang.T("Recupera il rampino con uno strattone", "Pull the grapple down with a tug"), Lang.T("Do uno strattone alla corda…", "Tugging the rope…"), () => Retrieve(l));
                l.Foot.m_DefaultHoldTime = 2.5f; l.Foot.HoldTime = 2.5f;
                Stick(go.transform, "capo della corda", l.B, l.B - inward * 0.6f + Vector3.up * 0.02f, 0.011f, ropeMat);
                _info = "rope hung: length " + spline.Length.ToString("0.0") + " m, nodes " + (spline.SplineNodes != null ? spline.SplineNodes.Length : -1);
                _log?.Msg("grapple, " + _info);
            }
            catch (Exception e)
            {
                _info = "error building the rope: " + e.Message;
                _log?.Error("grapple, rope: " + e);
            }
        }

        /// <summary>Up at the hook: unhook it and coil the rope. The grapple goes back into the backpack, as worn as it was.</summary>
        static void Retrieve(Line l)
        {
            if (l.Gone || Time.unscaledTime - _lastAction < 0.6f) return;
            _lastAction = Time.unscaledTime;
            try
            {
                var pt = GameManager.GetPlayerTransform();
                if (pt == null) return;
                // from the top, standing by the hook, or from the foot, with a tug at the loose end: not while hanging on the rope
                bool atTop = (pt.position - l.A).magnitude <= 3f && pt.position.y >= l.A.y - 1.2f;
                bool atFoot = (pt.position - l.B).magnitude <= 3f;
                if (!atTop && !atFoot) { Say(Lang.T("Il rampino si recupera da sopra, accanto all'uncino, o dal capo della corda a terra.", "The grapple is taken back from above, next to the hook, or from the end of the rope on the ground.")); return; }
                try { var pcr = GameManager.GetPlayerClimbRopeComponent(); if (Climbing() && pcr != null && pcr.m_Rope != null && l.Rope != null && pcr.m_Rope.Pointer == l.Rope.Pointer) { Say(Lang.T("Scendi dalla corda prima di sganciare il rampino.", "Get off the rope before unhooking the grapple.")); return; } } catch { }
                var pm = GameManager.GetPlayerManagerComponent();
                var hook = pm.AddItemCONSOLE(HookItem, 1, Mathf.Clamp(l.Cond, 0.01f, 1f));
                var rope = pm.AddItemCONSOLE(RopeItem, 1, Mathf.Clamp(l.RopeCond, 0.01f, 1f));
                if (hook == null || rope == null) _log?.Warning("grapple, recovery: the game did not give back " + (hook == null ? "the prybar " : "") + (rope == null ? "the rope" : ""));
                l.Gone = true;
                if (l.Go != null) UnityEngine.Object.Destroy(l.Go);
                l.Go = null;
                // taken back, it is in the hand again, ready for the next throw
                if (hook != null && rope != null && !Climbing()) Hold(true, Lang.T("Hai sganciato il rampino: è di nuovo in mano, pronto per un altro lancio.", "You unhooked the grapple: it is in your hand again, ready for another throw."));
                if (!InHand) Say(Lang.T("Hai sganciato il rampino: piede di porco e corda da alpinismo sono di nuovo nello zaino.", "You unhooked the grapple: prybar and mountaineering rope are back in your backpack."));
            }
            catch (Exception e)
            {
                _log?.Error("grapple, recovery: " + e);
                Say(Lang.T("Il rampino non si sgancia.", "The grapple will not come loose."));
            }
        }

        // the game leaves the last rope written in its climbing component after the climb is over: what tells is the control mode
        static bool Climbing()
        {
            try { return GameManager.GetPlayerManagerComponent().GetControlMode() == PlayerControlMode.Climbing; }
            catch { return false; }
        }

        static float[] _chances;                     // the game's own odds of slipping and falling, put back when off our rope
        static float _topSaid;

        // On our rope nobody slips or falls, and the two ends are ours: at the top the player steps onto the ground by the hook
        // if there is ground there, otherwise stays on the rope and can only go back down; at the foot the player steps off.
        static void Guard()
        {
            var pcr = GameManager.GetPlayerClimbRopeComponent();
            if (pcr == null) return;
            var l = OnOurRope();
            if (l == null)
            {
                if (_chances != null)
                {
                    pcr.m_SlipChanceInitial = _chances[0]; pcr.m_SlipChanceIncreasePerRoll = _chances[1];
                    pcr.m_FallChanceInitial = _chances[2]; pcr.m_FallChanceIncreasePerRoll = _chances[3];
                    _chances = null;
                }
                return;
            }
            if (_chances == null)
                _chances = new[] { pcr.m_SlipChanceInitial, pcr.m_SlipChanceIncreasePerRoll, pcr.m_FallChanceInitial, pcr.m_FallChanceIncreasePerRoll };
            pcr.m_SlipChanceInitial = 0f; pcr.m_SlipChanceIncreasePerRoll = 0f;
            pcr.m_FallChanceInitial = 0f; pcr.m_FallChanceIncreasePerRoll = 0f;
            if (pcr.IsInOnOffTransition() || Time.unscaledTime - _lastAction < 1.5f) return;
            float len = Mathf.Max(1f, l.Spline.Length), t = pcr.m_CurrentSplineParameter;
            var state = pcr.m_ClimbingState;
            var inward = l.A - l.P[1]; inward.y = 0f;
            inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
            if (state != ClimbingState.Down && t <= (l.Rope.m_UnusedLengthAtTop + 0.5f) / len)
            {
                // the top, before the game tries its own way off: is there ground to stand on by the hook?
                RaycastHit hit;
                Vector3 end = Vector3.zero;
                bool ok = false;
                foreach (var d in new[] { 0.8f, 0.4f, 0f })
                    if (Down(l.A + inward * d, l.A.y + 1.5f, l.A.y - 1.0f, out hit) && hit.normal.y > 0.5f) { end = hit.point + Vector3.up * 0.1f; ok = true; break; }
                if (ok)
                {
                    _lastAction = Time.unscaledTime;
                    pcr.EndClimbing(end, Quaternion.LookRotation(inward, Vector3.up));
                    _info = "at the top: got off the rope next to the hook";
                    _log?.Msg("grapple, " + _info);
                }
                else if (Time.unscaledTime - _topSaid > 6f)
                {
                    _topSaid = Time.unscaledTime;
                    Say(Lang.T("Qui in cima non c'è dove mettere i piedi: puoi solo ridiscendere.", "There is no footing up here: you can only climb back down."));
                }
            }
            else if (state == ClimbingState.Down && t >= 1f - (l.Rope.m_UnusedLengthAtBottom + 0.3f) / len)
            {
                _lastAction = Time.unscaledTime;
                pcr.EndClimbing(l.B - inward * 0.5f + Vector3.up * 0.1f, Quaternion.LookRotation(inward, Vector3.up));
                _info = "at the foot: got off the rope";
                _log?.Msg("grapple, " + _info);
            }
        }

        // is the player hanging on one of our ropes?
        static Line OnOurRope()
        {
            try
            {
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                if (pcr == null || pcr.m_Rope == null || !Climbing()) return null;
                foreach (var l in _lines) if (l.Rope != null && l.Rope.Pointer == pcr.m_Rope.Pointer) return l;
            }
            catch { }
            return null;
        }

        /// <summary>The way out if the climbing gets stuck: let go of the rope and stand at its nearest end.</summary>
        // how far along the rope, from the hook, the ground stops and the wall begins
        static float EdgeAlong(Line l)
        {
            float along = 0f;
            for (int i = 0; i + 1 < l.P.Count; i++)
            {
                var d = l.P[i + 1] - l.P[i];
                float len = d.magnitude;
                if (len > 0.01f && -d.y / len > 0.7f) return along;
                along += len;
            }
            return 0f;
        }

        /// <summary>From the top, by the hook: get on the rope where it already hangs down the wall, a little below the edge.
        /// Got on at the very top, on the stretch that lies on the ground, the game puts the survivor inside the rock.</summary>
        static void GetOnFromTop(Line l)
        {
            if (Time.unscaledTime - _lastAction < 0.6f) return;
            _lastAction = Time.unscaledTime;
            try
            {
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                if (pcr == null || l.Rope == null || l.Spline == null || Climbing()) return;
                float edge = EdgeAlong(l);
                // the game's own way of getting on, as from below: put on the rope by hand (tried twice) the survivor was
                // left unable to move
                RopeClimbPoint point = null;
                try { var tr = l.Go != null ? l.Go.transform.Find("corda, in alto") : null; if (tr != null) point = tr.GetComponent<RopeClimbPoint>(); } catch { }
                if (point == null) { Say(Lang.T("Non riesci a prendere la corda da qui.", "You cannot reach the rope from here.")); _info = "descent from the hook: the top point is missing"; return; }
                point.PerformInteraction();
                _info = "descent from the hook, the game's way: ledge at " + edge.ToString("0.00") + " m along the rope, " + ClimbState();
                _log?.Msg("grapple, " + _info);
            }
            catch (Exception e)
            {
                _info = "error in the descent: " + e.Message;
                _log?.Error("grapple, descent: " + e);
                Say(Lang.T("Non riesci a prendere la corda da qui.", "You cannot reach the rope from here."));
            }
        }
        public static string PromptDown => Lang.T("Scendi", "Climb down");
        public static string PromptBack => Lang.T("Recupera", "Take back");
        static bool _promptOn; static Line _promptLine; static string _promptInfo = "";
        public static float TopDrop = 1.4f;          // how far below the edge the survivor gets on, coming from the top

        /// <summary>The way out from outside when the survivor is stuck by a rope: off the rope if on one, and standing by the nearest hook.</summary>
        public static string Unstick()
        {
            try
            {
                var pt = GameManager.GetPlayerTransform();
                if (pt == null) return "no player";
                string scene = GameManager.m_ActiveScene ?? "";
                Mask();
                Line best = null; float bd = 8f;
                foreach (var l in _lines) { if (l.Gone || l.Scene != scene) continue; float d = (pt.position - l.A).magnitude; if (d < bd) { bd = d; best = l; } }
                // by the hook of the nearest rope if one is close, otherwise on the ground right where the survivor is
                var end = pt.position; var face = pt.forward; face.y = 0f;
                if (best != null)
                {
                    var inward = best.A - best.P[1]; inward.y = 0f;
                    face = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
                    end = best.A + face * 1.2f + Vector3.up * 0.3f;
                }
                if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
                RaycastHit hit;
                if (Down(end, end.y + 1.5f, end.y - 3f, out hit)) end = hit.point + Vector3.up * 0.15f;
                var rot = Quaternion.LookRotation(face.normalized, Vector3.up);
                var pm = GameManager.GetPlayerManagerComponent();
                string how = "mode " + pm.GetControlMode() + ", ";
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                try
                {
                    bool roped = false;
                    try { roped = pcr != null && pcr.m_Rope != null; } catch { }
                    if (pcr != null && (roped || pm.GetControlMode() == PlayerControlMode.Climbing)) { pcr.EndClimbing(end, rot); how += "taken off the rope, "; }
                }
                catch (Exception e) { how += "rope: " + e.Message + ", "; }
                try
                {
                    var m = pm.GetControlMode();
                    if (m == PlayerControlMode.Climbing || m == PlayerControlMode.Locked || m == PlayerControlMode.DeployRope || m == PlayerControlMode.TakeRope) { pm.SetControlMode(PlayerControlMode.Normal); how += "controls given back, "; }
                }
                catch (Exception e) { how += "controls: " + e.Message + ", "; }
                pm.TeleportPlayer(end, rot);
                _lastAction = Time.unscaledTime;
                return how + (best != null ? "moved next to the hook" : "set back on your feet where you were") + "; now mode " + pm.GetControlMode() + ", " + ClimbState();
            }
            catch (Exception e) { return "error: " + e.Message; }
        }

        /// <summary>From outside: set the survivor down at the foot of the nearest rope, as if they had climbed down it.</summary>
        public static string ToFoot()
        {
            try
            {
                var pt = GameManager.GetPlayerTransform();
                if (pt == null) return "no player";
                string scene = GameManager.m_ActiveScene ?? "";
                Mask();
                Line best = null; float bd = 15f;
                foreach (var l in _lines) { if (l.Gone || l.Scene != scene) continue; float d = (pt.position - l.A).magnitude; if (d < bd) { bd = d; best = l; } }
                if (best == null) return "no grapple rope within 15 metres";
                var inward = best.A - best.P[1]; inward.y = 0f;
                inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
                var end = best.B - inward * 0.7f + Vector3.up * 0.3f;
                RaycastHit hit;
                if (Down(end, end.y + 1.2f, end.y - 3f, out hit)) end = hit.point + Vector3.up * 0.15f;
                var rot = Quaternion.LookRotation(-inward, Vector3.up);
                var pm = GameManager.GetPlayerManagerComponent();
                string how = "";
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                try { if (pcr != null && pm.GetControlMode() == PlayerControlMode.Climbing) { pcr.EndClimbing(end, rot); how = "taken off the rope, "; } } catch (Exception e) { how = "rope: " + e.Message + ", "; }
                pm.TeleportPlayer(end, rot);
                _lastAction = Time.unscaledTime;
                return how + "moved to the foot of the rope, " + (best.A.y - best.B.y).ToString("0.0") + " m lower; mode " + pm.GetControlMode();
            }
            catch (Exception e) { return "error: " + e.Message; }
        }

        public static string LetGo()
        {
            try
            {
                var l = OnOurRope();
                if (l == null) return "you are not on a grapple rope";
                var pt = GameManager.GetPlayerTransform();
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                bool top = (pt.position - l.A).magnitude < (pt.position - l.B).magnitude;
                var inward = l.A - l.P[1]; inward.y = 0f;
                inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
                var end = top ? l.A + inward * 0.8f + Vector3.up * 0.1f : l.B - inward * 0.7f + Vector3.up * 0.1f;
                pcr.EndClimbing(end, Quaternion.LookRotation(top ? inward : -inward, Vector3.up));
                Say(Lang.T("Hai lasciato la corda.", "You let go of the rope."));
                return "let go " + (top ? "at the top" : "at the foot");
            }
            catch (Exception e)
            {
                _log?.Error("grapple, letting go of the rope: " + e);
                return "error: " + e.Message;
            }
        }

        static string ClimbState()
        {
            try
            {
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                if (pcr == null) return "no component";
                if (pcr.m_Rope == null || !Climbing()) { string m = "?"; try { m = GameManager.GetPlayerManagerComponent().GetControlMode().ToString(); } catch { } return "on the ground (mode " + m + ")"; }
                string lowest = "?";
                try { lowest = pcr.FindLowestValidTOnSpline().ToString("0.000"); } catch { }
                return "on rope " + pcr.m_Rope.name + ", state " + pcr.m_ClimbingState + ", parameter " + pcr.m_CurrentSplineParameter.ToString("0.000") + ", lowest valid " + lowest
                    + ", speed " + pcr.m_ClimbSpeed.ToString("0.00") + ", in transition " + pcr.IsInOnOffTransition() + ", falling " + pcr.m_IsFalling + ", stamina speed scale " + pcr.m_SpeedScaleByStamina.ToString("0.00");
            }
            catch (Exception e) { return "error: " + e.Message; }
        }

        static void PollFoot(Line l)
        {
            var it = l.Foot;
            if (it == null) return;
            bool active = it.m_IsHoldActive;
            if (active) l.FootProg = it.NormalizedProgress;
            else if (l.FootWas && l.FootProg >= 0.97f) Retrieve(l);
            if (!active && !l.FootWas) l.FootProg = 0f;
            l.FootWas = active;
        }

        static void PollHook(Line l)
        {
            var it = l.Hook;
            if (it == null) return;
            bool active = it.m_IsHoldActive;
            if (active) l.HookProg = it.NormalizedProgress;
            else if (l.HookWas && l.HookProg >= 0.97f) GetOnFromTop(l);
            // Pointing at the hook from close by, the game's own two-button prompt comes up, the one it shows for what is held:
            // left button down the rope, right button unhook it and take the rope back
            try
            {
                bool aimed = false;
                if (!l.Gone && Cursor.lockState == CursorLockMode.Locked && !InHand && !Climbing())
                {
                    var cam = GameManager.GetMainCamera();
                    var box = it.GetComponent<BoxCollider>();
                    RaycastHit h;
                    aimed = cam != null && box != null && box.Raycast(new Ray(cam.transform.position, cam.transform.forward), out h, 3.5f);
                }
                EquipItemPopup pop = null;
                try { var hud = InterfaceManager.GetPanel<Panel_HUD>(); if (hud != null) pop = hud.m_EquipItemPopup; } catch { }
                if (aimed)
                {
                    try { if (pop != null) pop.ShowGenericPopupWithDefaultActions(PromptDown, PromptBack); } catch (Exception e) { _promptInfo = e.Message; }
                    _promptOn = true;
                    if (Input.GetMouseButtonDown(1)) Retrieve(l);
                    else if (Input.GetMouseButtonDown(0)) GetOnFromTop(l);
                }
                else if (_promptOn && _promptLine == l)
                {
                    _promptOn = false;
                    try { if (pop != null) pop.HideEquipPopup(); } catch { }
                }
                if (aimed) _promptLine = l;
            }
            catch { }
            if (!active && !l.HookWas) l.HookProg = 0f;
            l.HookWas = active;
        }

        static void Climb(Line l)
        {
            if (Time.unscaledTime - _lastAction < 0.6f) return;
            _lastAction = Time.unscaledTime;
            try
            {
                var pt = GameManager.GetPlayerTransform();
                var pcr = GameManager.GetPlayerClimbRopeComponent();
                if (pt == null || pcr == null || l.Rope == null) return;
                // the two ends of the rope are not for climbing (the game's own ropes keep 2 m at the top and 1.5 m at the foot):
                // start inside the part that is
                float len = Mathf.Max(1f, l.Spline.Length);
                float lo = (l.Rope.m_UnusedLengthAtTop + 0.3f) / len, hi = 1f - (l.Rope.m_UnusedLengthAtBottom + 0.3f) / len;
                float t = Mathf.Clamp(l.Spline.GetClosestPointParam(pt.position, 5, 0f, 1f, 0.01f), lo, hi);
                pcr.BeginClimbing(l.Rope, t);
                float lowest = -1f;
                try { lowest = pcr.FindLowestValidTOnSpline(); } catch { }
                _info = "climb from parameter " + t.ToString("0.000") + " (between " + lo.ToString("0.000") + " and " + hi.ToString("0.000") + "), the game says lowest valid " + lowest.ToString("0.000");
                _log?.Msg("grapple, " + _info);
            }
            catch (Exception e)
            {
                _info = "error in the climb: " + e.Message;
                _log?.Error("grapple, climb: " + e);
                Say(Lang.T("La corda non regge: non riesci ad arrampicarti.", "The rope will not hold: you cannot climb."));
            }
        }

        static void Poll(Line l, bool low)
        {
            var it = low ? l.Low : l.High;
            if (it == null) return;
            bool was = low ? l.LowWas : l.HighWas;
            float prog = low ? l.LowProg : l.HighProg;
            bool active = it.m_IsHoldActive;
            if (active) prog = it.NormalizedProgress;
            else if (was && prog >= 0.97f) Climb(l);
            if (!active && !was) prog = 0f;
            if (low) { l.LowWas = active; l.LowProg = prog; } else { l.HighWas = active; l.HighProg = prog; }
        }

        public static void OnUpdate(bool inGame)
        {
            if (!_loaded) Load();
            if (!inGame) return;
            if (InHand)
            {
                bool other = false;
                try { other = GameManager.GetPlayerManagerComponent().m_ItemInHands != null; } catch { }
                if (other || _held == null) { InHand = false; ShowHeld(false); }                      // something else was taken in hand, or the region changed
                else if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked && Time.unscaledTime - _heldAt > 0.5f) Throw();   // not while a menu is open
            }
            try { Guard(); } catch (Exception e) { _log?.Warning("grapple, guard: " + e.Message); }
            string scene = GameManager.m_ActiveScene ?? "";
            bool gone = false;
            foreach (var l in _lines)
            {
                if (l.Gone) { gone = true; continue; }
                if (l.Scene != scene) continue;
                if (l.Go == null) { Mask(); Build(l); }       // first time in this region, or the region was loaded again
                try { Poll(l, true); Poll(l, false); PollHook(l); if (!l.Gone) PollFoot(l); } catch { }
                if (l.Gone) gone = true;
            }
            if (gone) { _lines.RemoveAll((Predicate<Line>)(x => x.Gone)); Save(); }
        }

        public static Dictionary<string, object> Status()
        {
            if (!_loaded) Load();
            int here = 0;
            string scene = "";
            try { scene = GameManager.m_ActiveScene ?? ""; } catch { }
            foreach (var l in _lines) if (l.Scene == scene) here++;
            int hooks = 0, ropes = 0;
            try { Find(HookItem, out hooks); Find(RopeItem, out ropes); } catch { }
            return new Dictionary<string, object> { ["in_hand"] = InHand, ["held"] = _heldInfo, ["held_pos"] = new[] { HeldPos.x, HeldPos.y, HeldPos.z }, ["held_rot"] = new[] { HeldRot.x, HeldRot.y, HeldRot.z }, ["held_scale"] = HeldScale, ["backpack_button"] = GrapplePanel.Info, ["prybars"] = hooks, ["mountaineering_ropes"] = ropes, ["ropes"] = _lines.Count, ["ropes_here"] = here, ["max_height"] = MaxHeight, ["max_reach"] = MaxReach, ["info"] = _info, ["climbing"] = ClimbState(), ["game_rope"] = _sample };
        }
    }
}
