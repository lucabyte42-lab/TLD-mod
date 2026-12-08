// A mechanical dog that follows the player: a headless wedge of riveted plates with a black glass front, on four folded legs,
// with a rifle on its back.
// A rifle casing blown as a whistle calls it (one long note) or sends it away (three short ones). It is loaded by hand: point at it and hold to put
// rifle cartridges of the backpack into it; how many is chosen in the game's own "how many" window. There is no taking them back. With cartridges inside it shoots at every animal, one cartridge a shot; empty, it does not shoot.
// To try it out, animals can be released in front of the player through the mod's /spawn address (the game's own test commands).
// Any animal that comes within its range and that it can see gets one rifle shot; It is only drawn and moved by this mod: the game knows nothing about it and nothing is saved.
// The legs are not an animation clip: every foot stays planted on the ground until the body has walked away from it, then it
// steps (diagonal pairs together, a trot). Every leg has three segments folded like a Z: the last one stands on the foot,
// the other two are solved from hip and ankle every frame.
using System;
using System.Collections.Generic;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTLD.Interactions;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;

namespace SlittaDiLuca
{
    public static class Dog
    {
        public static bool Enabled;
        public static float MaxSpeed = 7.5f;     // m/s on its own; it runs faster only to keep up with the sled
        public static float Back = 2.2f, Side = 1.3f;   // where it heels: behind the player and to the right

        const float Stand = 0.47f, FootR = 0.02f;
        // legs: front left, front right, rear left, rear right. Lengths of the three segments, from the body down
        static readonly float[] Upper = { 0.22f, 0.22f, 0.33f, 0.33f }, Mid = { 0.215f, 0.215f, 0.23f, 0.23f }, Low = { 0.19f, 0.19f, 0.18f, 0.18f };
        // hips in body space, and where each foot rests on the ground under the body
        static readonly Vector3[] Hips = { new Vector3(-0.165f, 0.03f, 0.147f), new Vector3(0.165f, 0.03f, 0.147f), new Vector3(-0.15f, -0.025f, -0.21f), new Vector3(0.15f, -0.025f, -0.21f) };
        static readonly Vector3[] Rest = { new Vector3(-0.185f, 0f, 0.357f), new Vector3(0.185f, 0f, 0.357f), new Vector3(-0.185f, 0f, -0.137f), new Vector3(0.185f, 0f, -0.137f) };
        // the last segment stands on the foot, leaning a little backwards: front legs, rear legs
        static readonly Vector3[] LowDir = { new Vector3(0f, 0.988f, -0.156f), new Vector3(0f, 0.936f, -0.351f) };

        static GameObject _root;
        static Transform _body, _head, _tracer;
        static Light _flash;
        static Material _sensor;

        // the rifle
        public static float Range = 50f;         // metres
        public static float Reload = 0.5f;       // seconds between two shots
        public static bool NeedsSight = true;    // it only fires at what it can see: hills and walls cover the animals
        public static int Mode;                  // 0 every animal, 1 predators only, 2 hold fire (only through the mod's address)
        public static string Name = "";          // the name the player gave it; empty: "il cane meccanico"
        public static string Who => string.IsNullOrEmpty(Name) ? Lang.T("Il cane meccanico", "The mechanical dog") : Name;
        static string who => string.IsNullOrEmpty(Name) ? Lang.T("il cane meccanico", "the mechanical dog") : Name;

        /// <summary>Settings changed in the mod's window: kept for the next time.</summary>
        public static void Set(float? range, int? mode, string name)
        {
            if (range.HasValue) Range = Mathf.Clamp(range.Value, 5f, 100f);
            if (mode.HasValue) { Mode = Mathf.Clamp(mode.Value, 0, 2); if (Mode == 2) _target = null; }
            if (name != null) Name = name.Replace(",", " ").Replace("\n", " ").Trim();
            SaveState();
        }

        public static int Rounds;                // rifle cartridges inside the dog
        public const int Capacity = 40;          // how many it holds
        /// <summary>How many more cartridges fit inside.</summary>
        public static int Room => Mathf.Max(0, Capacity - Rounds);
        const string CartridgeBox = "GEAR_RifleAmmoBox";
        const string Cartridge = "GEAR_RifleAmmoSingle", Casing = "GEAR_RifleAmmoCasing";
        static int _casesLeft;
        static readonly TimedHoldInteraction[] _hatch = new TimedHoldInteraction[1];      // the whole body: load
        static readonly bool[] _hatchWas = new bool[2];
        static readonly float[] _hatchProg = new float[2];
        static float _lastAction;
        static GearItem _sample;                 // one cartridge kept aside, only to show its picture in the window
        static BaseAi _target;
        static float _cool, _scan, _flashT, _kick;
        // the rifle lives inside the shell. When a target shows up the dog stops, two doors open on its back and a small rifle
        // comes up; after the last shot it waits for another target, then puts the rifle away and is a dog again
        public static float DeployTime = 2f, WaitTime = 2f, RetractTime = 2f;
        // while the rifle comes out and while it goes back in: the motor of the milling machine, the one the aurora starts.
        // When it is out: the bolt of the rifle closing. When the doors are shut again: nothing, the motor just stops
        public static string DeploySound = "Play_MillingMachine", LockSound = "Play_SndWeaponRifleBoltClose1",
                             UnlockSound = "Play_MillingMachine", RetractSound = "";
        static int _gunState;                    // 0 put away, 1 coming out, 2 out, 3 going back in
        static float _gun, _idleT;               // how far out it is (0..1), and how long it has been out with nothing to shoot
        static uint _gunSnd;
        static string _gunSndInfo = "";
        static readonly Transform[] _door = new Transform[2];
        static readonly Vector3[] _doorAxis = new Vector3[2];
        static MeshRenderer[] _gunParts = new MeshRenderer[0];
        public static float AimSpeed = 110f;     // degrees a second: the rifle swings onto its target, it does not snap
        // the flame at the muzzle, and the spent cases thrown out of the breech
        static Transform _blast, _blastCross;
        static Material _brass;
        static readonly List<Transform> _cases = new List<Transform>();
        static readonly List<Vector3> _caseVel = new List<Vector3>();
        static readonly List<float> _caseLife = new List<float>(), _caseGround = new List<float>();
        static int _kills;
        static string _shotEvent = "", _shotInfo = "";
        static readonly Transform[] _up = new Transform[4], _mid = new Transform[4], _low = new Transform[4], _armor = new Transform[4], _foot = new Transform[4];
        static readonly Transform[] _disc = new Transform[12], _hub = new Transform[12];
        static readonly Vector3[] _planted = new Vector3[4], _from = new Vector3[4], _to = new Vector3[4];
        static readonly float[] _t = new float[4];       // progress of the step, -1 while the foot is on the ground
        static readonly float[] _dur = new float[4];
        static Vector3 _pos, _goal, _lastPlayer, _moveDir = Vector3.forward;
        static float _yaw, _speed, _pitch, _roll, _bodyY, _stuck, _lift;
        static int _mask = ~0, _sideSign = 1;
        static bool _loaded, _hasLast, _hasGoal;
        static MelonLogger.Instance _log;

        static string StateFile => Slot.File("cane");

        /// <summary>A save was loaded: the dog of the previous one goes, this one's state is read (a new game: no dog, empty).</summary>
        public static void LoadSave()
        {
            try { DogSparks.Stop(); } catch { }
            if (_root != null) { try { UnityEngine.Object.Destroy(_root); } catch { } }
            _root = null; _target = null;
            Enabled = false; Rounds = 0; Mode = 0; Range = 50f; Name = "";
            _loaded = false;
        }

        public static void Init(MelonLogger.Instance log) { _log = log; }

        // what the sparks of the aurora need to know about the dog
        internal static GameObject RootGo => _root;
        internal static Transform BodyT => _body;
        internal static Transform[] Feet => _foot;
        internal static int GroundMask => _mask;
        internal static Material Glow(Color c) => Mat(c, true);
        internal static Transform Part(PrimitiveType type, Transform parent, string name, Material mat) => P(type, parent, name, Vector3.zero, Vector3.one, Vector3.zero, mat);
        internal static void Tell(string msg) => Say(msg);

        static void Say(string msg)
        {
            try { HUDMessage.AddMessage(msg, false, false); } catch { }
            _log?.Msg(msg);
        }

        static Material Mat(Color c, bool glow = false)
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = new Material(probe.GetComponent<MeshRenderer>().sharedMaterial);
            UnityEngine.Object.Destroy(probe);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", glow ? 0f : 0.4f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (glow && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2f);
            }
            return m;
        }

        static Transform P(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);      // nothing bumps into the dog and it blocks nobody
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // inside the shell at a given z: used to tell which side of a plate looks out
        static float ShellMidY(float z)
        {
            if (z < -0.2f) return Mathf.Lerp(-0.12f, 0f, (z + 0.42f) / 0.22f);
            if (z < 0.06f) return Mathf.Lerp(0f, 0.09f, (z + 0.2f) / 0.26f);
            return 0.09f;
        }

        // flat plates: every triangle has its own corners and its own normal, so each one catches the light on its own
        static Transform Facets(Transform parent, string name, List<Vector3> tris, Material mat, Vector3 origin = default, bool twoSided = false)
        {
            int n = tris.Count;
            var pos = new Vector3[n]; var nor = new Vector3[n]; var uv = new Vector2[n]; var idx = new int[n];
            for (int i = 0; i + 2 < n; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                var nn = Vector3.Cross(b - a, c - a).normalized;
                var mid = (a + b + c) / 3f;
                float iz = Mathf.Clamp(mid.z, -0.40f, 0.36f);
                if (Vector3.Dot(nn, mid - new Vector3(0f, ShellMidY(iz), iz)) < 0f) { var t = b; b = c; c = t; nn = -nn; }
                pos[i] = a; pos[i + 1] = b; pos[i + 2] = c;
                for (int k = 0; k < 3; k++)
                {
                    var q = pos[i + k];
                    nor[i + k] = nn; idx[i + k] = i + k;
                    uv[i + k] = Mathf.Abs(nn.y) > 0.75f ? new Vector2(q.z * 1.6f, q.x * 1.6f) : new Vector2((q.z + q.x * 0.4f) * 1.6f, q.y * 1.6f);
                }
            }
            for (int i = 0; i < n; i++) pos[i] -= origin;
            if (twoSided)      // a door is seen from inside too once it is open
            {
                var p2 = new Vector3[2 * n]; var n2 = new Vector3[2 * n]; var u2 = new Vector2[2 * n]; var x2 = new int[2 * n];
                for (int i = 0; i < n; i++) { p2[i] = pos[i]; n2[i] = nor[i]; u2[i] = uv[i]; x2[i] = i; }
                for (int i = 0; i + 2 < n; i += 3)
                {
                    int[] from = { i, i + 2, i + 1 };
                    for (int k = 0; k < 3; k++) { p2[n + i + k] = pos[from[k]]; n2[n + i + k] = -nor[from[k]]; u2[n + i + k] = uv[from[k]]; x2[n + i + k] = n + i + k; }
                }
                pos = p2; nor = n2; uv = u2; idx = x2;
            }
            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = pos;
            mesh.normals = nor;
            mesh.uv = uv;
            mesh.triangles = idx;
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // one slice of the shell: bottom left, side left, top left, top right, side right, bottom right
        static Vector3[] Slice(float z, float yBot, float ySide, float yTop, float wBot, float wSide, float wTop)
        {
            return new[] { new Vector3(-wBot, yBot, z), new Vector3(-wSide, ySide, z), new Vector3(-wTop, yTop, z),
                           new Vector3(wTop, yTop, z), new Vector3(wSide, ySide, z), new Vector3(wBot, yBot, z) };
        }

        static void Build()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = new GameObject("CaneMeccanico");
            // painted panels (from the helicopter) for the shell, worn steel (from the stove pipe) for legs and rifle:
            // two different greys with real wear on them, so the shapes can be read even at night
            const string Paint = "OBJ_Helicopter_A2_Skid_B_LOD0.png", Steel = "PotBellyStove_PipeB_LOD0.png";
            var black = Sled.KitMat(new Color(0.85f, 0.85f, 0.85f), Paint, new Vector2(0.55f, 0.15f), new Vector2(0.03f, 0.02f), new Color(0.16f, 0.19f, 0.21f));
            var dark = Sled.KitMat(new Color(0.42f, 0.42f, 0.45f), Steel, new Vector2(1f, 0.2f), new Vector2(0f, 0.78f), new Color(0.10f, 0.10f, 0.11f));
            var steel = Sled.KitMat(new Color(1f, 1f, 1f), Steel, new Vector2(1f, 0.2f), new Vector2(0f, 0.78f), new Color(0.42f, 0.44f, 0.47f));
            var panel = Mat(new Color(0.02f, 0.03f, 0.06f));
            if (panel.HasProperty("_Glossiness")) panel.SetFloat("_Glossiness", 0.85f);
            var rubber = Mat(new Color(0.02f, 0.02f, 0.02f));
            _sensor = Mat(new Color(0.9f, 0.05f, 0.03f), true);
            var tracerMat = Mat(new Color(1f, 0.85f, 0.5f), true);
            if (rubber.HasProperty("_Glossiness")) rubber.SetFloat("_Glossiness", 0.12f);

            // the shell: a wedge of flat riveted plates, low and pointed behind, tall in front, closed by a slanted black glass.
            // No head: whatever it sees with is behind that glass
            _body = new GameObject("corpo").transform;
            _body.SetParent(_root.transform, false);
            var plateA = Sled.KitMat(new Color(1f, 0.98f, 0.93f), Steel, new Vector2(1f, 0.2f), new Vector2(0f, 0.78f), new Color(0.50f, 0.49f, 0.46f));
            var plateB = Sled.KitMat(new Color(0.74f, 0.73f, 0.70f), Steel, new Vector2(1f, 0.2f), new Vector2(0.37f, 0.78f), new Color(0.38f, 0.37f, 0.35f));
            var slices = new List<Vector3[]>
            {
                Slice(-0.42f, -0.150f, -0.125f, -0.085f, 0.045f, 0.070f, 0.035f),
                Slice(-0.20f, -0.060f, -0.010f, 0.080f, 0.110f, 0.155f, 0.070f),
                Slice(-0.07f, -0.010f, 0.035f, 0.135f, 0.125f, 0.172f, 0.085f),
                Slice(0.06f, 0.030f, 0.070f, 0.180f, 0.130f, 0.180f, 0.090f),
                Slice(0.19f, 0.000f, 0.065f, 0.192f, 0.128f, 0.178f, 0.092f),
                Slice(0.31f, -0.040f, 0.060f, 0.195f, 0.120f, 0.170f, 0.090f),
            };
            // the glass leans back as it goes down: its top is the foremost point of the machine
            var glassEnd = new[] { new Vector3(-0.085f, -0.065f, 0.325f), new Vector3(-0.135f, 0.07f, 0.39f), new Vector3(-0.07f, 0.185f, 0.41f),
                                   new Vector3(0.07f, 0.185f, 0.41f), new Vector3(0.135f, 0.07f, 0.39f), new Vector3(0.085f, -0.065f, 0.325f) };
            slices.Add(glassEnd);
            var ta = new List<Vector3>(); var tb = new List<Vector3>(); var tglass = new List<Vector3>(); var tbelly = new List<Vector3>();
            for (int i = 0; i + 1 < slices.Count; i++)
            {
                var s0 = slices[i]; var s1 = slices[i + 1];
                bool glass = i == slices.Count - 2;
                for (int j = 0; j < 6; j++)
                {
                    int j2 = (j + 1) % 6;
                    if (!glass && j == 2 && (i == 2 || i == 3)) continue;      // the top plates here are the two doors of the rifle
                    var first = glass ? tglass : j == 5 ? tbelly : ((i + j) % 2 == 0 ? ta : tb);
                    var second = glass ? tglass : j == 5 ? tbelly : ((i + j) % 2 == 0 ? tb : ta);
                    if ((i + j) % 2 == 0)      // the diagonal changes side from one plate to the next
                    {
                        first.Add(s0[j]); first.Add(s0[j2]); first.Add(s1[j2]);
                        second.Add(s0[j]); second.Add(s1[j2]); second.Add(s1[j]);
                    }
                    else
                    {
                        first.Add(s0[j]); first.Add(s0[j2]); first.Add(s1[j]);
                        second.Add(s0[j2]); second.Add(s1[j2]); second.Add(s1[j]);
                    }
                }
            }
            for (int j = 1; j < 5; j++)      // the two ends
            {
                var r0 = slices[0];
                (j % 2 == 0 ? ta : tb).AddRange(new[] { r0[0], r0[j], r0[j + 1] });
                tglass.AddRange(new[] { glassEnd[0], glassEnd[j], glassEnd[j + 1] });
            }
            Facets(_body, "placche chiare", ta, plateA, default, true);
            Facets(_body, "placche scure", tb, plateB, default, true);
            Facets(_body, "vetro", tglass, panel, default, true);
            Facets(_body, "ventre", tbelly, rubber, default, true);
            // the two doors on the back, each hinged on its outer edge, and the dark well the rifle sleeps in
            for (int side = 0; side < 2; side++)
            {
                int jj = side == 0 ? 2 : 3;
                var dt = new List<Vector3>();
                for (int i = 2; i < 4; i++)
                {
                    Vector3 a = slices[i][jj], b = slices[i + 1][jj];
                    Vector3 ca = new Vector3(0f, a.y, a.z), cb = new Vector3(0f, b.y, b.z);
                    dt.AddRange(new[] { a, ca, cb, a, cb, b });
                }
                _door[side] = Facets(_body, "sportello del fucile", dt, side == 0 ? plateA : plateB, slices[2][jj], true);
                _doorAxis[side] = (slices[4][jj] - slices[2][jj]).normalized;
            }
            // what you see through the open doors: the bed the rifle lies on, the two motors of the doors, a cartridge box
            P(PrimitiveType.Cube, _body, "vano del fucile", new Vector3(0f, 0.045f, 0.06f), new Vector3(0.19f, 0.05f, 0.27f), Vector3.zero, dark);
            foreach (float x in new[] { -0.066f, 0.066f })
            {
                P(PrimitiveType.Cylinder, _body, "motore dello sportello", new Vector3(x, 0.115f, 0.06f), new Vector3(0.028f, 0.11f, 0.028f), new Vector3(90, 0, 0), steel);
                P(PrimitiveType.Cube, _body, "staffa del motore", new Vector3(x, 0.09f, 0.06f), new Vector3(0.02f, 0.05f, 0.05f), Vector3.zero, dark);
            }
            P(PrimitiveType.Cube, _body, "serbatoio delle cartucce", new Vector3(0f, 0.085f, -0.035f), new Vector3(0.07f, 0.045f, 0.05f), Vector3.zero, black);
            // the legs hang from two shafts that cross the shell from side to side, so every hip is plainly bolted to the body
            for (int i = 0; i < 4; i += 2)
                P(PrimitiveType.Cylinder, _body, "albero delle anche", new Vector3(0f, Hips[i].y, Hips[i].z), new Vector3(0.045f, Mathf.Abs(Hips[i].x) + 0.01f, 0.045f), new Vector3(0, 0, 90), dark);
            for (int i = 0; i < slices.Count - 1; i++)      // a rivet at every corner where the plates meet
                for (int j = 1; j < 5; j++)
                    P(PrimitiveType.Sphere, _body, "rivetto", slices[i][j], Vector3.one * 0.013f, Vector3.zero, steel);

            // the rifle on a small mount on its back: the mount turns and tilts towards the target
            _head = new GameObject("torretta").transform;
            _head.SetParent(_body, false);
            _head.localPosition = new Vector3(0, 0.105f, 0.05f);
            _head.localScale = Vector3.one * 0.6f;       // a small rifle
            P(PrimitiveType.Cube, _head, "culatta", new Vector3(0, 0, -0.02f), new Vector3(0.085f, 0.085f, 0.22f), Vector3.zero, black);
            P(PrimitiveType.Cylinder, _head, "canna", new Vector3(0, 0.005f, 0.28f), new Vector3(0.05f, 0.20f, 0.05f), new Vector3(90, 0, 0), steel);
            P(PrimitiveType.Cylinder, _head, "freno di bocca", new Vector3(0, 0.005f, 0.46f), new Vector3(0.072f, 0.035f, 0.072f), new Vector3(90, 0, 0), black);
            P(PrimitiveType.Cylinder, _head, "ottica", new Vector3(0, 0.062f, 0.0f), new Vector3(0.034f, 0.075f, 0.034f), new Vector3(90, 0, 0), dark);
            var flashGo = new GameObject("vampa");
            flashGo.transform.SetParent(_head, false);
            flashGo.transform.localPosition = new Vector3(0, 0.005f, 0.55f);
            _flash = flashGo.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.color = new Color(1f, 0.8f, 0.45f);
            _flash.range = 9f;
            _flash.intensity = 0f;
            _tracer = P(PrimitiveType.Cylinder, _root.transform, "tracciante", Vector3.zero, Vector3.one, Vector3.zero, tracerMat);
            _tracer.gameObject.SetActive(false);
            P(PrimitiveType.Cylinder, _head, "colonna", new Vector3(0, -0.13f, -0.02f), new Vector3(0.055f, 0.10f, 0.055f), Vector3.zero, dark);
            // put away, the rifle is not drawn at all
            var parts = _head.GetComponentsInChildren<MeshRenderer>(true);
            _gunParts = new MeshRenderer[parts.Length];
            for (int i = 0; i < parts.Length; i++) { _gunParts[i] = parts[i]; parts[i].enabled = false; }
            _gunState = 0; _gun = 0f; _idleT = 0f;
            // the flame of the shot: a bright tongue ahead of the muzzle and a flat star across it, shown for an instant
            _blast = P(PrimitiveType.Sphere, _head, "vampa del colpo", new Vector3(0, 0.005f, 0.66f), new Vector3(0.16f, 0.16f, 0.42f), Vector3.zero, tracerMat);
            _blastCross = P(PrimitiveType.Sphere, _head, "vampa del colpo, stella", new Vector3(0, 0.005f, 0.53f), new Vector3(0.36f, 0.36f, 0.05f), Vector3.zero, tracerMat);
            _blast.gameObject.SetActive(false); _blastCross.gameObject.SetActive(false);
            _cases.Clear(); _caseVel.Clear(); _caseLife.Clear(); _caseGround.Clear();
            if (_brass == null)
            {
                _brass = Mat(new Color(0.78f, 0.60f, 0.22f));
                if (_brass.HasProperty("_Glossiness")) _brass.SetFloat("_Glossiness", 0.8f);
            }
            FindShotSound();
            // the milling machine lives in a bank of sounds the game does not keep loaded in every region
            foreach (var bank in new[] { "InteractiveObjects", "InteractiveObjects01" }) Sled.LoadBank(bank);

            for (int i = 0; i < 4; i++)
            {
                // flat bars with a round joint at every bend; the rear thigh wears a rounded guard
                _up[i] = P(PrimitiveType.Cube, _root.transform, "coscia", Vector3.zero, Vector3.one, Vector3.zero, steel);
                _mid[i] = P(PrimitiveType.Cube, _root.transform, "gamba", Vector3.zero, Vector3.one, Vector3.zero, steel);
                _low[i] = P(PrimitiveType.Cube, _root.transform, "stinco", Vector3.zero, Vector3.one, Vector3.zero, steel);
                _armor[i] = i >= 2 ? P(PrimitiveType.Sphere, _root.transform, "paracoscia", Vector3.zero, Vector3.one, Vector3.zero, plateA) : null;
                for (int k = 0; k < 3; k++)
                {
                    _disc[i * 3 + k] = P(PrimitiveType.Cylinder, _root.transform, "snodo", Vector3.zero, new Vector3(0.078f, 0.023f, 0.078f), Vector3.zero, dark);
                    _hub[i * 3 + k] = P(PrimitiveType.Cylinder, _root.transform, "perno", Vector3.zero, new Vector3(0.034f, 0.027f, 0.034f), Vector3.zero, steel);
                }
                _foot[i] = P(PrimitiveType.Sphere, _root.transform, "zampa", Vector3.zero, new Vector3(0.055f, 0.04f, 0.085f), Vector3.zero, rubber);
            }

            // the cartridge hatch: the whole shell can be pointed at, like any thing of the game that opens
            _hatch[0] = null;
            try
            {
                int layer = -1;
                foreach (var n in new[] { "InteractiveProp", "Interactive", "Gear", "Container" })
                {
                    layer = LayerMask.NameToLayer(n);
                    if (layer >= 0) break;
                }
                var cc = GameManager.GetPlayerObject()?.GetComponent<CharacterController>();
                for (int k = 0; k < _hatch.Length; k++)
                {
                    bool load = true;
                    var go = new GameObject(load ? "sportello: carica" : "sportello: riprendi");
                    go.transform.SetParent(_body, false);
                    go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                    go.layer = layer < 0 ? 0 : layer;
                    var box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(0.40f, 0.34f, 0.86f);
                    if (cc != null) Physics.IgnoreCollision(cc, box, true);       // you can still walk through the dog
                    var it = go.AddComponent<TimedHoldInteraction>();
                    it.m_DefaultHoverText = new LocalizedString { m_LocalizationID = Lang.T("Cane meccanico", "Mechanical dog") };
                    it.m_DefaultHoldText = new LocalizedString { m_LocalizationID = Lang.T("Cane meccanico", "Mechanical dog") };
                    it.m_DefaultHoldTime = 0.6f;
                    it.HoldTime = 0.6f;
                    it.m_CanInteract = true;
                    if (it.m_EventEntries == null)
                        it.m_EventEntries = new Il2CppSystem.Collections.Generic.List<InteractionEventEntry>();
                    bool side = load;
                    Action<BaseInteraction> done = _ => UseHatch(side);
                    it.AddEventCallback(InteractionEventType.HoldEnd, DelegateSupport.ConvertDelegate<UnityAction<BaseInteraction>>(done));
                    _hatch[k] = it;
                }
            }
            catch (Exception e) { _log?.Warning("dog, hatch: " + e.Message); }

            // what counts as ground or as an obstacle: everything except the player and the layers of things you point at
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

        static bool GroundAt(Vector3 p, out float y, float up = 0.9f, float down = 2.5f)
        {
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * up, Vector3.down, out hit, up + down, _mask, QueryTriggerInteraction.Ignore)) { y = hit.point.y; return true; }
            y = p.y;
            return false;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static void Place(Transform pt, float ahead, float side)
        {
            var f = Flat(pt.forward).normalized;
            var r = new Vector3(f.z, 0, -f.x);
            _pos = pt.position + f * ahead + r * side;
            float y;
            if (GroundAt(new Vector3(_pos.x, pt.position.y, _pos.z), out y, 1.5f, 4f)) _pos.y = y; else _pos.y = pt.position.y;
            _yaw = pt.eulerAngles.y + (ahead > 0 ? 180f : 0f);      // when it appears in front of you it looks at you
            _speed = 0f; _stuck = 0f; _hasGoal = false; _pitch = 0f; _roll = 0f; _bodyY = Stand;
            var rot = Quaternion.Euler(0, _yaw, 0);
            for (int i = 0; i < 4; i++)
            {
                var p = _pos + rot * Rest[i];
                float fy;
                p.y = GroundAt(p, out fy) ? fy : _pos.y;
                _planted[i] = p; _t[i] = -1f;
            }
        }

        // may the dog walk half a metre that way? nothing in front of its chest, and ground at about the same height
        static bool Free(Vector3 dir)
        {
            if (Physics.Raycast(_pos + Vector3.up * 0.30f, dir, 0.85f, _mask, QueryTriggerInteraction.Ignore)) return false;
            float y;
            if (!GroundAt(_pos + dir * 0.6f, out y)) return false;
            return Mathf.Abs(y - _pos.y) < 0.55f;
        }

        // a cylinder primitive (2 high, 1 wide) stretched from a to b
        static void Limb(Transform t, Vector3 a, Vector3 b, float radius)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            t.position = (a + b) * 0.5f;
            t.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
            t.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        }

        // a flat bar (a cube primitive) from a to b: 'thick' across the dog, 'width' seen from its side
        static void Bar(Transform t, Vector3 a, Vector3 b, Vector3 right, float thick, float width, float extra = 0f)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            var up = d / len;
            var fwd = Vector3.Cross(right, up);
            if (fwd.sqrMagnitude < 1e-6f) return;
            t.position = (a + b) * 0.5f;
            t.rotation = Quaternion.LookRotation(fwd.normalized, up);
            t.localScale = new Vector3(thick, len + extra, width);
        }

        public static void OnUpdate(bool inGame)
        {
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    var sf = StateFile;
                    if (sf != null && File.Exists(sf))
                    {
                        var parts = File.ReadAllText(sf).Trim().Split(',');
                        Enabled = parts[0] == "1";
                        if (parts.Length > 2 && int.TryParse(parts[2], out int r)) Rounds = Mathf.Max(0, r);
                        if (parts.Length > 1 && int.TryParse(parts[1], out int md)) Mode = Mathf.Clamp(md, 0, 2);
                        if (parts.Length > 3 && float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rg)) Range = Mathf.Clamp(rg, 5f, 100f);
                        if (parts.Length > 4) Name = parts[4].Trim();
                    }
                }
                catch { }
            }
            if (!inGame) { _hasLast = false; return; }
            Newcomers();
            if (!Enabled) return;
            var pt = GameManager.GetPlayerTransform();
            if (pt == null) return;
            if (_root == null) { Build(); Place(pt, 3.0f, 0.8f); }      // first time, or after a change of scene
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);

            var pp = pt.position;
            float playerSpeed = _hasLast ? Flat(pp - _lastPlayer).magnitude / dt : 0f;
            if (playerSpeed > 60f) playerSpeed = 0f;        // a jump of the player (door, fast travel) is not a speed
            _lastPlayer = pp; _hasLast = true;

            var toPlayer = Flat(pp - _pos);
            float distPlayer = toPlayer.magnitude;
            if (distPlayer > 45f || Mathf.Abs(pp.y - _pos.y) > 12f || _stuck > 6f) { Place(pt, -3.0f, 1.2f); toPlayer = Flat(pp - _pos); distPlayer = toPlayer.magnitude; }

            // where to heel. The spot is chosen while the player walks, not every time the player looks around
            if (!_hasGoal || playerSpeed > 0.4f || distPlayer > 4.5f || distPlayer < 0.9f)
            {
                var f = Flat(pt.forward).normalized;
                var r = new Vector3(f.z, 0, -f.x);
                _goal = pp - f * Back + r * Side;
                _hasGoal = true;
            }
            var to = Flat(_goal - _pos);
            float dist = to.magnitude;
            float top = Mathf.Max(MaxSpeed, playerSpeed * 1.3f);
            float want = dist < 0.30f ? 0f : Mathf.Min(top, dist * 2.2f + 0.4f);
            if (_gunState != 0) want = 0f;        // it stands still for as long as the rifle is out
            if (_speed < 0.05f && dist < 0.7f) want = 0f;                 // once it has stopped it does not fidget for a few centimetres
            _speed = Mathf.MoveTowards(_speed, want, (want > _speed ? 10f : 16f) * dt);

            if (_speed > 0.02f && dist > 0.01f)
            {
                var dir = to / dist;
                bool found = Free(dir);
                if (!found)
                {
                    foreach (float a in new[] { 35f, -35f, 70f, -70f, 110f, -110f })
                    {
                        var d2 = Quaternion.Euler(0, a * _sideSign, 0) * dir;
                        if (Free(d2)) { dir = d2; found = true; if (a < 0) _sideSign = -_sideSign; break; }
                    }
                }
                if (found)
                {
                    _moveDir = Vector3.Slerp(_moveDir, dir, dt * 10f).normalized;
                    _pos += _moveDir * _speed * dt;
                    float y;
                    if (GroundAt(_pos, out y)) _pos.y = Mathf.Lerp(_pos.y, y, dt * 14f);
                    _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(_moveDir.x, _moveDir.z) * Mathf.Rad2Deg, 420f * dt);
                    _stuck = Mathf.Max(0f, _stuck - dt);
                }
                else { _speed = 0f; if (distPlayer > 8f) _stuck += dt; }
            }
            else if (distPlayer > 0.5f)      // at heel: it turns slowly to face the way the player faces
            {
                _yaw = Mathf.MoveTowardsAngle(_yaw, pt.eulerAngles.y, 60f * dt);
            }

            Legs(dt);
            Pose(dt, pt, distPlayer);
            try { Hatch(); } catch (Exception e) { _log?.Warning("dog, hatch: " + e.Message); }
            try { Hunt(dt); }
            catch (Exception e) { _target = null; _log?.Warning("dog, hunt: " + e.Message); }
            try { DogSparks.OnUpdate(dt); }
            catch (Exception e) { _log?.Warning("dog, sparks: " + e.Message); }
        }

        static void Legs(float dt)
        {
            var rot = Quaternion.Euler(0, _yaw, 0);
            float stepDur = Mathf.Lerp(0.22f, 0.09f, Mathf.Clamp01(_speed / 8f));
            float trigger = Mathf.Max(0.05f, Mathf.Min(0.26f, _speed * stepDur * 0.6f));
            _lift = Mathf.Lerp(0.07f, 0.14f, Mathf.Clamp01(_speed / 6f));
            var vel = _moveDir * _speed;
            for (int i = 0; i < 4; i++)
            {
                if (_t[i] >= 0f)
                {
                    _t[i] += dt / _dur[i];
                    if (_t[i] >= 1f) { _planted[i] = _to[i]; _t[i] = -1f; }
                    continue;
                }
                var rest = _pos + rot * Rest[i];
                float err = Flat(_planted[i] - rest).magnitude;
                if (err < trigger) continue;
                // the two diagonals take turns: a foot leaves the ground only when the other pair is coming down (or it would be dragged)
                int pair = (i == 0 || i == 3) ? 0 : 1;
                bool otherUp = false;
                for (int k = 0; k < 4; k++)
                    if (((k == 0 || k == 3) ? 0 : 1) != pair && _t[k] >= 0f && _t[k] < 0.55f) otherUp = true;
                if (otherUp && err < 0.34f) continue;
                var lead = vel * stepDur * 1.5f;
                if (lead.magnitude > 0.28f) lead = lead.normalized * 0.28f;
                var dest = rest + lead;
                float y;
                dest.y = GroundAt(new Vector3(dest.x, _pos.y, dest.z), out y) ? y : _pos.y;
                _from[i] = _planted[i]; _to[i] = dest; _t[i] = 0f; _dur[i] = stepDur;
            }
        }

        static Vector3 FootNow(int i)
        {
            if (_t[i] < 0f) return _planted[i];
            float t = Mathf.SmoothStep(0f, 1f, _t[i]);
            return Vector3.Lerp(_from[i], _to[i], t) + Vector3.up * Mathf.Sin(Mathf.PI * _t[i]) * _lift;
        }

        static void Pose(float dt, Transform player, float distPlayer)
        {
            var feet = new Vector3[4];
            float front = 0f, rear = 0f, left = 0f, right = 0f;
            for (int i = 0; i < 4; i++)
            {
                feet[i] = FootNow(i);
                float gy = _t[i] < 0f ? _planted[i].y : Mathf.Lerp(_from[i].y, _to[i].y, _t[i]);
                if (i < 2) front += gy * 0.5f; else rear += gy * 0.5f;
                if (i % 2 == 0) left += gy * 0.5f; else right += gy * 0.5f;
            }
            float baseY = (front + rear) * 0.5f;
            float bob = _speed > 0.1f ? Mathf.Sin(Time.time * (8f + _speed * 2.5f)) * 0.012f : Mathf.Sin(Time.time * 1.6f) * 0.004f;
            float stand = Stand - Mathf.Clamp01(_speed / 8f) * 0.05f;
            _bodyY = Mathf.Lerp(_bodyY, stand + bob, dt * 10f);
            _pitch = Mathf.Lerp(_pitch, -Mathf.Atan2(front - rear, 0.5f) * Mathf.Rad2Deg, dt * 8f);
            _roll = Mathf.Lerp(_roll, Mathf.Atan2(right - left, 0.33f) * Mathf.Rad2Deg, dt * 8f);
            _body.position = new Vector3(_pos.x, baseY + _bodyY, _pos.z);
            _body.rotation = Quaternion.Euler(_pitch, _yaw, _roll);

            var yawRot = Quaternion.Euler(0, _yaw, 0);
            var axis = _body.right;
            var across = Quaternion.FromToRotation(Vector3.up, axis);
            for (int i = 0; i < 4; i++)
            {
                var hip = _body.TransformPoint(Hips[i]);
                var foot = feet[i] + Vector3.up * FootR;
                var shin = yawRot * LowDir[i < 2 ? 0 : 1] * Low[i];
                var ankle = foot + shin;
                float U = Upper[i], M = Mid[i];
                var d = ankle - hip;
                float len = d.magnitude;
                float reach = U + M - 0.01f;
                if (len > reach) { ankle = hip + d / len * reach; foot = ankle - shin; d = ankle - hip; len = reach; }
                var dir = len > 1e-4f ? d / len : Vector3.down;
                len = Mathf.Max(len, Mathf.Abs(U - M) + 0.02f);
                float cosA = Mathf.Clamp((U * U + len * len - M * M) / (2f * U * len), -1f, 1f);
                float sinA = Mathf.Sqrt(1f - cosA * cosA);
                // front legs fold backwards at the elbow, rear legs forwards at the knee: the Z of the machine
                var bend = i < 2 ? -_body.forward : _body.forward;
                bend = (bend - dir * Vector3.Dot(bend, dir)).normalized;
                var knee = hip + dir * (U * cosA) + bend * (U * sinA);
                Bar(_up[i], hip, knee, axis, 0.030f, i < 2 ? 0.060f : 0.075f);
                Bar(_mid[i], knee, ankle, axis, 0.030f, 0.055f);
                Bar(_low[i], ankle, foot, axis, 0.028f, 0.048f);
                if (_armor[i] != null)
                {
                    var side = axis * (Hips[i].x > 0 ? 0.012f : -0.012f);
                    Bar(_armor[i], hip + side, Vector3.Lerp(hip, knee, 0.92f) + side, axis, 0.075f, 0.155f, 0.10f);
                }
                var joints = new[] { hip, knee, ankle };
                for (int k = 0; k < 3; k++)
                {
                    _disc[i * 3 + k].position = joints[k]; _disc[i * 3 + k].rotation = across;
                    _hub[i * 3 + k].position = joints[k]; _hub[i * 3 + k].rotation = across;
                }
                _foot[i].position = foot;
                _foot[i].rotation = yawRot;
            }

            // the doors open first, then the rifle comes up between them
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_gun / 0.45f));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_gun - 0.3f) / 0.7f));
            for (int k = 0; k < 2; k++)
                if (_door[k] != null) _door[k].localRotation = Quaternion.AngleAxis((k == 0 ? 105f : -105f) * open, _doorAxis[k]);
            bool shown = _gun > 0.01f;
            for (int k = 0; k < _gunParts.Length; k++)
                if (_gunParts[k] != null && _gunParts[k].enabled != shown) _gunParts[k].enabled = shown;

            // the rifle follows the target only once it is out; otherwise it lies along the back, pointing ahead
            Quaternion wantRot = _body.rotation;
            if (_target != null && _gunState == 2)
            {
                var d = AimPoint(_target) - _head.position;
                if (d.sqrMagnitude > 0.01f) wantRot = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            _head.rotation = Quaternion.RotateTowards(_head.rotation, wantRot, AimSpeed * dt);
            Cases(dt);
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 0.5f);
            _head.localPosition = new Vector3(0, Mathf.Lerp(0.105f, 0.285f, rise), 0.05f - _kick);
            if (_flashT > 0f)
            {
                _flashT -= dt;
                if (_flashT <= 0f)
                {
                    _flash.intensity = 0f; _tracer.gameObject.SetActive(false);
                    if (_blast != null) { _blast.gameObject.SetActive(false); _blastCross.gameObject.SetActive(false); }
                }
            }
        }

        // ------------------------------------------------------------------ the rifle

        // the sound of the game's own hunting rifle: its name is read from the rifle itself
        static void FindShotSound()
        {
            // the rifle of the game does not tell the name of its sound: the game's own list of sounds has it
            _shotEvent = "Play_RifleFire"; _shotInfo = _shotEvent;
            if (_shotEvent.Length > 0) return;
            try
            {
                var gi = GearItem.InstantiateGearItem("GEAR_Rifle");
                if (gi == null) { _shotInfo = "rifle not found"; return; }
                try
                {
                    var gun = gi.m_GunItem;
                    if (gun != null && gun.m_FireAudio != null) _shotEvent = gun.m_FireAudio.Name ?? "";
                }
                finally { gi.gameObject.SetActive(false); UnityEngine.Object.Destroy(gi.gameObject); }
                _shotInfo = _shotEvent.Length > 0 ? _shotEvent : "the rifle does not tell its sound";
            }
            catch (Exception e) { _shotInfo = "error: " + e.Message; }
            _log?.Msg("dog, shot sound: " + _shotInfo);
        }

        static bool IsBird(BaseAi ai)
        {
            try { return ai.TryCast<Il2CppTLD.AI.AiPtarmigan>() != null; } catch { return false; }
        }

        static readonly Dictionary<string, Func<string>> Names = new Dictionary<string, Func<string>>
        {
            ["ptarmigan"] = () => Lang.T("pernici", "ptarmigans"), ["rabbit"] = () => Lang.T("conigli", "rabbits"), ["stag"] = () => Lang.T("cervi", "stags"),
            ["doe"] = () => Lang.T("cerve", "does"), ["wolf"] = () => Lang.T("lupi", "wolves"), ["wolf_grey"] = () => Lang.T("lupi grigi", "grey wolves"),
            ["bear"] = () => Lang.T("orsi", "bears"), ["moose"] = () => Lang.T("alci", "moose"), ["cougar"] = () => Lang.T("puma", "cougars"),
        };

        static bool IsKind(BaseAi ai, string kind)
        {
            var t = ai.m_AiSubType;
            return kind == "all" || (kind == "bear" && t == AiSubType.Bear) || (kind == "moose" && t == AiSubType.Moose) || (kind == "cougar" && t == AiSubType.Cougar)
                || (kind == "rabbit" && t == AiSubType.Rabbit) || ((kind == "stag" || kind == "doe") && t == AiSubType.Stag) || ((kind == "wolf" || kind == "wolf_grey") && t == AiSubType.Wolf);
        }

        /// <summary>The living animals of one kind in the scene: where each is, seen from the survivor, and whether it can be seen at all.</summary>
        public static List<Dictionary<string, object>> Animals(string kind)
        {
            var o = new List<Dictionary<string, object>>();
            try
            {
                var pt = GameManager.GetPlayerTransform();
                var list = BaseAiManager.m_BaseAis;
                if (list == null || pt == null) return o;
                for (int i = 0; i < list.Count; i++)
                {
                    var ai = list[i];
                    if (ai == null || ai.gameObject == null || !IsKind(ai, kind)) continue;
                    var d = ai.transform.position - pt.position;
                    int shown = 0, all = 0;
                    try { foreach (var r in ai.GetComponentsInChildren<Renderer>(true)) { if (r == null) continue; all++; if (r.enabled && r.gameObject.activeInHierarchy) shown++; } } catch { }
                    o.Add(new Dictionary<string, object>
                    {
                        ["name"] = ai.gameObject.name, ["mode"] = ai.GetAiMode().ToString(), ["active"] = ai.gameObject.activeInHierarchy,
                        ["flat"] = Math.Round(new Vector2(d.x, d.z).magnitude, 1), ["higher"] = Math.Round(d.y, 1), ["renderers"] = shown + "/" + all,
                    });
                }
            }
            catch (Exception e) { _log?.Warning("animals, list: " + e.Message); }
            return o;
        }

        /// <summary>Take the living animals of one kind out of the scene, the game's own way.</summary>
        public static int RemoveAnimals(string kind)
        {
            int n = 0;
            try
            {
                var list = BaseAiManager.m_BaseAis;
                var gone = new List<BaseAi>();
                if (list != null) for (int i = 0; i < list.Count; i++) { var ai = list[i]; if (ai != null && ai.gameObject != null && ai.GetAiMode() != AiMode.Dead && IsKind(ai, kind)) gone.Add(ai); }
                foreach (var ai in gone) { try { ai.Despawn(); n++; } catch (Exception e) { _log?.Warning("animals, removal: " + e.Message); } }
            }
            catch (Exception e) { _log?.Warning("animals, removal: " + e.Message); }
            return n;
        }

        static void SpawnOne(string kind)
        {
            switch (kind)
            {
                case "ptarmigan": ConsoleManager.CONSOLE_spawn_ptarmigan(); break;
                case "rabbit": ConsoleManager.CONSOLE_spawn_rabbit(); break;
                case "stag": ConsoleManager.CONSOLE_spawn_stag(); break;
                case "doe": ConsoleManager.CONSOLE_spawn_doe(); break;
                case "wolf": ConsoleManager.CONSOLE_spawn_wolf(); break;
                case "wolf_grey": ConsoleManager.CONSOLE_spawn_wolf_grey(); break;
                case "bear": ConsoleManager.CONSOLE_spawn_bear(); break;
                case "moose": ConsoleManager.CONSOLE_spawn_moose(); break;
                case "cougar": ConsoleManager.CONSOLE_spawn_cougar(); break;
            }
        }

        public static bool KnowsAnimal(string kind) => Names.ContainsKey(kind);

        // the game brings the animals in a moment after the command: for a couple of seconds every newcomer is counted and
        // moved to its own spot, some twenty metres ahead of the player
        static readonly HashSet<int> _known = new HashSet<int>();
        static float _spawnUntil;
        static int _spawnMade;
        static string _spawnKind = "";
        static Vector3 _spawnCentre;
        public static float SpawnDistance = 22f, SpawnSpread = 7f;

        /// <summary>Release some animals in front of the player with the game's own test commands, a few metres apart.</summary>
        public static int Spawn(string kind, int n)
        {
            int asked = 0;
            try
            {
                _known.Clear();
                var list = BaseAiManager.m_BaseAis;
                if (list != null) for (int i = 0; i < list.Count; i++) if (list[i] != null) _known.Add(list[i].GetInstanceID());
                var pt = GameManager.GetPlayerTransform();
                var f = Flat(pt.forward).normalized;
                _spawnCentre = pt.position + f * SpawnDistance;
                _spawnKind = kind; _spawnMade = 0; _spawnUntil = Time.time + 2.5f;
                for (int k = 0; k < n; k++)
                {
                    try { SpawnOne(kind); asked++; }
                    catch (Exception e) { _log?.Warning("animals, " + kind + ": " + e.Message); break; }
                }
                Newcomers();
            }
            catch (Exception e) { _log?.Warning("animals, " + kind + ": " + e.Message); }
            return asked;
        }

        static void Newcomers()
        {
            if (_spawnUntil <= 0f) return;
            try
            {
                var list = BaseAiManager.m_BaseAis;
                if (list != null)
                    for (int i = 0; i < list.Count; i++)
                    {
                        var ai = list[i];
                        if (ai == null || !_known.Add(ai.GetInstanceID())) continue;
                        _spawnMade++;
                        var p = _spawnCentre + new Vector3(UnityEngine.Random.Range(-SpawnSpread, SpawnSpread), 0f, UnityEngine.Random.Range(-SpawnSpread, SpawnSpread));
                        float y;
                        if (!GroundAt(p, out y, 8f, 20f)) continue;        // no ground there: it stays where the game put it
                        p.y = y;
                        bool moved = false;
                        try
                        {
                            var agent = ai.GetComponent<UnityEngine.AI.NavMeshAgent>();
                            if (agent != null && agent.enabled) moved = agent.Warp(p);
                        }
                        catch { }
                        if (!moved) ai.transform.position = p;
                    }
            }
            catch (Exception e) { _log?.Warning("animals, arrival: " + e.Message); }
            if (Time.time > _spawnUntil)
            {
                _spawnUntil = 0f;
                Say(_spawnMade > 0 ? Lang.T("Sono comparsi " + _spawnMade + " " + Names[_spawnKind]() + " davanti a te.", _spawnMade + " " + Names[_spawnKind]() + " appeared in front of you.")
                                    : Lang.T("Il gioco non ha fatto comparire nessun animale.", "The game did not make any animal appear."));
            }
        }

        static string NameOf(AiSubType t) =>
            t == AiSubType.Wolf ? Lang.T("un lupo", "a wolf") : t == AiSubType.Bear ? Lang.T("un orso", "a bear") : t == AiSubType.Moose ? Lang.T("un alce", "a moose") : t == AiSubType.Stag ? Lang.T("un cervo", "a deer") :
            t == AiSubType.Rabbit ? Lang.T("un coniglio", "a rabbit") : t == AiSubType.Cougar ? Lang.T("un puma", "a cougar") : Lang.T("un animale", "an animal");

        static string Cartridges(int n) => n == 1 ? Lang.T("1 cartuccia", "1 cartridge") : n + Lang.T(" cartucce", " cartridges");

        // loose rifle cartridges in the backpack
        internal static int InBackpack(List<GearItem> found)
        {
            int n = 0;
            var list = GameManager.GetInventoryComponent().m_Items;
            for (int i = 0; i < list.Count; i++)
            {
                var gi = list[i] == null ? null : list[i].m_GearItem;
                if (gi == null || gi.name == null || !(gi.name.StartsWith(Cartridge) || gi.name.StartsWith(CartridgeBox))) continue;      // loose or in their box
                var st = gi.m_StackableItem;
                n += st != null ? Mathf.Max(1, st.m_Units) : 1;
                found?.Add(gi);
            }
            return n;
        }

        // every frame: what the dog says when you point at it, and the fallback if the game does not raise its event
        static void Hatch()
        {
            int have = InBackpack(null);
            for (int k = 0; k < _hatch.Length; k++)
            {
                var it = _hatch[k];
                if (it == null) continue;
                it.HoverText = Lang.T("Carica le cartucce", "Load cartridges")
                    + Lang.T(" (dentro: " + Rounds + " di " + Capacity + ", nello zaino: " + have + ")", " (inside: " + Rounds + " of " + Capacity + ", in backpack: " + have + ")");
                it.HoldText = Lang.T("Apro lo sportello…", "Opening the hatch…");
                bool active = it.m_IsHoldActive;
                if (active) _hatchProg[k] = it.NormalizedProgress;
                else if (_hatchWas[k] && _hatchProg[k] >= 0.97f) UseHatch(k == 0);
                if (!active && !_hatchWas[k]) _hatchProg[k] = 0f;
                _hatchWas[k] = active;
            }
        }

        public static string KillInfo = "";

        /// <summary>Kill an animal the way a bullet does. The timberwolves of Blackrock choose how they fall from where they
        /// were hit (side and part of the body): killed with damage alone they died standing. So the hit is described to the
        /// animal first, with one of its own hit zones, and only then the damage is given.</summary>
        public static void Kill(BaseAi ai, Vector3 from)
        {
            if (ai == null) return;
            var at = ai.transform.position + Vector3.up * 0.5f;
            string how = "";
            try
            {
                LocalizedDamage zone = null;
                foreach (var ld in ai.GetComponentsInChildren<LocalizedDamage>(true))
                {
                    if (ld == null) continue;
                    if (zone == null) zone = ld;
                    if (ld.m_BodyPart == BodyPart.torso) { zone = ld; break; }
                }
                if (zone != null) { at = zone.transform.position; ai.SetupDamageForAnim(at, from, zone); how = "zone " + zone.m_BodyPart; }
            }
            catch (Exception e) { how = "zone: " + e.Message; }
            if (how.Length == 0 || how.StartsWith("zone:"))
            {
                try
                {
                    bool left = Vector3.Dot(ai.transform.right, from - ai.transform.position) < 0f;
                    ai.SetDamageImpactParameter(left ? BaseAi.DamageSide.DamageSideLeft : BaseAi.DamageSide.DamageSideRight, (int)BodyPart.torso, BaseAi.SetupDamageParamsOptions.None);
                    how += " side";
                }
                catch (Exception e) { how += " side: " + e.Message; }
            }
            ai.ApplyDamage(ai.m_MaxHP * 10f + 1000f, DamageSource.Player, "");
            try { ai.AnimSetBool(ai.m_AnimParameter_Dead, true); } catch { }
            KillInfo = ai.name + ": " + how + ", mode " + ai.GetAiMode();
        }

        /// <summary>The dog leaves (the triple whistle).</summary>
        public static void SendAway()
        {
            if (Time.unscaledTime - _lastAction < 0.6f) return;
            _lastAction = Time.unscaledTime;
            if (Enabled) Show(false);
        }

        /// <summary>Open the game's own "how many" window: cartridges from the backpack into the dog (load) or back.</summary>
        public static void UseHatch(bool load)
        {
            if (Time.unscaledTime - _lastAction < 0.6f) return;      // the event and the fallback may both fire
            _lastAction = Time.unscaledTime;
            // the game's own "how many" window (base game: the train's transfer window of the DLC is not used)
            try
            {
                var found = new List<GearItem>();
                int max = load ? Mathf.Min(InBackpack(found), Room) : Rounds;
                if (load && max <= 0 && Room <= 0) { Say(Who + Lang.T(" è pieno: " + Capacity + " cartucce.", " is full: " + Capacity + " cartridges.")); return; }
                if (max <= 0) { Say(load ? Lang.T("Nello zaino non hai cartucce da fucile.", "You have no rifle cartridges in your backpack.") : Who + Lang.T(" è scarico.", " is empty.")); return; }
                if (max == 1) { Move(load, 1); return; }
                GearItem shown = found.Count > 0 ? found[0] : null;
                if (shown == null)
                {
                    if (_sample == null)
                    {
                        _sample = GearItem.InstantiateGearItem(Cartridge);
                        if (_sample != null) _sample.gameObject.SetActive(false);
                    }
                    shown = _sample;
                }
                if (shown == null) { Move(load, max); return; }
                var panel = InterfaceManager.LoadPanel<Panel_PickUnits>();
                if (panel == null) { Move(load, max); return; }
                Action<int> picked = n => Move(load, n);
                panel.SetGearItemForGenericTransfer(shown, max, DelegateSupport.ConvertDelegate<Il2CppSystem.Action<int>>(picked));
                panel.Enable(true);
            }
            catch (Exception e)
            {
                _log?.Warning("dog, cartridge window: " + e);
                Say(Lang.T("La finestra del gioco non si è aperta: riprova.", "The game's window did not open: try again."));
            }
        }

        internal static void Move(bool load, int n)
        {
            try
            {
                if (n <= 0) return;
                if (load)
                {
                    var found = new List<GearItem>();
                    n = Mathf.Min(Mathf.Min(n, InBackpack(found)), Room);
                    if (n <= 0) { Say(Room <= 0 ? Who + Lang.T(" è pieno: " + Capacity + " cartucce.", " is full: " + Capacity + " cartridges.") : Lang.T("Nello zaino non hai cartucce da fucile.", "You have no rifle cartridges in your backpack.")); return; }
                    var inv = GameManager.GetInventoryComponent();
                    int left = n;
                    foreach (var gi in found)
                    {
                        if (left <= 0) break;
                        var st = gi.m_StackableItem;
                        int units = st != null ? Mathf.Max(1, st.m_Units) : 1;
                        if (units <= left) { inv.DestroyGear(gi.gameObject); left -= units; }
                        else { st.m_Units = units - left; left = 0; }
                    }
                    n -= left;
                    if (n <= 0) return;
                    Rounds += n;
                    SaveState();
                    Say(Lang.T("Hai caricato " + Cartridges(n) + (string.IsNullOrEmpty(Name) ? " nel cane meccanico" : " a " + Name) + ": ora ne ha " + Rounds + " di " + Capacity + ".",
                              "You loaded " + Cartridges(n) + " into " + (string.IsNullOrEmpty(Name) ? "the mechanical dog" : Name) + ": it now holds " + Rounds + " of " + Capacity + "."));
                }
                else
                {
                    n = Mathf.Min(n, Rounds);
                    if (n <= 0) return;
                    var back = GameManager.GetPlayerManagerComponent().AddItemCONSOLE(Cartridge, n, 1f);
                    if (back == null) { Say(Lang.T("Il gioco non ha restituito le cartucce: restano nel cane.", "The game did not give the cartridges back: they stay in the dog.")); return; }
                    Rounds -= n;
                    if (Rounds <= 0) _target = null;
                    SaveState();
                    Say(Lang.T("Hai ripreso " + Cartridges(n) + (Rounds > 0 ? ": dentro ne restano " + Rounds + "." : ": " + who + " non spara più."),
                              "You took back " + Cartridges(n) + (Rounds > 0 ? ": " + Rounds + " left inside." : ": " + who + " will not shoot any more.")));
                }
            }
            catch (Exception e) { _log?.Warning("dog, cartridges: " + e); }
        }

        static bool Wanted(BaseAi ai)
        {
            if (ai == null || ai.GetAiMode() == AiMode.Dead) return false;
            if (Mode == 2) return false;
            var t = ai.m_AiSubType;
            if (Mode == 1 && t != AiSubType.Wolf && t != AiSubType.Bear && t != AiSubType.Cougar) return false;
            return true;
        }

        static Vector3 AimPoint(BaseAi ai)
        {
            var t = ai.m_AiSubType;
            float h = t == AiSubType.Moose ? 1.3f : t == AiSubType.Bear ? 0.9f : t == AiSubType.Stag ? 0.9f : t == AiSubType.Rabbit ? 0.15f : IsBird(ai) ? 0.12f : 0.5f;
            return ai.transform.position + Vector3.up * h;
        }

        static bool Sees(Vector3 from, Vector3 to)
        {
            if (!NeedsSight) return true;
            var d = to - from;
            float len = d.magnitude;
            if (len < 1.5f) return true;
            // the animals are not in the mask: only the world can be in the way. The last metre is the animal's own ground
            return !Physics.Raycast(from, d / len, len - 1.0f, _mask, QueryTriggerInteraction.Ignore);
        }

        // a spent case leaves the breech to the right, tumbling; where it lands it becomes a real spent case of the game
        static void Eject()
        {
            try
            {
                var t = P(PrimitiveType.Cylinder, _root.transform, "bossolo", Vector3.zero, new Vector3(0.016f, 0.032f, 0.016f), Vector3.zero, _brass);
                t.position = _head.TransformPoint(new Vector3(0.06f, 0.03f, -0.03f));
                t.rotation = _head.rotation * Quaternion.Euler(90, 0, 0);
                _cases.Add(t);
                _caseVel.Add(_head.right * UnityEngine.Random.Range(1.6f, 2.5f) + Vector3.up * UnityEngine.Random.Range(1.8f, 2.7f) - _head.forward * UnityEngine.Random.Range(0.2f, 0.9f));
                _caseLife.Add(8f);
                _caseGround.Add(_pos.y + 0.012f);
            }
            catch (Exception e) { _log?.Warning("dog, casing: " + e.Message); }
        }

        static void Cases(float dt)
        {
            for (int i = _cases.Count - 1; i >= 0; i--)
            {
                var t = _cases[i];
                _caseLife[i] -= dt;
                if (t == null || _caseLife[i] <= 0f)
                {
                    if (t != null) UnityEngine.Object.Destroy(t.gameObject);
                    _cases.RemoveAt(i); _caseVel.RemoveAt(i); _caseLife.RemoveAt(i); _caseGround.RemoveAt(i);
                    continue;
                }
                var v = _caseVel[i];
                if (v == Vector3.zero) continue;         // it lies on the snow
                v.y -= 9.8f * dt;
                var pos = t.position + v * dt;
                t.Rotate(900f * dt, 300f * dt, 0f, Space.Self);
                if (pos.y <= _caseGround[i] && v.y < 0f)
                {
                    pos.y = _caseGround[i];
                    if (v.y < -1.2f) v = new Vector3(v.x * 0.35f, -v.y * 0.25f, v.z * 0.35f);      // one small bounce
                    else
                    {
                        // it has come to rest: from here on it is one of the game's own spent rifle cases, lying on the ground
                        // to be picked up, exactly like those the hunting rifle leaves. It stays there and is saved with the world
                        v = Vector3.zero;
                        float gy;
                        if (GroundAt(pos, out gy, 0.5f, 1.5f)) pos.y = gy + 0.008f;
                        GearItem real = null;
                        try { real = GearItem.InstantiateGearItem(Casing); } catch (Exception e) { _log?.Warning("dog, real casing: " + e.Message); }
                        if (real != null)
                        {
                            real.transform.position = pos;
                            real.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                            _casesLeft++;
                            UnityEngine.Object.Destroy(t.gameObject);
                            _cases.RemoveAt(i); _caseVel.RemoveAt(i); _caseLife.RemoveAt(i); _caseGround.RemoveAt(i);
                            continue;
                        }
                        t.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);      // the game gave none: the brass one stays a while
                    }
                }
                t.position = pos;
                _caseVel[i] = v;
            }
        }

        // the sound of the motors that move the rifle; null only stops the one that is playing
        static void GunSound(string ev)
        {
            try
            {
                if (_gunSnd != 0) { try { GameAudioManager.StopPlayingID(ref _gunSnd, 300); } catch { } _gunSnd = 0; }
                if (string.IsNullOrEmpty(ev)) return;
                uint id = 0;
                try { id = GameAudioManager.PlaySoundWithPositionTracking(ev, _body.gameObject, null, default); } catch { }
                if (id == 0) { var pl = GameManager.GetPlayerObject(); if (pl != null) id = GameAudioManager.PlaySound(ev, pl); }
                _gunSnd = id;
                _gunSndInfo = ev + (id != 0 ? " ok" : " (does not play)");
            }
            catch (Exception e) { _gunSndInfo = ev + ": " + e.Message; }
        }

        static void Hunt(float dt)
        {
            _cool -= dt; _scan -= dt;
            if (_target != null && (!Wanted(_target) || (_target.transform.position - _body.position).magnitude > Range + 3f)) _target = null;
            bool armed = Mode != 2 && Rounds > 0;
            if (!armed) _target = null;
            var muzzle = _head.position;
            if (armed && _scan <= 0f)
            {
                _scan = 0.25f;
                BaseAi best = null;
                float bestD = Range;
                var list = BaseAiManager.m_BaseAis;
                if (list != null)
                    for (int i = 0; i < list.Count; i++)
                    {
                        var ai = list[i];
                        if (!Wanted(ai)) continue;
                        float d = (ai.transform.position - _body.position).magnitude;
                        if (d >= bestD) continue;
                        if (!Sees(muzzle, AimPoint(ai))) continue;
                        best = ai; bestD = d;
                    }
                _target = best;
            }
            switch (_gunState)
            {
                case 0:
                    if (_target != null) { _gunState = 1; GunSound(DeploySound); }
                    break;
                case 1:
                    _gun += dt / Mathf.Max(0.1f, DeployTime);
                    if (_gun >= 1f) { _gun = 1f; _gunState = 2; _idleT = 0f; GunSound(LockSound); }
                    break;
                case 2:
                    if (_target != null) _idleT = 0f;
                    else if ((_idleT += dt) >= WaitTime) { _gunState = 3; GunSound(UnlockSound); }
                    break;
                case 3:
                    _gun -= dt / Mathf.Max(0.1f, RetractTime);
                    if (_target != null) { _gunState = 1; GunSound(DeploySound); }
                    else if (_gun <= 0f) { _gun = 0f; _gunState = 0; GunSound(RetractSound); }
                    break;
            }
            if (_gunState != 2 || _target == null || _cool > 0f) return;
            var aim = AimPoint(_target);
            var dir = (aim - muzzle).normalized;
            if (Vector3.Angle(_head.forward, dir) > 4f) return;        // still turning the rifle
            // fire: one cartridge a shot
            _cool = Reload;
            Rounds--;
            SaveState();
            var kind = _target.m_AiSubType;
            bool bird = IsBird(_target);
            float dist = (aim - muzzle).magnitude;
            var tip = _head.TransformPoint(new Vector3(0, 0.005f, 0.50f));
            Limb(_tracer, tip, aim, 0.012f);
            _tracer.gameObject.SetActive(true);
            _flash.intensity = 6f;
            _flashT = 0.07f;
            _kick = 0.05f;
            if (_blast != null)       // never twice the same flame
            {
                float k = UnityEngine.Random.Range(0.8f, 1.25f);
                _blast.localScale = new Vector3(0.16f * k, 0.16f * k, 0.42f * UnityEngine.Random.Range(0.8f, 1.3f));
                _blastCross.localScale = new Vector3(0.36f * k, 0.36f * k, 0.05f);
                _blastCross.localEulerAngles = new Vector3(0, 0, UnityEngine.Random.Range(0f, 90f));
                _blast.gameObject.SetActive(true); _blastCross.gameObject.SetActive(true);
            }
            Eject();
            try { DogSparks.Lightning(tip, aim); } catch { }
            try
            {
                uint id = 0;
                if (_shotEvent.Length > 0)
                {
                    try { id = GameAudioManager.PlaySoundWithPositionTracking(_shotEvent, _body.gameObject, null, default); } catch { }
                    if (id == 0) { var pl = GameManager.GetPlayerObject(); if (pl != null) id = GameAudioManager.PlaySound(_shotEvent, pl); }
                    _shotInfo = _shotEvent + (id != 0 ? " ok" : " (does not play)");
                }
            }
            catch { }
            try
            {
                Kill(_target, muzzle);
                _kills++;
                Say(Lang.T("Il cane ha abbattuto ", "The dog brought down ") + (bird ? Lang.T("una pernice", "a ptarmigan") : NameOf(kind)) + Lang.T(" a ", " at ") + dist.ToString("0") + " m.");
            }
            catch (Exception e) { _log?.Warning("dog, shot: " + e.Message); }
            _target = null;
            _scan = 0f;
            if (Rounds <= 0) Say(Who + Lang.T(" ha finito le cartucce.", " is out of cartridges."));
        }

        static readonly string[] ModeNames = { "shoots every animal", "shoots only predators (wolves, bears, cougars)", "holds fire" };

        static void SaveState()
        {
            try { var sf = StateFile; if (sf != null) File.WriteAllText(sf, (Enabled ? "1" : "0") + "," + Mode + "," + Rounds + "," + Range.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "," + Name); } catch { }
        }

        public static void Show(bool on)
        {
            Enabled = on;
            SaveState();
            for (int k = 0; k < _hatch.Length; k++) { _hatchWas[k] = false; _hatchProg[k] = 0f; }      // nothing half-held is left over from the last time
            if (!on)
            {
                DogSparks.Stop();
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null; _target = null;
                Say(Who + Lang.T(" si è spento ed è andato via.", " shut down and walked off."));
            }
            else Say(Who + Lang.T(" è con te: " + (Rounds > 0 ? Cartridges(Rounds) + " dentro" : "scarico, puntalo e tieni premuto per caricare le cartucce") + ".",
                                  " is with you: " + (Rounds > 0 ? Cartridges(Rounds) + " inside" : "empty, point at it and hold to load cartridges") + "."));
        }

        public static Dictionary<string, object> Status()
        {
            var d = new Dictionary<string, object> { ["enabled"] = Enabled, ["built"] = _root != null, ["speed"] = Math.Round(_speed, 2), ["max_speed"] = MaxSpeed, ["back"] = Back, ["side"] = Side, ["stuck"] = Math.Round(_stuck, 1),
                ["mode"] = Mode, ["rounds"] = Rounds, ["cases_left"] = _casesLeft, ["gun_state"] = _gunState, ["gun"] = Math.Round(_gun, 2), ["gun_sound"] = _gunSndInfo, ["deploy_sound"] = DeploySound, ["retract_sound"] = RetractSound, ["lock_sound"] = LockSound, ["unlock_sound"] = UnlockSound, ["range"] = Range, ["reload"] = Reload, ["needs_sight"] = NeedsSight, ["kills"] = _kills, ["kill_info"] = KillInfo, ["spawned"] = _spawnMade, ["shot_sound"] = _shotInfo, ["target"] = _target != null ? _target.name : "" };
            try
            {
                d["pos"] = new float[] { _pos.x, _pos.y, _pos.z };
                var pt = GameManager.GetPlayerTransform();
                if (pt != null) d["dist_player"] = Math.Round((pt.position - _pos).magnitude, 2);
                var air = 0;
                for (int i = 0; i < 4; i++) if (_t[i] >= 0f) air++;
                d["feet_in_air"] = air;
            }
            catch { }
            return d;
        }
    }
}
